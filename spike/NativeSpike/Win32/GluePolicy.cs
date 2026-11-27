// Nguồn: MultiDepLao src/MultiDepLao.Win32/GluePolicy.cs (GPL-3.0) — chỉ phần kéo về vùng đích + đỗ ngoài màn hình.
using static NativeSpike.Win32.Native;

namespace NativeSpike.Win32;

/// <summary>Quyết định thuần (không P/Invoke) cho việc kéo cửa sổ dán về vùng đích.</summary>
public static class GluePolicy
{
    public const int Tolerance = 1;
    public const int ThrottleMs = 100;
    public const int LogIntervalMs = 1000;
    public const int TrailingMs = 150;
    public const int OffscreenGap = 100;

    public readonly record struct Decision(bool PosOff, bool SizeOff, bool Correct)
    {
        public bool Off => PosOff || SizeOff;
    }

    public static bool PosOff(RECT r, RECT t) => Math.Abs(r.Left - t.Left) > Tolerance || Math.Abs(r.Top - t.Top) > Tolerance;
    public static bool SizeOff(RECT r, RECT t) => Math.Abs(r.Width - t.Width) > Tolerance || Math.Abs(r.Height - t.Height) > Tolerance;
    public static bool IsOff(RECT r, RECT t) => PosOff(r, t) || SizeOff(r, t);

    public static Decision Decide(RECT cur, RECT target, DateTime now, DateTime lastCorrection, bool force)
    {
        bool p = PosOff(cur, target), s = SizeOff(cur, target);
        bool ok = (p || s) && (force || (now - lastCorrection).TotalMilliseconds > ThrottleMs);
        return new Decision(p, s, ok);
    }

    public static int ParkWidthPx(int parkWidthDip, uint dpi) => (int)Math.Round(parkWidthDip * (dpi == 0 ? 96 : dpi) / 96.0);
    public static bool ShouldPark(bool isFixed, int currentWidth, int parkWidthPx) => !isFixed && currentWidth > parkWidthPx;
    public static bool ShouldNudge(bool pending, RECT cur, RECT target) => pending && target.Width > 2 && !IsOff(cur, target);

    /// <summary>Rect đỗ cửa sổ đang ẩn: hoàn toàn bên TRÁI vùng ảo của mọi màn hình.</summary>
    public static RECT OffscreenRect(RECT virt, int w, int h) => RECT.FromXywh(virt.Left - w - OffscreenGap, virt.Top, w, h);

    public static bool LogAllowed(DateTime now, DateTime lastLog) => (now - lastLog).TotalMilliseconds >= LogIntervalMs;
}
