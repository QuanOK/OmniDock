// Nguồn: MultiDepLao src/MultiDepLao.App/WebAccountHost.cs (GPL-3.0) — mở rộng cho 2 chế độ udf|profile và S0-SPEC §5
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using WebSpike.Core;

namespace WebSpike;

public enum IsolationMode { Udf, Profile }

public static class IsolationModeExtensions
{
    public static string ToCliName(this IsolationMode mode) =>
        mode == IsolationMode.Profile ? "profile" : "udf";
}

public enum AccountRunState
{
    Stopped,
    Starting,
    Running,
    Suspended,
    Failed,
}

public sealed record DownloadCompletedInfo(string AccountId, string FullPath, long Bytes, bool InAccountDir, string State);

/// <summary>Trạng thái hiển thị và phiên WebView2 của một tài khoản trên UI thread.</summary>
public sealed class WebAccountSession : INotifyPropertyChanged
{
    private AccountRunState _state = AccountRunState.Stopped;
    private int? _titleCount;
    private int _notifyCount;
    private bool _zaloFaviconUnread;
    private int? _zaloFaviconCount;
    private double _ramMb;
    private bool _lowMemory;
    private string? _failReason;

    public WebAccountSession(WebAccountInfo account)
    {
        Account = account;
    }

    public WebAccountInfo Account { get; }
    public string Id => Account.Id;
    public string Platform => Account.Platform;

    internal WebView2? View { get; set; }
    internal CoreWebView2Environment? OwnEnvironment { get; set; }
    internal TitleBadgeResult? LastTitleBadge { get; set; }
    internal string? LastFaviconUri { get; set; }
    internal FaviconUnreadDetector FaviconDetector { get; } = new();
    internal bool Closed { get; set; }
    internal List<PopupWindow> Popups { get; } = new();

