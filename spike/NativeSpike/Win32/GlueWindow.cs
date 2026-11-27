// Nguồn: MultiDepLao src/MultiDepLao.Win32/GlueWindow.cs (GPL-3.0) — bỏ phần khóa app, đổi chữ "Zalo" thành "app" trong log.
using static NativeSpike.Win32.Native;

namespace NativeSpike.Win32;

/// <summary>
/// "Dán" một cửa sổ native (không reparent, KHÔNG SetParent) vào vùng hiển thị của host: gỡ khung, owner = host
/// (GWLP_HWNDPARENT), tool window, đặt rect theo vùng (pixel thiết bị, tọa độ màn hình). Mọi thao tác ghi qua Guard
/// (hwnd còn tồn tại và thuộc đúng pid đã chốt). Thread-safe (lock).
/// </summary>
public sealed class GlueWindow
{
    private const long FrameBits = WS_CAPTION | WS_THICKFRAME | WS_MINIMIZEBOX | WS_MAXIMIZEBOX | WS_SYSMENU;
    private const uint SyncFlags = SWP_NOZORDER | SWP_NOOWNERZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS;

    public const int ParkWidthDip = 844;

    private readonly object _lock = new();
    private readonly Action<string> _log;
    public uint Pid { get; }
    public IntPtr Hwnd { get; }
    public bool IsAttached { get; private set; }
    public bool UserHidden { get; private set; }
    public bool UseToolWindow { get; set; } = true;

    private long _origStyle, _origExStyle, _appliedStyle;
    private IntPtr _origOwner;
    private RECT _origRect;
    private bool _origVisible, _haveOrig, _hostHidden;

    /// <summary>Cửa sổ cố định kích thước (không WS_THICKFRAME, vd màn hình QR) → canh giữa, không ép kích thước.</summary>
    public bool IsFixed => ((_haveOrig ? _origStyle : Style(Hwnd)) & WS_THICKFRAME) == 0;

    private DateTime _lastCorrection = DateTime.MinValue;
    private DateTime _lastCorrectionLog = DateTime.MinValue;
    public int Corrections { get; private set; }

    public GlueWindow(uint pid, IntPtr hwnd, Action<string> log) { Pid = pid; Hwnd = hwnd; _log = log; }

    private bool Guard(string op)
    {
        if (!IsWindow(Hwnd)) { _log($"guard op={op} hwnd_gone=true"); return false; }
        if (PidOf(Hwnd) != Pid) { _log($"guard op={op} pid_mismatch=true refused=true"); return false; }
        return true;
    }

    private bool GuardResponsive(string op)
    {
        if (!Guard(op)) return false;
        if (!Responsive(Hwnd, 1000)) { _log($"guard op={op} not_responding=true"); return false; }
        return true;
    }

    public string Describe()
    {
        var r = Rect(Hwnd);
        return $"hwnd=0x{Hwnd.ToInt64():X} class={ClassOf(Hwnd)} style={Hex(Style(Hwnd))} ex={Hex(ExStyle(Hwnd))} " +
               $"owner=0x{GetWindow(Hwnd, GW_OWNER).ToInt64():X} rect={r} vis={IsWindowVisible(Hwnd)} dpi={GetDpiForWindow(Hwnd)}";
    }

    private RECT? RestoreIfMinimized()
    {
        if (!IsIconic(Hwnd)) return null;
        var normal = NormalRect(Hwnd);
        ShowWindowAsync(Hwnd, SW_RESTORE);
        var t0 = DateTime.Now;
        while (IsIconic(Hwnd) && (DateTime.Now - t0).TotalMilliseconds < 2000) Thread.Sleep(30);
        return normal;
    }

    private void SaveOriginal(RECT? keepRect, bool? keepVisible)
    {
        _origStyle = Style(Hwnd);
        _origExStyle = ExStyle(Hwnd);
        _origOwner = GetWindow(Hwnd, GW_OWNER);
        _origRect = keepRect ?? NormalRect(Hwnd);
        _origVisible = keepVisible ?? IsWindowVisible(Hwnd);
        SanitizeOriginal();
        _haveOrig = true;
        _lastCorrectionLog = DateTime.MinValue;
        Corrections = 0;
    }

