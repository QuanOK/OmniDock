// Nguồn: MultiDepLao src/MultiDepLao.Win32/WinEventWatcher.cs (GPL-3.0) — rút gọn: vị trí / move-size / show / destroy của cửa sổ đích.
using static NativeSpike.Win32.Native;

namespace NativeSpike.Win32;

/// <summary>
/// SetWinEventHook WINEVENT_OUTOFCONTEXT (không inject). PHẢI tạo và Dispose trên UI thread (có message loop).
/// Không đọc tiêu đề cửa sổ.
/// </summary>
public sealed class WinEventWatcher : IDisposable
{
    private readonly Action<string> _log;
    private readonly WinEventDelegate _cb;   // giữ tham chiếu, tránh GC
    private readonly List<IntPtr> _hooks = new();

    public IntPtr Target { get; set; }

    public event Action? TargetLocationChanged;
    public event Action? TargetMoveSizeStart;
    public event Action? TargetMoveSizeEnd;
    public event Action? TargetShown;
    public event Action? TargetDestroyed;

    public WinEventWatcher(uint pid, IntPtr target, Action<string> log)
    {
        Target = target; _log = log;
        _cb = Callback;
        _hooks.Add(SetWinEventHook(EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE, IntPtr.Zero, _cb, pid, 0, WINEVENT_OUTOFCONTEXT));
        _hooks.Add(SetWinEventHook(EVENT_SYSTEM_MOVESIZESTART, EVENT_SYSTEM_MOVESIZEEND, IntPtr.Zero, _cb, pid, 0, WINEVENT_OUTOFCONTEXT));
        _hooks.Add(SetWinEventHook(EVENT_OBJECT_DESTROY, EVENT_OBJECT_SHOW, IntPtr.Zero, _cb, pid, 0, WINEVENT_OUTOFCONTEXT));
        _log($"watch hooks={string.Join(",", _hooks.Select(h => h == IntPtr.Zero ? "FAIL" : "ok"))}");
    }

    private void Callback(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        try
        {
            if (hwnd == IntPtr.Zero || hwnd != Target || idObject != OBJID_WINDOW || idChild != 0) return;
            switch (ev)
            {
                case EVENT_OBJECT_LOCATIONCHANGE: TargetLocationChanged?.Invoke(); break;
                case EVENT_SYSTEM_MOVESIZESTART: TargetMoveSizeStart?.Invoke(); break;
                case EVENT_SYSTEM_MOVESIZEEND: TargetMoveSizeEnd?.Invoke(); break;
                case EVENT_OBJECT_SHOW: TargetShown?.Invoke(); break;
                case EVENT_OBJECT_DESTROY: TargetDestroyed?.Invoke(); break;
            }
        }
        catch (Exception ex) { _log($"watch error={ex.GetType().Name}"); }
    }

    public void Dispose()
    {
        foreach (var h in _hooks) if (h != IntPtr.Zero) UnhookWinEvent(h);
        _hooks.Clear();
    }
}

/// <summary>Theo dõi cửa sổ foreground toàn hệ thống (EVENT_SYSTEM_FOREGROUND, out-of-context) cho log FOCUS.</summary>
public sealed class ForegroundWatcher : IDisposable
{
    private readonly WinEventDelegate _cb;
    private IntPtr _hook;
    public event Action<IntPtr>? Changed;

    public ForegroundWatcher()
    {
        _cb = (_, ev, hwnd, idObj, idChild, _, _) =>
        {
            if (ev == EVENT_SYSTEM_FOREGROUND && hwnd != IntPtr.Zero) { try { Changed?.Invoke(hwnd); } catch { } }
        };
        _hook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _cb, 0, 0, WINEVENT_OUTOFCONTEXT);
    }

    public bool Ok => _hook != IntPtr.Zero;

    public void Dispose()
    {
        if (_hook != IntPtr.Zero) UnhookWinEvent(_hook);
        _hook = IntPtr.Zero;
    }
}
