// Logic dán theo MultiDepLao src/MultiDepLao.App/GlueController.cs (GPL-3.0) — rút gọn cho 4 TK spike,
// thêm badge (TITLE/FLASH), FOCUS, MEM. Chạy trên UI thread. KHÔNG ghi tiêu đề thô vào log.
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using NativeSpike.Core;
using NativeSpike.Win32;
using static NativeSpike.Win32.Native;

namespace NativeSpike.App;

public sealed class AccountSlot : INotifyPropertyChanged
{
    public AccountId Acc { get; }
    public AccountSlot(AccountId acc) { Acc = acc; }

    private string _status = "Tắt", _badge = "", _mem = "";
    public string Status { get => _status; set { _status = value; Notify(); } }
    public string Badge { get => _badge; set { _badge = value; Notify(); } }
    public string Mem { get => _mem; set { _mem = value; Notify(); } }
    public string Display => $"{Acc.Value}   [{Status}]   {(Badge.Length > 0 ? "badge " + Badge + "   " : "")}{Mem}";

    internal VerifiedProcess? Proc;
    internal HashSet<uint> Tree = new();
    internal GlueWindow? Glue;
    internal WinEventWatcher? Watcher;
    internal DispatcherTimer? Trailing;
    internal (RECT rect, bool visible)? Keep;
    internal bool GlueWanted = true;
    /// <summary>Tuần tự hóa Bật / Đóng êm / Ép tắt của cùng một TK (thao tác thứ hai khi đang bận bị từ chối, ghi BUSY).</summary>
    internal readonly SemaphoreSlim Op = new(1, 1);
    internal bool Closing;
    internal int Flashes;

    public bool Running => Proc != null;
    public IntPtr MainHwnd => Glue?.Hwnd ?? IntPtr.Zero;
    public bool Attached => Glue is { IsAttached: true };

    public WindowKind Kind => Acc.Platform switch
    {
        NativePlatform.ZaloPc => WindowKind.Zalo,
        NativePlatform.TelegramDesktop => WindowKind.Qt,
        _ => WindowKind.Dummy,
    };

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Notify()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }
}

public sealed record GlueReport(bool Attached, bool RectMatch, bool OwnerIsHost, bool TopLevel, bool Framed, bool Fixed, string ClassName, RECT Rect, RECT Target);

public sealed class SpikeController : IDisposable
{
    public SpikeRoot Root { get; }
    public SafeLog Log { get; }
    public PidGate Gate { get; }
    public ProcessControl Ctl { get; }
    public Launcher Launcher { get; }
    public ObservableCollection<AccountSlot> Slots { get; } = new();
    public AccountSlot? Selected { get; private set; }
    public TitleTracker Titles { get; } = new();
    /// <summary>Theo dõi registry HKCU CHỈ ĐỌC (protocol / Run) trước khi chạy và sau khi đóng mỗi TK.</summary>
    public RegWatch Reg { get; }
    /// <summary>true (mặc định, như MultiDepLao): dán kèm WS_EX_TOOLWINDOW. false (<c>--no-toolwindow</c>): chỉ owner —
    /// selftest cho thấy khi đó shell vẫn báo HSHELL_FLASH, còn tool window thì không.</summary>
    public static bool UseToolWindow { get; set; } = true;

    private readonly Window _window;
    private readonly FrameworkElement _panel;
    private readonly DispatcherTimer _tick, _mem;
    private ForegroundWatcher? _fg;
    private string? _lastFocus;
    private RECT _lastRect;
    private bool _disposed;

    public SpikeController(SpikeRoot root, IEnumerable<AccountId> accounts, Window window, FrameworkElement panel)
    {
        Root = root;
        Directory.CreateDirectory(root.LogsDir);
        Log = new SafeLog(root.LogFile);
        Gate = new PidGate(root, WinProcessProbe.Instance);
        Ctl = new ProcessControl(root, Gate, Log);
        Launcher = new Launcher(root, new ZaloInstall(root, log: Log), WinProcessProbe.Instance, Log);
        Reg = new RegWatch(root.Root);
        _window = window; _panel = panel;
        foreach (var a in accounts) Slots.Add(new AccountSlot(a));
        foreach (var s in Slots)
            if (s.Acc.Platform == NativePlatform.TelegramDesktop && !Launcher.HasTelegramEngine) s.Status = "Chưa có engine";
        _tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _tick.Tick += (_, _) => Tick();
        _mem = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
        _mem.Tick += (_, _) => MeasureAll("timer");
    }