    /// <summary>Cửa sổ còn trạng thái "đã dán" từ lần chạy trước (host chết) → chuẩn hóa trạng thái gốc để Restore hợp lý.</summary>
    private void SanitizeOriginal()
    {
        // Kẹt trạng thái dán: không caption + (tool window HOẶC owner là cửa sổ đã chết / của tiến trình khác — chế độ --no-toolwindow).
        bool ownerForeign = _origOwner != IntPtr.Zero && (!IsWindow(_origOwner) || PidOf(_origOwner) != Pid);
        bool stuck = (_origStyle & WS_CAPTION) != WS_CAPTION && ((_origExStyle & WS_EX_TOOLWINDOW) != 0 || ownerForeign);
        if (stuck)
        {
            _origStyle |= WS_CAPTION | FrameBits;
            _origExStyle = (_origExStyle & ~WS_EX_TOOLWINDOW) | WS_EX_APPWINDOW;
            _origVisible = true;
        }
        if (_origOwner != IntPtr.Zero && (!IsWindow(_origOwner) || PidOf(_origOwner) != Pid)) _origOwner = IntPtr.Zero;
        var r = _origRect;
        bool onScreen = r.Width > 0 && r.Height > 0 && MonitorFromRect(ref r, 0) != IntPtr.Zero;
        if (!onScreen || r.Width < 300 || r.Height < 300)
        {
            int sw = GetSystemMetrics(0), sh = GetSystemMetrics(1);
            int w = Math.Min(1000, Math.Max(400, sw - 100)), h = Math.Min(700, Math.Max(450, sh - 100));
            _origRect = RECT.FromXywh(Math.Max(0, (sw - w) / 2), Math.Max(0, (sh - h) / 2), w, h);
        }
    }

    private IntPtr SetLong(int idx, long v)
    {
        System.Runtime.InteropServices.Marshal.SetLastPInvokeError(0);
        var prev = SetWindowLongPtr(Hwnd, idx, (IntPtr)v);
        int err = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
        if (prev == IntPtr.Zero && err != 0) _log($"warn SetWindowLongPtr idx={idx} win32={err}");
        return prev;
    }

    /// <summary>Rect đích (tọa độ màn hình). Cố định → canh giữa theo kích thước gốc.</summary>
    public RECT TargetFor(RECT panelScreen)
    {
        if (IsFixed && _haveOrig)
        {
            int w = _origRect.Width, h = _origRect.Height;
            int x = panelScreen.Left + Math.Max(0, (panelScreen.Width - w) / 2);
            int y = panelScreen.Top + Math.Max(0, (panelScreen.Height - h) / 2);
            return RECT.FromXywh(x, y, w, h);
        }
        return panelScreen;
    }

    private void Place(RECT t, uint extra = 0) =>
        SetWindowPos(Hwnd, IntPtr.Zero, t.Left, t.Top, t.Width, t.Height, SyncFlags | extra);