    public AccountRunState State
    {
        get => _state;
        internal set
        {
            if (_state == value) return;
            _state = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(StateLabel));
        }
    }

    public string StateLabel => _state switch
    {
        AccountRunState.Stopped => "Tắt",
        AccountRunState.Starting => "Đang bật...",
        AccountRunState.Running => "Đang chạy",
        AccountRunState.Suspended => "Ngủ",
        AccountRunState.Failed => string.IsNullOrEmpty(_failReason) ? "Lỗi" : $"Lỗi ({_failReason})",
        _ => "Tắt",
    };

    public int? TitleCount
    {
        get => _titleCount;
        internal set
        {
            if (_titleCount == value) return;
            _titleCount = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(BadgeLabel));
        }
    }

    public int NotifyCount
    {
        get => _notifyCount;
        internal set
        {
            if (_notifyCount == value) return;
            _notifyCount = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(BadgeLabel));
        }
    }

    public bool ZaloFaviconUnread
    {
        get => _zaloFaviconUnread;
        internal set
        {
            if (_zaloFaviconUnread == value) return;
            _zaloFaviconUnread = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(BadgeLabel));
        }
    }

    public int? ZaloFaviconCount
    {
        get => _zaloFaviconCount;
        internal set
        {
            if (_zaloFaviconCount == value) return;
            _zaloFaviconCount = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(BadgeLabel));
        }
    }

    public string BadgeLabel
    {
        get
        {
            var parts = new List<string>();
            if (_titleCount.HasValue) parts.Add($"T:{_titleCount.Value}");
            if (_zaloFaviconUnread)
                parts.Add(_zaloFaviconCount.HasValue
                    ? (_zaloFaviconCount.Value >= FaviconUnreadDetector.MoreThanFive ? "Z:5+" : $"Z:{_zaloFaviconCount.Value}")
                    : "Z:●");
            if (_notifyCount > 0) parts.Add($"N:{_notifyCount}");
            return parts.Count == 0 ? "-" : string.Join(" ", parts);
        }
    }

    public double RamMb
    {
        get => _ramMb;
        internal set
        {
            if (Math.Abs(_ramMb - value) < 0.05) return;
            _ramMb = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(RamLabel));
        }
    }

    public string RamLabel => _ramMb > 0 ? $"{_ramMb:F0} MB" : "-";

    public bool LowMemory
    {
        get => _lowMemory;
        internal set
        {
            if (_lowMemory == value) return;
            _lowMemory = value;
            OnPropertyChanged();
        }
    }

    public string? FailReason
    {
        get => _failReason;
        internal set
        {
            if (_failReason == value) return;
            _failReason = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(StateLabel));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>
/// Quản lý nhiều WebView2 cô lập theo 2 chế độ:
/// - udf: mỗi tài khoản 1 CoreWebView2Environment riêng tại &lt;root&gt;\web\udf\&lt;acc&gt;\
/// - profile: 1 CoreWebView2Environment chung tại &lt;root&gt;\web\shared\, mỗi tài khoản 1 ProfileName = &lt;acc&gt;
/// Tuyệt đối không chạy script trong trang thật, không đọc DOM/cookie, không sửa request, không đổi UserAgent.
/// </summary>
public sealed class WebHostManager : IDisposable
{
    private readonly SpikeRoot _root;
    private readonly IsolationMode _mode;
    private readonly SafeLog _log;
    private readonly Panel _hostContainer;
    private readonly bool _isSelftest;
    private readonly IReadOnlyList<string>? _extraInternalDomains;
    private readonly Action<WebAccountSession, CoreWebView2>? _beforeNavigateHook;

    private readonly Dictionary<string, WebAccountSession> _sessions = new(StringComparer.OrdinalIgnoreCase);
    private Task<CoreWebView2Environment>? _sharedEnvTask;
    private string? _selectedId;
    private bool _autoLowMemoryWhenHidden;
    private bool _disposed;

    public event Action<WebAccountSession>? SessionUpdated;
    public event Action<DownloadCompletedInfo>? DownloadCompleted;

    public WebHostManager(
        SpikeRoot root,
        IsolationMode mode,
        SafeLog log,
        Panel hostContainer,
        IReadOnlyList<WebAccountInfo> accounts,
        bool isSelftest = false,
        IReadOnlyList<string>? extraInternalDomains = null,
        Action<WebAccountSession, CoreWebView2>? beforeNavigateHook = null)
    {
        _root = root;
        _mode = mode;
        _log = log;
        _hostContainer = hostContainer;
        _isSelftest = isSelftest;
        _extraInternalDomains = extraInternalDomains;
        _beforeNavigateHook = beforeNavigateHook;

        var list = new List<WebAccountSession>(accounts.Count);
        foreach (var acc in accounts)
        {
            AccountId.RequireValid(acc.Id);
            var s = new WebAccountSession(acc);
            _sessions[acc.Id] = s;
            list.Add(s);
        }
        Sessions = list;
    }

    public IReadOnlyList<WebAccountSession> Sessions { get; }
    public IsolationMode Mode => _mode;

    public bool AutoLowMemoryWhenHidden
    {
        get => _autoLowMemoryWhenHidden;
        set
        {
            _autoLowMemoryWhenHidden = value;
            ApplyVisibilityAndAutoLowMemory();
        }
    }

    public WebAccountSession? GetSession(string accountId) =>
        _sessions.TryGetValue(accountId, out var s) ? s : null;

    private Task<CoreWebView2Environment> GetOrCreateSharedEnvAsync() =>
        _sharedEnvTask ??= CreateEnvironmentAsync(_root.WebSharedDir);

    private static async Task<CoreWebView2Environment> CreateEnvironmentAsync(string userDataFolder)
    {
        await Task.Yield();
        Directory.CreateDirectory(userDataFolder);
        var opts = new CoreWebView2EnvironmentOptions
        {
            AllowSingleSignOnUsingOSPrimaryAccount = false,
        };
        return await CoreWebView2Environment.CreateAsync(null, userDataFolder, opts);
    }

    public void SelectAccount(string? accountId)
    {
        _selectedId = accountId;
        ApplyVisibilityAndAutoLowMemory();
    }

    private void ApplyVisibilityAndAutoLowMemory()
    {
        foreach (var s in Sessions)
        {
            if (s.View == null) continue;
            bool isSelected = string.Equals(s.Id, _selectedId, StringComparison.OrdinalIgnoreCase);
            bool shouldShow = isSelected && s.State is AccountRunState.Running or AccountRunState.Starting;
            s.View.Visibility = shouldShow ? Visibility.Visible : Visibility.Collapsed;

            if (_autoLowMemoryWhenHidden && s.State == AccountRunState.Running && s.View.CoreWebView2 != null)
            {
                bool wantLow = !isSelected;
                if (s.LowMemory != wantLow)
                    SetLowMemory(s.Id, wantLow);
            }
        }
    }

    public async Task StartAsync(string accountId)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(WebHostManager));
        if (!_sessions.TryGetValue(accountId, out var s)) return;

        if (s.State == AccountRunState.Suspended && s.View?.CoreWebView2 != null)
        {
            Resume(accountId);
            return;
        }
        if (s.State is AccountRunState.Starting or AccountRunState.Running) return;

        // Dọn view cũ nếu trước đó từng Failed.
        DisposeSessionView(s);
        s.Closed = false;
        s.FailReason = null;
        s.State = AccountRunState.Starting;
        _log.LogAccountState(s.Id, "starting");

        var view = new WebView2
        {
            Visibility = string.Equals(_selectedId, s.Id, StringComparison.OrdinalIgnoreCase)
                ? Visibility.Visible
                : Visibility.Collapsed,
        };
        s.View = view;
        _hostContainer.Children.Add(view);
        SessionUpdated?.Invoke(s);

        try
        {
            CoreWebView2Environment env;
            if (_mode == IsolationMode.Profile)
            {
                var task = GetOrCreateSharedEnvAsync();
                try { env = await task; }
                catch
                {
                    if (ReferenceEquals(_sharedEnvTask, task)) _sharedEnvTask = null;
                    throw;
                }
                s.OwnEnvironment = env;
                var ctrlOpts = env.CreateCoreWebView2ControllerOptions();
                ctrlOpts.ProfileName = s.Id;
                await view.EnsureCoreWebView2Async(env, ctrlOpts);
            }
            else
            {
                var udfDir = _root.WebUdfDir(s.Id);
                env = await CreateEnvironmentAsync(udfDir);
                s.OwnEnvironment = env;
                await view.EnsureCoreWebView2Async(env);
            }

            if (s.Closed || _disposed || view.CoreWebView2 == null)
            {
                DisposeSessionView(s);
                return;
            }

            var core = view.CoreWebView2;
            var downloadDir = _root.DownloadDir(s.Id);
            Directory.CreateDirectory(downloadDir);
            if (_mode == IsolationMode.Profile)
            {
                try { core.Profile.DefaultDownloadFolderPath = downloadDir; }
                catch (Exception ex) { _log.LogError(s.Id, "set_default_dl", ex.GetType().Name, ex.HResult); }
            }

            HookCoreEvents(s, core, env, isPopup: false);
            _beforeNavigateHook?.Invoke(s, core);

            core.Navigate(s.Account.Url);
            s.State = AccountRunState.Running;
            _log.LogAccountState(s.Id, "running", _mode.ToCliName());
            ApplyVisibilityAndAutoLowMemory();
            SessionUpdated?.Invoke(s);
        }
        catch (Exception ex)
        {
            if (s.Closed) return;
            _log.LogError(s.Id, "init", ex.GetType().Name, ex.HResult);
            s.FailReason = ex.GetType().Name;
            s.State = AccountRunState.Failed;
            SessionUpdated?.Invoke(s);
        }
    }

    public void Stop(string accountId)
    {
        if (!_sessions.TryGetValue(accountId, out var s)) return;
        DisposeSessionView(s);
        s.State = AccountRunState.Stopped;
        s.FailReason = null;
        s.LowMemory = false;
        s.RamMb = 0;
        s.LastTitleBadge = null;
        s.LastFaviconUri = null;
        _log.LogAccountState(s.Id, "stopped");
        SessionUpdated?.Invoke(s);
    }

    public async Task<bool> SuspendAsync(string accountId)
    {
        if (!_sessions.TryGetValue(accountId, out var s)) return false;
        var core = s.View?.CoreWebView2;
        if (s.View == null || core == null || s.State != AccountRunState.Running) return false;

        try
        {
            // Theo S0-SPEC §5: ẩn trước rồi mới gọi TrySuspendAsync().
            s.View.Visibility = Visibility.Collapsed;
            await s.View.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
            bool ok = await core.TrySuspendAsync();
            _log.LogSleep(s.Id, "suspend", ok);
            if (ok)
            {
                s.State = AccountRunState.Suspended;
                SessionUpdated?.Invoke(s);
            }
            else
            {
                ApplyVisibilityAndAutoLowMemory();
            }
            return ok;
        }
        catch (Exception ex)
        {
            _log.LogError(s.Id, "suspend", ex.GetType().Name, ex.HResult);
            return false;
        }
    }

    public bool Resume(string accountId)
    {
        if (!_sessions.TryGetValue(accountId, out var s)) return false;
        var core = s.View?.CoreWebView2;
        if (s.View == null || core == null || s.State != AccountRunState.Suspended) return false;

        try
        {
            // Theo S0-SPEC §5: Resume() → hiện.
            core.Resume();
            s.State = AccountRunState.Running;
            _log.LogSleep(s.Id, "resume", true);
            ApplyVisibilityAndAutoLowMemory();
            SessionUpdated?.Invoke(s);
            return true;
        }
        catch (Exception ex)
        {
            _log.LogError(s.Id, "resume", ex.GetType().Name, ex.HResult);
            return false;
        }
    }

    public void SetLowMemory(string accountId, bool low)
    {
        if (!_sessions.TryGetValue(accountId, out var s)) return;
        var core = s.View?.CoreWebView2;
        if (core == null) return;

        try
        {
            core.MemoryUsageTargetLevel = low
                ? CoreWebView2MemoryUsageTargetLevel.Low
                : CoreWebView2MemoryUsageTargetLevel.Normal;
            s.LowMemory = low;
            _log.LogLowMem(s.Id, low);
            SessionUpdated?.Invoke(s);
        }
        catch (Exception ex)
        {
            _log.LogError(s.Id, "lowmem", ex.GetType().Name, ex.HResult);
        }
    }

    public void Reload(string accountId)
    {
        if (!_sessions.TryGetValue(accountId, out var s)) return;
        try { s.View?.CoreWebView2?.Reload(); }
        catch (Exception ex) { _log.LogError(s.Id, "reload", ex.GetType().Name, ex.HResult); }
    }

    public void OpenDownloadFolder(string accountId)
    {
        var dir = _root.DownloadDir(accountId);
        Directory.CreateDirectory(dir);
        try { Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { _log.LogError(accountId, "open_dl_dir", ex.GetType().Name, ex.HResult); }
    }

    private void HookCoreEvents(WebAccountSession s, CoreWebView2 core, CoreWebView2Environment env, bool isPopup)
    {
        string id = s.Id;

        if (!isPopup)
        {
            // 1. DocumentTitleChanged: chỉ lưu/ghi count, shape, brand đã làm sạch; KHÔNG ghi tiêu đề thô.
            core.DocumentTitleChanged += (_, _) =>
            {
                var badge = TitleBadge.Analyze(core.DocumentTitle);
                s.TitleCount = badge.Count;
                if (badge.DiffersFrom(s.LastTitleBadge))
                {
                    s.LastTitleBadge = badge;
                    _log.LogTitle(id, badge);
                }
                SessionUpdated?.Invoke(s);
            };

            // 2. FaviconChanged: chỉ ghi kind=data|http changed=1 (KHÔNG ghi URL); Zalo dùng FaviconUnreadDetector.
            core.FaviconChanged += (_, _) =>
            {
                var fav = core.FaviconUri;
                bool changed = !string.Equals(fav, s.LastFaviconUri, StringComparison.Ordinal);
                s.LastFaviconUri = fav;
                var kind = FaviconUnreadDetector.KindOf(fav);

                if (s.Platform.Equals("zalo", StringComparison.OrdinalIgnoreCase))
                {
                    s.FaviconDetector.OnFavicon(fav);
                    s.ZaloFaviconUnread = s.FaviconDetector.HasUnread;
                    s.ZaloFaviconCount = s.FaviconDetector.Count;
                    if (changed)
                        _log.LogFavicon(id, kind, true, s.ZaloFaviconUnread, s.ZaloFaviconCount);
                }
                else if (changed)
                {
                    _log.LogFavicon(id, kind, true);
                }
                SessionUpdated?.Invoke(s);
            };

            // 3. NotificationReceived: Handled=true, tăng đếm, NOTIFY n=<tổng>, ReportShown().
            // TUYỆT ĐỐI KHÔNG đọc bất kỳ thuộc tính chuỗi/URI nào của e.Notification.
            core.NotificationReceived += (_, e) =>
            {
                e.Handled = true;
                s.NotifyCount++;
                _log.LogNotify(id, s.NotifyCount);
                try { e.Notification.ReportShown(); } catch { /* bỏ qua */ }
                SessionUpdated?.Invoke(s);
            };
        }

        // 4. PermissionRequested: Notifications, Microphone, Camera -> Allow; còn lại mặc định.
        core.PermissionRequested += (_, e) =>
        {
            string decision;
            if (e.PermissionKind is CoreWebView2PermissionKind.Notifications
                or CoreWebView2PermissionKind.Microphone
                or CoreWebView2PermissionKind.Camera)
            {
                e.State = CoreWebView2PermissionState.Allow;
                decision = "allow";
            }
            else
            {
                e.State = CoreWebView2PermissionState.Default;
                decision = "default";
            }
            _log.LogPermission(id, e.PermissionKind.ToString(), decision, HostOnly.Extract(e.Uri));
        };

        // 5. ScreenCaptureStarting -> cho phép, ghi SCREENCAP.
        core.ScreenCaptureStarting += (_, e) =>
        {
            e.Cancel = false;
            e.Handled = true;
            _log.LogScreenCapture(id, "allow");
        };

        // 6. DownloadStarting -> ép lưu vào <root>\downloads\<acc>\<tên an toàn>; chỉ ghi ext + bytes + in_account_dir.
        core.DownloadStarting += (_, e) =>
        {
            var downloadDir = _root.DownloadDir(id);
            Directory.CreateDirectory(downloadDir);
            var safePath = DownloadPath.BuildSafePath(downloadDir, e.ResultFilePath);
            e.ResultFilePath = safePath;
            if (_isSelftest) e.Handled = true;

            var ext = DownloadPath.SafeExtension(safePath);
            _log.LogDownloadStart(id, ext);

            var op = e.DownloadOperation;
            op.StateChanged += (_, _) =>
            {
                if (op.State is CoreWebView2DownloadState.Completed or CoreWebView2DownloadState.Interrupted)
                {
                    long bytes = op.BytesReceived;
                    if (op.State == CoreWebView2DownloadState.Completed && File.Exists(safePath))
                    {
                        try { bytes = new FileInfo(safePath).Length; } catch { /* dùng BytesReceived */ }
                    }
                    bool inDir = SpikeRoot.IsUnder(safePath, downloadDir);
                    var stateStr = op.State.ToString().ToLowerInvariant();
                    _log.LogDownloadDone(id, bytes, inDir, stateStr);
                    DownloadCompleted?.Invoke(new DownloadCompletedInfo(id, safePath, bytes, inDir, stateStr));
                }
            };
        };

        // 7. NewWindowRequested -> host nền tảng/đăng nhập: cửa sổ WPF con dùng CÙNG env/profile; khác: trình duyệt mặc định.
        core.NewWindowRequested += async (_, e) =>
        {
            var action = NewWindowPolicy.Classify(e.Uri, e.IsUserInitiated, _extraInternalDomains);
            var host = HostOnly.Extract(e.Uri);
            _log.LogNewWindow(id, host, action.ToString().ToLowerInvariant());
            e.Handled = true;

            if (action == NewWindowAction.ExternalBrowser)
            {
                OpenExternalBrowser(id, e.Uri);
                return;
            }
            if (action == NewWindowAction.Block) return;

            var deferral = e.GetDeferral();
            try
            {
                var popup = new PopupWindow(id, host);
                s.Popups.Add(popup);
                popup.Closed += (_, _) => s.Popups.Remove(popup);
                popup.Show();

                if (_mode == IsolationMode.Profile)
                {
                    var ctrlOpts = env.CreateCoreWebView2ControllerOptions();
                    ctrlOpts.ProfileName = id;
                    await popup.WebView.EnsureCoreWebView2Async(env, ctrlOpts);
                }
                else
                {
                    await popup.WebView.EnsureCoreWebView2Async(env);
                }

                var popupCore = popup.WebView.CoreWebView2;
                HookCoreEvents(s, popupCore, env, isPopup: true);
                popupCore.WindowCloseRequested += (_, _) => popup.Close();
                e.NewWindow = popupCore;
            }
            catch (Exception ex)
            {
                _log.LogError(id, "newwin", ex.GetType().Name, ex.HResult);
            }
            finally
            {
                deferral.Complete();
            }
        };

        // 8. ProcessFailed
        if (!isPopup)
        {
            core.ProcessFailed += (_, e) =>
            {
                var kind = e.ProcessFailedKind;
                _log.LogProcessFailed(id, kind.ToString());
                if (kind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
                {
                    if (_mode == IsolationMode.Profile) _sharedEnvTask = null;
                    s.FailReason = kind.ToString();
                    s.State = AccountRunState.Failed;
                    SessionUpdated?.Invoke(s);
                }
                else if (kind == CoreWebView2ProcessFailedKind.RenderProcessExited)
                {
                    s.FailReason = kind.ToString();
                    s.State = AccountRunState.Failed;
                    SessionUpdated?.Invoke(s);
                }
            };
        }
    }

    private void OpenExternalBrowser(string accId, string? rawUri)
    {
        if (!Uri.TryCreate(rawUri, UriKind.Absolute, out var u)
            || (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps))
            return;
        try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { _log.LogError(accId, "open_ext", ex.GetType().Name, ex.HResult); }
    }

    /// <summary>
    /// Đo RAM theo S0-SPEC §5:
    /// - udf: cây tiến trình từ BrowserProcessId của từng TK (private + working set + số tiến trình).
    /// - profile: tổng tiến trình chung + phân bổ theo TK qua GetProcessExtendedInfosAsync + FrameId (nếu lấy được).
    /// Trả về tổng Working Set MB.
    /// </summary>
    public async Task<double> MeasureRamAsync()
    {
        var live = Sessions.Where(s => s.View?.CoreWebView2 != null && s.State is AccountRunState.Running or AccountRunState.Suspended).ToList();
        if (live.Count == 0) return 0;

        if (_mode == IsolationMode.Udf)
        {
            var targets = new List<(WebAccountSession Session, uint BrowserPid)>();
            foreach (var s in live)
            {
                try
                {
                    var pid = s.View!.CoreWebView2.BrowserProcessId;
                    if (pid > 0) targets.Add((s, pid));
                }
                catch { /* bỏ qua */ }
            }

            var measured = await Task.Run(() =>
            {
                var rows = new List<(WebAccountSession Session, MemorySample Sample)>(targets.Count);
                foreach (var (s, pid) in targets)
                    rows.Add((s, ProcessMemory.MeasureTree(pid)));
                return rows;
            });

            int totalProcs = 0;
            long totalPriv = 0, totalWs = 0;
            foreach (var (s, sample) in measured)
            {
                s.RamMb = sample.WorkingSetMb;
                totalProcs += sample.ProcessCount;
                totalPriv += sample.PrivateBytes;
                totalWs += sample.WorkingSetBytes;
                _log.LogMemory(s.Id, "udf", sample.ProcessCount, sample.PrivateMb, sample.WorkingSetMb);
            }

            var totalSample = new MemorySample(totalProcs, totalPriv, totalWs);
            _log.LogMemory("total", "udf", totalSample.ProcessCount, totalSample.PrivateMb, totalSample.WorkingSetMb, $"accounts:{measured.Count}");
            return totalSample.WorkingSetMb;
        }
        else
        {
            // Chế độ profile: tất cả TK chia sẻ 1 BrowserProcessId.
            uint sharedBrowserPid = 0;
            var frameToAccount = new Dictionary<uint, string>();
            foreach (var s in live)
            {
                try
                {
                    var core = s.View!.CoreWebView2;
                    if (sharedBrowserPid == 0) sharedBrowserPid = core.BrowserProcessId;
                    frameToAccount[core.FrameId] = s.Id;
                }
                catch { /* bỏ qua */ }
            }

            if (sharedBrowserPid == 0) return 0;

            var totalSample = await Task.Run(() => ProcessMemory.MeasureTree(sharedBrowserPid));
            _log.LogMemory("shared-total", "profile", totalSample.ProcessCount, totalSample.PrivateMb, totalSample.WorkingSetMb, $"accounts:{live.Count}");

            // Cố gắng phân bổ theo từng TK bằng GetProcessExtendedInfosAsync.
            var ownPriv = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            var ownWs = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            var envTask = _sharedEnvTask;
            if (envTask is { IsCompletedSuccessfully: true })
            {
                try
                {
                    var extInfos = await envTask.Result.GetProcessExtendedInfosAsync();
                    var rendererRows = new List<(uint Pid, List<string> Owners)>();
                    foreach (var info in extInfos)
                    {
                        if (info.ProcessInfo.Kind != CoreWebView2ProcessKind.Renderer) continue;
                        var owners = info.AssociatedFrameInfos
                            .Select(f => frameToAccount.GetValueOrDefault(f.FrameId))
                            .Where(id => id != null)
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .Select(id => id!)
                            .ToList();
                        if (owners.Count == 1)
                            rendererRows.Add(((uint)info.ProcessInfo.ProcessId, owners));
                    }

                    await Task.Run(() =>
                    {
                        foreach (var (pid, owners) in rendererRows)
                        {
                            var (p, w) = ProcessMemory.MeasureProcess(pid);
                            ownPriv[owners[0]] = ownPriv.GetValueOrDefault(owners[0]) + p;
                            ownWs[owners[0]] = ownWs.GetValueOrDefault(owners[0]) + w;
                        }
                    });
                }
                catch (Exception ex)
                {
                    _log.LogError("shared-total", "ext_proc_info", ex.GetType().Name, ex.HResult);
                }
            }

            var liveIds = live.Select(s => s.Id).ToList();
            var splitPriv = RamEstimator.SplitRam(liveIds, ownPriv, totalSample.PrivateBytes);
            var splitWs = RamEstimator.SplitRam(liveIds, ownWs, totalSample.WorkingSetBytes);

            foreach (var s in live)
            {
                var pMb = splitPriv.GetValueOrDefault(s.Id) / (1024.0 * 1024.0);
                var wMb = splitWs.GetValueOrDefault(s.Id) / (1024.0 * 1024.0);
                s.RamMb = wMb;
                var note = ownWs.ContainsKey(s.Id) ? "own_plus_shared" : "shared_even";
                _log.LogMemory(s.Id, "profile", 0, pMb, wMb, note);
            }

            return totalSample.WorkingSetMb;
        }
    }

    private void DisposeSessionView(WebAccountSession s)
    {
        s.Closed = true;
        foreach (var p in s.Popups.ToList())
        {
            try { p.Close(); } catch { /* bỏ qua */ }
        }
        s.Popups.Clear();

        var v = s.View;
        s.View = null;
        if (v == null) return;
        try { _hostContainer.Children.Remove(v); } catch { /* bỏ qua */ }
        try { v.Dispose(); } catch { /* bỏ qua */ }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var s in Sessions) DisposeSessionView(s);
    }
}