    public void Start()
    {
        _fg = new ForegroundWatcher();
        _fg.Changed += OnForeground;
        Log.Info(null, "START", $"root_is_default={(Environment.GetEnvironmentVariable(SpikeRoot.EnvVar) == null ? "true" : "false")} pid={Environment.ProcessId} fg_hook={(_fg.Ok ? "ok" : "fail")}");
        Reg.Check(Log, null, "start");
        _tick.Start();
        _mem.Start();
    }

    public IntPtr HostHwnd => new WindowInteropHelper(_window).Handle;
    private bool Minimized => _window.WindowState == WindowState.Minimized;

    /// <summary>Vùng dán: pixel thiết bị, tọa độ màn hình. Null khi chưa dựng được.</summary>
    public RECT? PanelScreenRect()
    {
        if (!_panel.IsLoaded || Minimized || PresentationSource.FromVisual(_panel) == null) return null;
        var dpi = VisualTreeHelper.GetDpi(_panel);
        var tl = _panel.PointToScreen(new Point(0, 0));
        int w = (int)Math.Round(_panel.ActualWidth * dpi.DpiScaleX), h = (int)Math.Round(_panel.ActualHeight * dpi.DpiScaleY);
        if (w <= 0 || h <= 0) return null;
        return RECT.FromXywh((int)Math.Round(tl.X), (int)Math.Round(tl.Y), w, h);
    }

    public AccountSlot SlotOf(AccountId acc) => Slots.First(s => s.Acc == acc);

    // ------------------------------------------------------------ chọn TK

    public void SetSelected(AccountSlot? s)
    {
        Selected = s;
        var rect = PanelScreenRect();
        foreach (var x in Slots) Reconcile(x, rect);
    }

    private bool DesiredHidden(AccountSlot s) => Selected != s || Minimized;

    private void Reconcile(AccountSlot s, RECT? rect)
    {
        var g = s.Glue;
        if (g == null || !g.IsAttached || s.Closing) return;
        bool want = DesiredHidden(s);
        if (g.UserHidden != want)
        {
            if (!want && rect != null) g.Sync(rect.Value);
            g.SetHidden(want);
            if (!want && rect != null) { g.Sync(rect.Value); ArmTrailing(s); }
        }
        else if (!want && rect != null) g.EnsureShown(rect.Value);
        else if (want && IsWindow(g.Hwnd) && IsWindowVisible(g.Hwnd)) g.SetHidden(true);   // app tự hiện khi đang ẩn
        if (Minimized && IsWindow(g.Hwnd) && IsWindowVisible(g.Hwnd)) g.HostMinimized(true);
    }

    // ------------------------------------------------------------ bật

    public async Task<bool> StartAsync(AccountSlot s, CancellationToken ct = default)
    {
        if (!s.Op.Wait(0)) { Log.Info(s.Acc.Value, "BUSY", "op=start"); return false; }
        try
        {
            var existing = Gate.VerifyAccount(s.Acc);
            if (existing.Ok)
            {
                s.Proc = existing.Process; s.Status = "Đang chạy";
                Log.Info(s.Acc.Value, "ADOPT", $"pid={existing.Process!.Pid}");
                return true;
            }
            s.Status = "Đang chuẩn bị";
            var progress = new Progress<double>(p => s.Status = p < 1 ? $"Đang chép nocap {p:P0}" : "Đang chuẩn bị");
            LaunchPlan plan;
            try { plan = await Launcher.PlanAsync(s.Acc, progress, ct); }
            catch (NoEngineException)
            {
                s.Status = "Chưa có engine";
                Log.Warn(s.Acc.Value, "NO_ENGINE", null);
                return false;
            }
            Reg.Check(Log, s.Acc.Value, "before_launch");
            s.Proc = Launcher.Start(plan);
            s.Tree = new HashSet<uint> { (uint)s.Proc.Pid };
            s.Flashes = 0;
            Titles.Reset(s.Acc.Value);
            s.Status = "Đang chạy";
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            s.Status = "Lỗi";
            Log.Error(s.Acc.Value, "LAUNCH_FAIL", $"error={ex.GetType().Name} hresult=0x{ex.HResult:X8} at={ex.TargetSite?.Name}");
            Debug.WriteLine(ex);
            return false;
        }
        finally { s.Op.Release(); }
    }