    /// <summary>Dán vào host. False nếu đã gắn hoặc Guard từ chối.</summary>
    public bool Attach(IntPtr hostHwnd, RECT panelScreen, bool hidden, RECT? keepRect = null, bool? keepVisible = null)
    {
        lock (_lock)
        {
            if (IsAttached) return false;
            if (!GuardResponsive("Attach")) return false;
            var minRect = RestoreIfMinimized();
            if (minRect != null) keepRect ??= minRect;
            SaveOriginal(keepRect, keepVisible);
            if (hidden) Park();

            _appliedStyle = _origStyle & ~FrameBits;
            SetLong(GWL_STYLE, _appliedStyle);
            if (UseToolWindow) SetLong(GWL_EXSTYLE, (_origExStyle | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW);
            SetLong(GWLP_HWNDPARENT, hostHwnd.ToInt64());   // owner, KHÔNG phải SetParent
            IsAttached = true;
            UserHidden = hidden;

            if (IsWindowVisible(Hwnd)) ShowWindowAsync(Hwnd, SW_HIDE);
            var target = TargetFor(panelScreen);
            if (hidden) target = ParkTarget(target.Width, target.Height);
            Place(target, SWP_FRAMECHANGED);
            if (!hidden) { ShowWindowAsync(Hwnd, SW_SHOWNA); if (!IsFixed) PendingNudge = true; }
            return true;
        }
    }

    /// <summary>App tự đổi style (vd màn hình đăng nhập → màn hình chính cùng handle)?</summary>
    public bool StyleTampered()
    {
        if (!IsAttached || !IsWindow(Hwnd)) return false;
        return (Style(Hwnd) & FrameBits) != (_appliedStyle & FrameBits);
    }

    public void Sync(RECT panelScreen)
    {
        lock (_lock)
        {
            if (!IsAttached || !Guard("Sync")) return;
            Place(TargetFor(panelScreen));
        }
    }

    /// <summary>Kéo cửa sổ về vùng đích nếu lệch. Trả về true nếu vẫn còn lệch / bị throttle.</summary>
    public bool Enforce(RECT panelScreen, bool hostMinimized, bool force)
    {
        lock (_lock) return EnforceLocked(panelScreen, hostMinimized, force);
    }

    private bool EnforceLocked(RECT panelScreen, bool hostMinimized, bool force)
    {
        if (!IsAttached || UserHidden || hostMinimized) return false;
        if (!IsWindow(Hwnd) || PidOf(Hwnd) != Pid || IsIconic(Hwnd)) return false;   // Guard im lặng (gọi rất dày)
        var target = TargetFor(panelScreen);
        var r = Rect(Hwnd);
        var now = DateTime.Now;
        var d = GluePolicy.Decide(r, target, now, _lastCorrection, force);
        if (!d.Off) return false;
        if (!d.Correct) return true;
        _lastCorrection = now;
        Corrections++;
        if (GluePolicy.LogAllowed(now, _lastCorrectionLog))
        {
            _lastCorrectionLog = now;
            _log($"correct pos_off={d.PosOff.ToString().ToLowerInvariant()} size_off={d.SizeOff.ToString().ToLowerInvariant()} n={Corrections}");
        }
        Sync(panelScreen);
        if (d.SizeOff && !IsFixed) PendingNudge = true;
        return GluePolicy.IsOff(Rect(Hwnd), target);
    }

    /// <summary>Electron có thể không relayout khi SetWindowPos cùng kích thước: đặt w-1 rồi w.</summary>
    public bool PendingNudge { get; private set; }

    public bool Nudge(RECT panelScreen)
    {
        lock (_lock)
        {
            if (!PendingNudge) return false;
            if (!IsAttached || UserHidden || _hostHidden || !Guard("Nudge") || IsIconic(Hwnd) || !IsWindowVisible(Hwnd))
            { PendingNudge = false; return false; }
            var t = TargetFor(panelScreen);
            if (!GluePolicy.ShouldNudge(true, Rect(Hwnd), t)) return false;
            PendingNudge = false;
            SetWindowPos(Hwnd, IntPtr.Zero, t.Left, t.Top, t.Width - 1, t.Height, SyncFlags);
            SetWindowPos(Hwnd, IntPtr.Zero, t.Left, t.Top, t.Width, t.Height, SyncFlags);
            return true;
        }
    }

    /// <summary>App tự bắt đầu kéo/đổi kích thước cửa sổ của nó: hủy bằng WM_CANCELMODE (thông điệp chuẩn, không inject).</summary>
    public void CancelUserMove()
    {
        lock (_lock)
        {
            if (!IsAttached || UserHidden || !Guard("CancelUserMove")) return;
            PostMessage(Hwnd, WM_CANCELMODE, IntPtr.Zero, IntPtr.Zero);
        }
    }

    /// <summary>Ẩn/hiện theo việc TK có đang được chọn không.</summary>
    public void SetHidden(bool hidden)
    {
        lock (_lock)
        {
            if (!Guard("SetHidden")) return;
            UserHidden = hidden;
            ShowWindowAsync(Hwnd, hidden ? SW_HIDE : SW_SHOWNA);
            if (hidden && IsAttached) Park();
        }
    }

    private static RECT VirtualScreen() => RECT.FromXywh(GetSystemMetrics(76), GetSystemMetrics(77), GetSystemMetrics(78), GetSystemMetrics(79));

    private RECT ParkTarget(int w, int h)
    {
        if (!IsFixed) { int pw = GluePolicy.ParkWidthPx(ParkWidthDip, GetDpiForWindow(Hwnd)); if (GluePolicy.ShouldPark(false, w, pw)) w = pw; }
        return GluePolicy.OffscreenRect(VirtualScreen(), w, h);
    }

    private void Park()
    {
        var r = Rect(Hwnd);
        var t = ParkTarget(r.Width, r.Height);
        if (t.Left == r.Left && t.Top == r.Top && t.Width == r.Width) return;
        SetWindowPos(Hwnd, IntPtr.Zero, t.Left, t.Top, t.Width, t.Height, SyncFlags);
    }

    /// <summary>App (đang bị ta ẩn) tự đưa cửa sổ vào màn hình: đưa ra ngoài ngay.</summary>
    public void KeepParked()
    {
        lock (_lock)
        {
            if (!IsAttached || !UserHidden || !IsWindow(Hwnd) || IsIconic(Hwnd) || PidOf(Hwnd) != Pid) return;
            var r = Rect(Hwnd);
            if (MonitorFromRect(ref r, 0) == IntPtr.Zero) return;
            Park();
        }
    }

    /// <summary>TK đang chọn bị app minimize / ẩn xuống khay: hiện lại và canh lại.</summary>
    public bool EnsureShown(RECT panelScreen)
    {
        lock (_lock)
        {
            if (!IsAttached || UserHidden || _hostHidden || !Guard("EnsureShown")) return false;
            bool iconic = IsIconic(Hwnd), vis = IsWindowVisible(Hwnd);
            if (!iconic && vis) return false;
            if (iconic) ShowWindowAsync(Hwnd, SW_RESTORE);
            Place(TargetFor(panelScreen), SWP_FRAMECHANGED);
            ShowWindowAsync(Hwnd, SW_SHOWNA);
            return true;
        }
    }

    /// <summary>Host minimize/restore (không đổi UserHidden).</summary>
    public void HostMinimized(bool minimized)
    {
        lock (_lock)
        {
            if (!IsAttached || !Guard("HostMinimized")) return;
            _hostHidden = minimized;
            if (minimized) ShowWindowAsync(Hwnd, SW_HIDE);
            else if (!UserHidden) ShowWindowAsync(Hwnd, SW_SHOWNA);
        }
    }

    /// <summary>Khôi phục nguyên trạng. Idempotent.</summary>
    public void Restore(string reason)
    {
        lock (_lock)
        {
            if (!IsAttached || !_haveOrig) return;
            if (!Guard("Restore")) { IsAttached = false; return; }
            if (IsIconic(Hwnd)) { ShowWindowAsync(Hwnd, SW_RESTORE); Thread.Sleep(100); }
            bool curVisible = IsWindowVisible(Hwnd);
            bool hiddenByApp = !curVisible && !UserHidden && !_hostHidden;

            SetLong(GWLP_HWNDPARENT, _origOwner.ToInt64());
            long style = (_origStyle & ~WS_VISIBLE) | (Style(Hwnd) & WS_VISIBLE);
            SetLong(GWL_STYLE, style);
            SetLong(GWL_EXSTYLE, _origExStyle);
            SetWindowPos(Hwnd, IntPtr.Zero, _origRect.Left, _origRect.Top, _origRect.Width, _origRect.Height,
                SWP_NOZORDER | SWP_NOOWNERZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED | SWP_ASYNCWINDOWPOS);
            if (curVisible) ShowWindowAsync(Hwnd, SW_HIDE);
            if (!hiddenByApp) ShowWindowAsync(Hwnd, SW_SHOWNA);

            IsAttached = false;
            UserHidden = false;
            _hostHidden = false;
            _log($"restore reason={reason}");
        }
    }

    /// <summary>App tự đổi style: bỏ owner/exstyle của ta, không ghi lại style/rect cũ. Trả về rect/visible gốc.</summary>
    public (RECT rect, bool visible)? Forget(string reason)
    {
        lock (_lock)
        {
            if (!IsAttached || !_haveOrig) return null;
            var keep = (_origRect, _origVisible);
            if (Guard("Forget"))
            {
                SetLong(GWLP_HWNDPARENT, _origOwner.ToInt64());
                SetLong(GWL_EXSTYLE, _origExStyle);
            }
            IsAttached = false;
            _log($"forget reason={reason}");
            return keep;
        }
    }
}
