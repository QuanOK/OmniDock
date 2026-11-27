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

public enum AccountRunState
{
    Stopped,
    Starting,
    Running,
    Suspended,
    Stopping,
    Failed,
}

public sealed record DownloadCompletedInfo(
    string AccountId,
    string FullPath,
    long Bytes,
    bool InAccountDir,
    DownloadFinalState State);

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
        AccountId = AccountId.Parse(account.Id);
    }

    public WebAccountInfo Account { get; }
    public AccountId AccountId { get; }
    public string Id => Account.Id;
    public string Platform => Account.Platform;

    internal WebView2? View { get; set; }
    internal CoreWebView2Environment? OwnEnvironment { get; set; }
    internal TitleBadgeResult? LastTitleBadge { get; set; }
    internal string? LastFaviconUri { get; set; }
    internal FaviconUnreadDetector FaviconDetector { get; } = new();
    internal bool Closed { get; set; }
    internal long Generation { get; set; }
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
        AccountRunState.Stopping => "Đang tắt...",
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
    private readonly DownloadPathTracker _downloadTracker = new();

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
            if (_autoLowMemoryWhenHidden == value) return;
            _autoLowMemoryWhenHidden = value;
            if (!value)
            {
                // Khi bỏ tick "Tự giảm RAM khi ẩn", trả các TK đang ở mức Low về Normal để tránh lệch đo RAM.
                foreach (var s in Sessions)
                {
                    if (s.State == AccountRunState.Running && s.LowMemory && s.View?.CoreWebView2 != null)
                        SetLowMemory(s.Id, false);
                }
            }
            ApplyVisibilityAndAutoLowMemory();
        }
    }

    public WebAccountSession? GetSession(string accountId) =>
        _sessions.TryGetValue(accountId, out var s) ? s : null;

    private IReadOnlyList<string>? GetExtraDomainsFor(WebAccountSession s)
    {
        var hasGlobal = _extraInternalDomains is { Count: > 0 };
        var hasAccount = s.Account.ExtraAuthHosts is { Count: > 0 };
        if (!hasGlobal && !hasAccount) return null;
        if (hasGlobal && !hasAccount) return _extraInternalDomains;
        if (!hasGlobal && hasAccount) return s.Account.ExtraAuthHosts;
        return _extraInternalDomains!.Concat(s.Account.ExtraAuthHosts!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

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
        if (s.State is AccountRunState.Starting or AccountRunState.Running or AccountRunState.Stopping) return;

        // Dọn view cũ (nếu trước đó từng Failed) và tăng thế hệ để vô hiệu hóa mọi StartAsync cũ.
        DisposeSessionView(s);
        long gen = ++s.Generation;
        s.Closed = false;
        s.FailReason = null;
        s.State = AccountRunState.Starting;
        _log.LogAccountState(s.AccountId, AccountLogState.Starting);

        var view = new WebView2
        {
            Visibility = string.Equals(_selectedId, s.Id, StringComparison.OrdinalIgnoreCase)
                ? Visibility.Visible
                : Visibility.Collapsed,
        };
        s.View = view;
        _hostContainer.Children.Add(view);
        SessionUpdated?.Invoke(s);

        bool IsStale() => _disposed || s.Closed || s.Generation != gen || !ReferenceEquals(s.View, view);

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
                if (IsStale())
                {
                    CleanupOrphanView(view);
                    return;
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
                if (IsStale())
                {
                    CleanupOrphanView(view);
                    return;
                }

                s.OwnEnvironment = env;
                await view.EnsureCoreWebView2Async(env);
            }

            if (IsStale() || view.CoreWebView2 == null)
            {
                CleanupOrphanView(view);
                return;
            }

            var core = view.CoreWebView2;
            var downloadDir = _root.DownloadDir(s.Id);
            Directory.CreateDirectory(downloadDir);
            if (_mode == IsolationMode.Profile)
            {
                try { core.Profile.DefaultDownloadFolderPath = downloadDir; }
                catch (Exception ex) { _log.LogError(s.AccountId, ErrorAction.SetDefaultDl, LogValue.FromException(ex), ex.HResult); }
            }

            HookCoreEvents(s, core, env, isPopup: false);
            _beforeNavigateHook?.Invoke(s, core);

            core.Navigate(s.Account.Url);
            s.State = AccountRunState.Running;
            _log.LogAccountState(s.AccountId, AccountLogState.Running, _mode);
            ApplyVisibilityAndAutoLowMemory();
            SessionUpdated?.Invoke(s);
        }
        catch (Exception ex)
        {
            if (IsStale())
            {
                CleanupOrphanView(view);
                return;
            }
            var safeType = LogValue.FromException(ex);
            _log.LogError(s.AccountId, ErrorAction.Init, safeType, ex.HResult);
            s.FailReason = safeType.Value;
            s.State = AccountRunState.Failed;
            SessionUpdated?.Invoke(s);
        }
    }

    public void Stop(string accountId)
    {
        if (!_sessions.TryGetValue(accountId, out var s)) return;
        if (s.State is AccountRunState.Stopped or AccountRunState.Stopping) return;

        s.State = AccountRunState.Stopping;
        SessionUpdated?.Invoke(s);

        DisposeSessionView(s);
        s.State = AccountRunState.Stopped;
        s.FailReason = null;
        s.LowMemory = false;
        s.RamMb = 0;
        s.LastTitleBadge = null;
        s.LastFaviconUri = null;
        _log.LogAccountState(s.AccountId, AccountLogState.Stopped);
        SessionUpdated?.Invoke(s);
    }

    public async Task<bool> SuspendAsync(string accountId)
    {
        if (!_sessions.TryGetValue(accountId, out var s)) return false;
        var view = s.View;
        var core = view?.CoreWebView2;
        if (view == null || core == null || s.State != AccountRunState.Running) return false;
        long gen = s.Generation;

        try
        {
            // Theo S0-SPEC §5: ẩn trước rồi mới gọi TrySuspendAsync().
            view.Visibility = Visibility.Collapsed;
            await view.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
            if (_disposed || s.Closed || s.Generation != gen || !ReferenceEquals(s.View, view)) return false;

            bool ok = await core.TrySuspendAsync();
            if (_disposed || s.Closed || s.Generation != gen || !ReferenceEquals(s.View, view)) return false;

            _log.LogSleep(s.AccountId, SleepAction.Suspend, ok);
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
            if (s.Generation != gen || s.Closed) return false;
            _log.LogError(s.AccountId, ErrorAction.Suspend, LogValue.FromException(ex), ex.HResult);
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
            _log.LogSleep(s.AccountId, SleepAction.Resume, true);
            ApplyVisibilityAndAutoLowMemory();
            SessionUpdated?.Invoke(s);
            return true;
        }
        catch (Exception ex)
        {
            _log.LogError(s.AccountId, ErrorAction.Resume, LogValue.FromException(ex), ex.HResult);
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
            _log.LogLowMem(s.AccountId, low);
            SessionUpdated?.Invoke(s);
        }
        catch (Exception ex)
        {
            _log.LogError(s.AccountId, ErrorAction.LowMem, LogValue.FromException(ex), ex.HResult);
        }
    }

    public void Reload(string accountId)
    {
        if (!_sessions.TryGetValue(accountId, out var s)) return;
        try { s.View?.CoreWebView2?.Reload(); }
        catch (Exception ex) { _log.LogError(s.AccountId, ErrorAction.Reload, LogValue.FromException(ex), ex.HResult); }
    }

    public void OpenDownloadFolder(string accountId)
    {
        var accId = AccountId.Parse(accountId);
        var dir = _root.DownloadDir(accId.Value);
        Directory.CreateDirectory(dir);
        try { Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { _log.LogError(accId, ErrorAction.OpenDlDir, LogValue.FromException(ex), ex.HResult); }
    }

    private void HookCoreEvents(WebAccountSession s, CoreWebView2 core, CoreWebView2Environment env, bool isPopup)
    {
        var accId = s.AccountId;
        string id = s.Id;
        var extraDomains = GetExtraDomainsFor(s);

        // V11: Trong selftest cục bộ, tắt SmartScreen kiểm danh tiếng để tránh gọi mạng nền khi tải blob.
        if (_isSelftest)
        {
            try { core.Settings.IsReputationCheckingRequired = false; } catch { /* bỏ qua nếu runtime cũ */ }
        }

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
                    _log.LogTitle(accId, badge);
                }
                SessionUpdated?.Invoke(s);
            };

            // 2. FaviconChanged: chỉ ghi kind=data|http changed=1 (KHÔNG ghi URL); Zalo dùng FaviconUnreadDetector.
            core.FaviconChanged += (_, _) =>
            {
                var fav = core.FaviconUri;
                bool changed = !string.Equals(fav, s.LastFaviconUri, StringComparison.Ordinal);
                s.LastFaviconUri = fav;
                var kind = FaviconUnreadDetector.KindEnumOf(fav);

                if (s.Platform.Equals("zalo", StringComparison.OrdinalIgnoreCase))
                {
                    s.FaviconDetector.OnFavicon(fav);
                    s.ZaloFaviconUnread = s.FaviconDetector.HasUnread;
                    s.ZaloFaviconCount = s.FaviconDetector.Count;
                    if (changed)
                        _log.LogFavicon(accId, kind, true, s.ZaloFaviconUnread, s.ZaloFaviconCount);
                }
                else if (changed)
                {
                    _log.LogFavicon(accId, kind, true);
                }
                SessionUpdated?.Invoke(s);
            };
        }

        // 3. NotificationReceived (áp dụng cả cửa sổ chính lẫn cửa sổ con - V7):
        // Handled=true, tăng đếm, NOTIFY n=<tổng>, ReportShown().
        // TUYỆT ĐỐI KHÔNG đọc bất kỳ thuộc tính chuỗi/URI nào của e.Notification.
        core.NotificationReceived += (_, e) =>
        {
            e.Handled = true;
            s.NotifyCount++;
            _log.LogNotify(accId, s.NotifyCount);
            try { e.Notification.ReportShown(); } catch { /* bỏ qua */ }
            SessionUpdated?.Invoke(s);
        };

        // 4. PermissionRequested: Notifications, Microphone, Camera -> Allow cho origin nền tảng/đăng nhập (V1); còn lại mặc định.
        core.PermissionRequested += (_, e) =>
        {
            PermissionDecision decision;
            bool isAllowedOrigin = NewWindowPolicy.IsAllowedInternalUri(e.Uri, extraDomains);
            if (isAllowedOrigin
                && e.PermissionKind is CoreWebView2PermissionKind.Notifications
                    or CoreWebView2PermissionKind.Microphone
                    or CoreWebView2PermissionKind.Camera)
            {
                e.State = CoreWebView2PermissionState.Allow;
                decision = PermissionDecision.Allow;
            }
            else
            {
                e.State = CoreWebView2PermissionState.Default;
                decision = PermissionDecision.Default;
            }
            _log.LogPermission(accId, LogValue.FromPermissionKind(e.PermissionKind.ToString()), decision, LogValue.FromHost(e.Uri));
        };

        // 5. ScreenCaptureStarting -> cho phép cho origin nền tảng/đăng nhập (V1), ghi SCREENCAP.
        core.ScreenCaptureStarting += (_, e) =>
        {
            var sourceUri = core.Source;
            bool isAllowedOrigin = NewWindowPolicy.IsAllowedInternalUri(sourceUri, extraDomains);
            e.Handled = true;
            e.Cancel = !isAllowedOrigin;
            _log.LogScreenCapture(
                accId,
                isAllowedOrigin ? PermissionDecision.Allow : PermissionDecision.Deny,
                LogValue.FromHost(sourceUri));
        };

        // 6. LaunchingExternalUriScheme (N2): luôn Cancel = true cho mọi WebView (kể cả cửa sổ con), không khởi chạy app desktop thật.
        core.LaunchingExternalUriScheme += (_, e) =>
        {
            e.Cancel = true;
            _log.LogExternalScheme(accId, LogValue.FromExternalScheme(e.Uri), blocked: true);
        };

        // 7. DownloadStarting -> ép lưu vào <root>\downloads\<acc>\<tên an toàn>; giữ chỗ chống ghi đè đồng thời (N4);
        // khi hoàn tất tính in_account_dir từ op.ResultFilePath thực tế (N5).
        core.DownloadStarting += (_, e) =>
        {
            var downloadDir = _root.DownloadDir(id);
            Directory.CreateDirectory(downloadDir);
            var safePath = _downloadTracker.ReservePath(id, downloadDir, e.ResultFilePath);
            e.ResultFilePath = safePath;
            if (_isSelftest) e.Handled = true;

            _log.LogDownloadStart(accId, LogValue.FromExtension(safePath));

            int released = 0;
            var op = e.DownloadOperation;
            op.StateChanged += (_, _) =>
            {
                if (op.State is CoreWebView2DownloadState.Completed or CoreWebView2DownloadState.Interrupted)
                {
                    if (Interlocked.Exchange(ref released, 1) == 0)
                        _downloadTracker.Release(id, safePath);

                    // N5: kiểm tra in_account_dir và dung lượng theo op.ResultFilePath thực tế lúc hoàn tất.
                    var actualPath = op.ResultFilePath;
                    bool inDir = !string.IsNullOrWhiteSpace(actualPath) && SpikeRoot.IsUnder(actualPath, downloadDir);
                    long bytes = op.BytesReceived;
                    if (op.State == CoreWebView2DownloadState.Completed && inDir && File.Exists(actualPath))
                    {
                        try { bytes = new FileInfo(actualPath).Length; } catch { /* dùng BytesReceived */ }
                    }
                    var finalState = op.State == CoreWebView2DownloadState.Completed
                        ? DownloadFinalState.Completed
                        : DownloadFinalState.Interrupted;
                    _log.LogDownloadDone(accId, bytes, inDir, finalState);
                    DownloadCompleted?.Invoke(new DownloadCompletedInfo(id, actualPath ?? string.Empty, bytes, inDir, finalState));
                }
            };
        };

        // 8. Cửa sổ con: chặn điều hướng ra host ngoài danh sách -> hủy + mở trình duyệt mặc định (N3).
        if (isPopup)
        {
            core.NavigationStarting += (_, e) =>
            {
                var navAct = NewWindowPolicy.ClassifyChildNavigation(e.Uri, extraDomains);
                if (navAct == ChildNavigationAction.Allow) return;

                e.Cancel = true;
                var navHost = LogValue.FromHost(e.Uri);
                if (navAct == ChildNavigationAction.CancelAndOpenExternal)
                {
                    _log.LogNewWindow(accId, navHost, NewWindowLogAction.ChildNavExternal);
                    OpenExternalBrowser(accId, e.Uri);
                }
                else
                {
                    _log.LogNewWindow(accId, navHost, NewWindowLogAction.ChildNavBlocked);
                }
            };
        }

        // 9. NewWindowRequested -> host nền tảng/đăng nhập: cửa sổ WPF con cùng env/profile;
        // about:blank/rỗng do người dùng bấm -> WebView ẩn chờ điều hướng http(s) đầu tiên (N3);
        // host khác -> trình duyệt mặc định.
        core.NewWindowRequested += async (_, e) =>
        {
            var action = NewWindowPolicy.Classify(e.Uri, e.IsUserInitiated, extraDomains);
            var host = LogValue.FromHost(e.Uri);
            var logAction = action switch
            {
                NewWindowAction.ChildWindow => NewWindowLogAction.ChildWindow,
                NewWindowAction.ExternalBrowser => NewWindowLogAction.ExternalBrowser,
                NewWindowAction.DeferredPopup => NewWindowLogAction.DeferredPopup,
                _ => NewWindowLogAction.Block,
            };
            _log.LogNewWindow(accId, host, logAction);
            e.Handled = true;

            if (action == NewWindowAction.ExternalBrowser)
            {
                OpenExternalBrowser(accId, e.Uri);
                return;
            }
            if (action == NewWindowAction.Block) return;

            var deferral = e.GetDeferral();
            if (action == NewWindowAction.DeferredPopup)
            {
                try { await CatchDeferredPopupAsync(s, e, env, extraDomains); }
                catch (Exception ex) { _log.LogError(accId, ErrorAction.PopupCatch, LogValue.FromException(ex), ex.HResult); }
                finally { deferral.Complete(); }
                return;
            }

            PopupWindow? popup = null;
            try
            {
                popup = new PopupWindow(id, host.Value);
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
                // V8: đóng cửa sổ con bị lỗi để không để lại cửa sổ trống.
                try { popup?.Close(); } catch { /* bỏ qua */ }
                _log.LogError(accId, ErrorAction.NewWin, LogValue.FromException(ex), ex.HResult);
            }
            finally
            {
                deferral.Complete();
            }
        };

        // 10. ProcessFailed
        if (!isPopup)
        {
            core.ProcessFailed += (_, e) =>
            {
                var kind = e.ProcessFailedKind;
                var safeKind = LogValue.FromProcessFailedKind(kind.ToString());
                _log.LogProcessFailed(accId, safeKind);
                if (kind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
                {
                    if (_mode == IsolationMode.Profile) _sharedEnvTask = null;
                    s.FailReason = safeKind.Value;
                    s.State = AccountRunState.Failed;
                    SessionUpdated?.Invoke(s);
                }
                else if (kind == CoreWebView2ProcessFailedKind.RenderProcessExited)
                {
                    s.FailReason = safeKind.Value;
                    s.State = AccountRunState.Failed;
                    SessionUpdated?.Invoke(s);
                }
            };
        }
    }

    /// <summary>
    /// N3 (theo mẫu MultiDepLao WebAccountHost.CatchPopupAsync):
    /// Popup trống (about:blank / URI rỗng) -> cửa sổ ẩn cùng env/profile; lần điều hướng http(s) đầu tiên quyết định:
    /// host thuộc danh sách -> hiện cửa sổ con (giữ nguyên window.opener); ngoài danh sách -> hủy + mở trình duyệt mặc định;
    /// tự hủy sau 15 giây nếu không có điều hướng http(s).
    /// </summary>
    private async Task CatchDeferredPopupAsync(
        WebAccountSession s,
        CoreWebView2NewWindowRequestedEventArgs e,
        CoreWebView2Environment env,
        IReadOnlyList<string>? extraDomains)
    {
        var accId = s.AccountId;
        var id = s.Id;
        PopupWindow? popup = null;
        DispatcherTimer? timeoutTimer = null;
        bool decided = false;

        void CloseIfUndecided(bool isTimeout)
        {
            if (decided) return;
            decided = true;
            timeoutTimer?.Stop();
            if (isTimeout)
                _log.LogNewWindow(accId, LogValue.FromHost("about:blank"), NewWindowLogAction.PopupTimeout);
            try { popup?.Close(); } catch { /* bỏ qua */ }
        }

        try
        {
            popup = new PopupWindow(id, "about", hiddenCatcher: true);
            s.Popups.Add(popup);
            popup.Closed += (_, _) =>
            {
                decided = true;
                timeoutTimer?.Stop();
                s.Popups.Remove(popup);
            };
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

            // Luôn chặn external scheme ngay cả trong pha chờ (N2).
            popupCore.LaunchingExternalUriScheme += (_, extArgs) =>
            {
                extArgs.Cancel = true;
                _log.LogExternalScheme(accId, LogValue.FromExternalScheme(extArgs.Uri), blocked: true);
            };

            popupCore.WindowCloseRequested += (_, _) =>
            {
                decided = true;
                timeoutTimer?.Stop();
                try { popup.Close(); } catch { /* bỏ qua */ }
            };

            popupCore.NavigationStarting += (_, navArgs) =>
            {
                if (decided) return;
                if (!Uri.TryCreate(navArgs.Uri, UriKind.Absolute, out var u))
                {
                    navArgs.Cancel = true;
                    return;
                }
                if (u.Scheme.Equals("about", StringComparison.OrdinalIgnoreCase))
                    return;

                if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps)
                {
                    navArgs.Cancel = true;
                    _log.LogNewWindow(accId, LogValue.FromHost(navArgs.Uri), NewWindowLogAction.Block);
                    return;
                }

                // Lần điều hướng http(s) đầu tiên quyết định số phận popup.
                decided = true;
                timeoutTimer?.Stop();
                var navHost = LogValue.FromHost(navArgs.Uri);

                if (NewWindowPolicy.IsHostAllowed(u.Host, extraDomains))
                {
                    _log.LogNewWindow(accId, navHost, NewWindowLogAction.ChildWindow);
                    HookCoreEvents(s, popupCore, env, isPopup: true);
                    popup.PromoteToVisible(id, navHost.Value);
                }
                else
                {
                    navArgs.Cancel = true;
                    _log.LogNewWindow(accId, navHost, NewWindowLogAction.ExternalBrowser);
                    OpenExternalBrowser(accId, navArgs.Uri);
                    try { popup.Close(); } catch { /* bỏ qua */ }
                }
            };

            timeoutTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
            timeoutTimer.Tick += (_, _) => CloseIfUndecided(isTimeout: true);
            timeoutTimer.Start();

            e.NewWindow = popupCore;
        }
        catch
        {
            CloseIfUndecided(isTimeout: false);
            throw;
        }
    }

    private void OpenExternalBrowser(AccountId accId, string? rawUri)
    {
        if (!Uri.TryCreate(rawUri, UriKind.Absolute, out var u)
            || (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps))
            return;
        try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { _log.LogError(accId, ErrorAction.OpenExt, LogValue.FromException(ex), ex.HResult); }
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
                _log.LogMemory(s.AccountId, IsolationMode.Udf, sample.ProcessCount, sample.PrivateMb, sample.WorkingSetMb);
            }

            var totalSample = new MemorySample(totalProcs, totalPriv, totalWs);
            _log.LogMemory(LogScope.Total, IsolationMode.Udf, totalSample.ProcessCount, totalSample.PrivateMb, totalSample.WorkingSetMb, MemoryLogNote.Accounts, measured.Count);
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
            _log.LogMemory(LogScope.SharedTotal, IsolationMode.Profile, totalSample.ProcessCount, totalSample.PrivateMb, totalSample.WorkingSetMb, MemoryLogNote.Accounts, live.Count);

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
                    _log.LogError(LogScope.SharedTotal, ErrorAction.ExtProcInfo, LogValue.FromException(ex), ex.HResult);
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
                var note = ownWs.ContainsKey(s.Id) ? MemoryLogNote.OwnPlusShared : MemoryLogNote.SharedEven;
                _log.LogMemory(s.AccountId, IsolationMode.Profile, 0, pMb, wMb, note);
            }

            return totalSample.WorkingSetMb;
        }
    }

    private void CleanupOrphanView(WebView2 view)
    {
        try { _hostContainer.Children.Remove(view); } catch { /* bỏ qua */ }
        try { view.Dispose(); } catch { /* bỏ qua */ }
    }

    private void DisposeSessionView(WebAccountSession s)
    {
        s.Generation++;
        s.Closed = true;
        _downloadTracker.ReleaseAll(s.Id);

        foreach (var p in s.Popups.ToList())
        {
            try { p.Close(); } catch { /* bỏ qua */ }
        }
        s.Popups.Clear();

        var v = s.View;
        s.View = null;
        if (v == null) return;
        CleanupOrphanView(v);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var s in Sessions) DisposeSessionView(s);
    }
}