    // ------------------------------------------------------------ vòng 1 giây

    public void Tick()
    {
        if (_disposed) return;
        foreach (var s in Slots)
        {
            if (s.Proc == null || s.Closing) continue;
            try
            {
                var r = Gate.Recheck(s.Proc);
                if (!r.Ok)
                {
                    if (!r.Gone) Log.Warn(s.Acc.Value, "REFUSE", $"pid={s.Proc.Pid} reason={r.Reason} scope=tick");
                    DropProcess(s, r.Gone ? "exited" : "identity");
                    continue;
                }
                s.Tree = Ctl.TreePids(s.Proc);
                EnsureWindow(s);
                ReadTitle(s);
                Reconcile(s, PanelScreenRect());
            }
            catch (Exception ex) { Log.Error(s.Acc.Value, "TICK_FAIL", $"error={ex.GetType().Name}"); }
        }
    }

    private static long Area(IntPtr h) { var r = NormalRect(h); return (long)r.Width * r.Height; }

    private void EnsureWindow(AccountSlot s)
    {
        var cur = s.Glue;
        if (cur != null && IsWindow(cur.Hwnd) && s.Tree.Contains(PidOf(cur.Hwnd)))
        {
            if (cur.StyleTampered())
            {
                s.Keep = cur.Forget("app_changed_style");
                Log.Info(s.Acc.Value, "GLUE", $"event=style_changed style={Hex(Style(cur.Hwnd))} reattach=true");
            }
            if (!cur.IsAttached && s.GlueWanted) { TryAttach(s); return; }
            bool ours = cur.UserHidden || IsWindowVisible(cur.Hwnd);
            if (ours && !cur.IsFixed) return;   // cửa sổ chính ổn định
            var cand = WindowFinder.Find(s.Kind, (uint)s.Proc!.Pid, s.Tree);
            if (cand == IntPtr.Zero || cand == cur.Hwnd) return;
            if (ours && Area(cand) <= Area(cur.Hwnd)) return;
            Log.Info(s.Acc.Value, "DETECT", $"event=main_window_changed class={ClassOf(cand)}");
            cur.Restore("main_window_changed");
            NewGlue(s, cand);
            if (s.GlueWanted) TryAttach(s);
            return;
        }
        if (cur != null)
        {
            Log.Info(s.Acc.Value, "DETECT", "event=window_gone");
            cur.Restore("window_gone");
            s.Watcher?.Dispose(); s.Watcher = null;
            s.Glue = null; s.Keep = null;
        }
        var h = WindowFinder.Find(s.Kind, (uint)s.Proc!.Pid, s.Tree);
        if (h == IntPtr.Zero) return;
        NewGlue(s, h);
        if (s.GlueWanted) TryAttach(s);
    }

    private void NewGlue(AccountSlot s, IntPtr h)
    {
        var acc = s.Acc.Value;
        uint pid = PidOf(h);
        s.Glue = new GlueWindow(pid, h, m => Log.Info(acc, "GLUE", m)) { UseToolWindow = UseToolWindow };
        s.Keep = null;
        Log.Info(acc, "DETECT", $"event=main_window class={ClassOf(h)} pid={pid} root={(pid == (uint)s.Proc!.Pid ? "true" : "false")} fixed={B(s.Glue.IsFixed)}");
        s.Watcher?.Dispose();
        s.Watcher = new WinEventWatcher(pid, h, m => Log.Info(acc, "WATCH", m));
        if (s.Trailing == null)
        {
            s.Trailing = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(GluePolicy.TrailingMs) };
            s.Trailing.Tick += (_, _) =>
            {
                s.Trailing.Stop();
                var r = PanelScreenRect();
                if (r != null && s.Glue != null) { s.Glue.Enforce(r.Value, Minimized, true); s.Glue.Nudge(r.Value); }
            };
        }
        s.Watcher.TargetShown += () => { if (s.Glue is { IsAttached: true }) Reconcile(s, null); };
        s.Watcher.TargetDestroyed += () =>   // cửa sổ chính chết: tìm lại ngay thay vì chờ Tick 1 s
        {
            if (_disposed || s.Closing || s.Proc == null) return;
            try { EnsureWindow(s); } catch (Exception ex) { Log.Error(acc, "DETECT", $"error={ex.GetType().Name}"); }
        };
        s.Watcher.TargetLocationChanged += () =>
        {
            if (s.Glue is { IsAttached: true, UserHidden: true } pg) { pg.KeepParked(); return; }
            var r = PanelScreenRect();
            if (r == null || s.Glue is not { IsAttached: true }) return;
            s.Glue.Enforce(r.Value, Minimized, false);
            ArmTrailing(s);
        };
        s.Watcher.TargetMoveSizeStart += () => s.Glue?.CancelUserMove();
        s.Watcher.TargetMoveSizeEnd += () =>
        {
            var r = PanelScreenRect();
            if (r == null || s.Glue is not { IsAttached: true }) return;
            s.Glue.Enforce(r.Value, Minimized, true);
            ArmTrailing(s);
        };
    }

    private static void ArmTrailing(AccountSlot s) { if (s.Trailing != null) { s.Trailing.Stop(); s.Trailing.Start(); } }

    private void TryAttach(AccountSlot s)
    {
        var g = s.Glue; var rect = PanelScreenRect();
        if (g == null || rect == null || s.Closing) return;
        var keep = s.Keep; s.Keep = null;
        if (!g.Attach(HostHwnd, rect.Value, DesiredHidden(s), keep?.rect, keep?.visible)) return;
        if (g.PendingNudge) ArmTrailing(s);
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        t.Tick += (_, _) => { t.Stop(); if (!_disposed) LogGlue(s, "attach"); };
        t.Start();
    }

    /// <summary>Đo trạng thái dán hiện tại (rect khớp vùng chủ, owner = host, vẫn là top-level = không SetParent).</summary>
    public GlueReport? CheckGlue(AccountSlot s)
    {
        var g = s.Glue; var panel = PanelScreenRect();
        if (g == null || !IsWindow(g.Hwnd) || panel == null) return null;
        var r = Rect(g.Hwnd); var t = g.TargetFor(panel.Value);
        return new GlueReport(g.IsAttached, !GluePolicy.IsOff(r, t), GetWindow(g.Hwnd, GW_OWNER) == HostHwnd, IsTopLevel(g.Hwnd),
            (Style(g.Hwnd) & WS_CAPTION) == WS_CAPTION, g.IsFixed, ClassOf(g.Hwnd), r, t);
    }

    public GlueReport? LogGlue(AccountSlot s, string reason)
    {
        var rep = CheckGlue(s);
        if (rep == null) return null;
        bool shown = s.Glue is { UserHidden: false };
        Log.Info(s.Acc.Value, "GLUE", $"reason={reason} class={rep.ClassName} attached={B(rep.Attached)} shown={B(shown)} fixed={B(rep.Fixed)} " +
            $"rect_match={(shown ? B(rep.RectMatch) : "n/a")} owner_is_host={B(rep.OwnerIsHost)} toplevel={B(rep.TopLevel)} framed={B(rep.Framed)} " +
            $"toolwindow={B((ExStyle(s.Glue!.Hwnd) & WS_EX_TOOLWINDOW) != 0)} " +
            $"w={rep.Rect.Width} h={rep.Rect.Height}");
        return rep;
    }

    private static string B(bool b) => b ? "true" : "false";

    // ------------------------------------------------------------ đồng bộ theo cửa sổ chủ

    public void SyncSelected(bool force)
    {
        var rect = PanelScreenRect();
        if (rect == null) return;
        if (!force && rect.Value.Same(_lastRect)) return;
        _lastRect = rect.Value;
        if (Selected is { Glue: { IsAttached: true, UserHidden: false } g }) { g.Sync(rect.Value); ArmTrailing(Selected); }
    }

    public void HostStateChanged()
    {
        bool min = Minimized;
        foreach (var s in Slots) s.Glue?.HostMinimized(min);
        if (!min) { SyncSelected(true); SetSelected(Selected); }
    }

    // ------------------------------------------------------------ badge

    public void ReadTitle(AccountSlot s)
    {
        var h = s.MainHwnd;
        if (h == IntPtr.Zero || !s.Tree.Contains(PidOf(h))) return;
        var info = TitleProbe.Read(h);
        if (info == null) return;
        if (Titles.Update(s.Acc.Value, info))
        {
            Log.Info(s.Acc.Value, "TITLE", info.ToLogFields());
            s.Badge = info.Count?.ToString() ?? (s.Flashes > 0 ? "*" : "");
        }
    }

    private AccountSlot? SlotOfHwnd(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return null;
        uint pid = PidOf(hwnd);
        return Slots.FirstOrDefault(s => s.Proc != null && s.Tree.Contains(pid));
    }

    /// <summary>Thông điệp SHELLHOOK (RegisterShellHookWindow trên cửa sổ chủ). Chỉ xét HWND thuộc cây của TK.</summary>
    public void OnShellHook(int code, IntPtr hwnd)
    {
        var s = SlotOfHwnd(hwnd);
        if (s == null) return;
        if (code == HSHELL_FLASH)
        {
            s.Flashes++;
            Log.Info(s.Acc.Value, "FLASH", $"n={s.Flashes} main={B(hwnd == s.MainHwnd)} glued={B(s.Attached)}");
            if (s.Badge.Length == 0) s.Badge = "*";
        }
        else if ((code & 0x7FFF) == HSHELL_REDRAW) ReadTitle(s);
    }

    private void OnForeground(IntPtr hwnd)
    {
        string key; AccountSlot? s = null;
        if (hwnd == HostHwnd) key = "host";
        else if ((s = SlotOfHwnd(hwnd)) != null) key = "acc:" + s.Acc.Value + ":" + hwnd;
        else key = "other";
        if (key == _lastFocus) return;
        bool wasRelated = _lastFocus != null && _lastFocus != "other";
        _lastFocus = key;
        if (s != null)
            Log.Info(s.Acc.Value, "FOCUS", $"fg=account main={B(hwnd == s.MainHwnd)} class={ClassOf(hwnd)} glued={B(s.Attached)} selected={B(Selected == s)}");
        else if (key == "host") Log.Info(null, "FOCUS", "fg=host");
        else if (wasRelated) Log.Info(null, "FOCUS", "fg=other");
    }

    /// <summary>Foreground hiện tại có là HWND chính của TK không.</summary>
    public bool ForegroundIs(AccountSlot s) => s.MainHwnd != IntPtr.Zero && GetForegroundWindow() == s.MainHwnd;

    // ------------------------------------------------------------ RAM

    public void MeasureAll(string reason)
    {
        foreach (var s in Slots) Measure(s, reason);
    }

    public MemSample? Measure(AccountSlot s, string reason)
    {
        if (s.Proc == null) return null;
        var chk = Gate.Recheck(s.Proc);
        if (!chk.Ok) return null;
        var m = Ctl.Measure(s.Proc);
        Log.Info(s.Acc.Value, "MEM", $"procs={m.Procs} private_mb={m.PrivateMb:F1} ws_mb={m.WorkingSetMb:F1} reason={reason}");
        SafeLog.AppendMemCsv(Root.MemCsv, DateTimeOffset.Now, s.Acc.Value, m.Procs, m.PrivateMb, m.WorkingSetMb);
        s.Mem = $"{m.PrivateMb:F0}/{m.WorkingSetMb:F0} MB ({m.Procs})";
        return m;
    }

    // ------------------------------------------------------------ đóng

    /// <summary>Đóng êm: WM_CLOSE (qua chốt PID) khi cửa sổ vẫn đang dán, chờ ≤ timeout. Hết giờ thì trả cửa sổ về nguyên trạng.</summary>
    public async Task<CloseOutcome> CloseGracefulAsync(AccountSlot s, TimeSpan? timeout = null)
    {
        if (!s.Op.Wait(0)) { Log.Info(s.Acc.Value, "BUSY", "op=close"); return CloseOutcome.Busy; }
        try
        {
            if (s.Proc == null)
            {
                var g0 = Ctl.Verify(s.Acc);   // ghi REFUSE nếu chốt sai
                if (!g0.Ok) return g0.Gone ? CloseOutcome.AlreadyGone : CloseOutcome.Refused;
                s.Proc = g0.Process;
            }
            s.Closing = true;
            var r = await Ctl.CloseGracefulAsync(s.Acc, timeout ?? TimeSpan.FromSeconds(10));
            if (r is CloseOutcome.Closed or CloseOutcome.AlreadyGone) DropProcess(s, "closed");
            else
            {
                s.Glue?.Restore("graceful_" + r);
                s.Status = r == CloseOutcome.Refused ? "Từ chối đóng" : "Chưa thoát (Ép tắt?)";
            }
            return r;
        }
        finally { s.Closing = false; s.Op.Release(); }
    }

    public async Task<CloseOutcome> ForceKillAsync(AccountSlot s)
    {
        if (!s.Op.Wait(0)) { Log.Info(s.Acc.Value, "BUSY", "op=force"); return CloseOutcome.Busy; }
        s.Closing = true;
        try
        {
            // Chỉ trả cửa sổ về nguyên trạng khi chốt PID qua (không đụng cửa sổ nếu bị từ chối).
            if (Gate.VerifyAccount(s.Acc).Ok) s.Glue?.Restore("force");
            var r = await Ctl.ForceKillAsync(s.Acc);
            if (r is CloseOutcome.Closed or CloseOutcome.AlreadyGone) DropProcess(s, "killed");
            else s.Status = r == CloseOutcome.Refused ? "Từ chối ép tắt" : "Lỗi ép tắt";
            return r;
        }
        finally { s.Closing = false; s.Op.Release(); }
    }

    private void DropProcess(AccountSlot s, string reason)
    {
        try { if (s.Glue != null && IsWindow(s.Glue.Hwnd)) s.Glue.Restore(reason); } catch { }
        s.Watcher?.Dispose(); s.Watcher = null;
        s.Trailing?.Stop();
        s.Glue = null; s.Keep = null;
        s.Proc = null; s.Tree = new();
        Titles.Reset(s.Acc.Value);
        s.Status = "Tắt"; s.Badge = ""; s.Mem = "";
        Log.Info(s.Acc.Value, "STOPPED", $"reason={reason}");
        Reg.Check(Log, s.Acc.Value, "after_close");
    }

    // ------------------------------------------------------------ gắn/tháo, thư mục

    public void ToggleGlue(AccountSlot s)
    {
        if (s.Glue is { IsAttached: true } g)
        {
            s.GlueWanted = false;
            g.Restore("user_detach");
            Log.Info(s.Acc.Value, "GLUE", "event=detach");
        }
        else
        {
            s.GlueWanted = true;
            if (s.Glue != null) TryAttach(s);
            Log.Info(s.Acc.Value, "GLUE", "event=attach_request");
        }
    }

    public void OpenFolder(AccountSlot s)
    {
        var dir = Root.AccountDir(s.Acc);
        Directory.CreateDirectory(dir);
        Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { dir }, UseShellExecute = false })?.Dispose();
    }

    public void OpenLogs()
    {
        Directory.CreateDirectory(Root.LogsDir);
        Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { Root.LogsDir }, UseShellExecute = false })?.Dispose();
    }

    /// <summary>Trả mọi cửa sổ về nguyên trạng (KHÔNG tắt tiến trình: lần sau nhận lại qua od.pid).</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _tick.Stop(); _mem.Stop();
        _fg?.Dispose();
        foreach (var s in Slots)
        {
            try { s.Glue?.Restore("app_exit"); } catch { }
            s.Watcher?.Dispose();
            s.Trailing?.Stop();
        }
        Log.Info(null, "EXIT", null);
    }
}
