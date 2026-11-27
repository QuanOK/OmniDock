// Nguồn: MultiDepLao src/MultiDepLao.Win32/ZaloWindowFinder.cs (GPL-3.0) — FindZaloMain giữ nguyên logic; thêm Qt (Telegram) và app giả.
using static NativeSpike.Win32.Native;

namespace NativeSpike.Win32;

public enum WindowKind { Zalo, Qt, Dummy }

/// <summary>
/// Tìm cửa sổ chính bằng EnumWindows rồi lọc theo PID thuộc cây đã chốt. KHÔNG đọc tiêu đề.
/// </summary>
public static class WindowFinder
{
    public const string ChromeClass = "Chrome_WidgetWin_1";
    public const int ZaloMinW = 380, ZaloMinH = 450;
    public const int QtMinW = 300, QtMinH = 300;

    public static IntPtr Find(WindowKind kind, uint rootPid, IReadOnlySet<uint> tree) => kind switch
    {
        WindowKind.Zalo => FindZaloMain(rootPid, ZaloMinW, ZaloMinH),
        WindowKind.Qt => FindLargest(tree, c => c.StartsWith("Qt", StringComparison.Ordinal) && c.Contains("QWindow", StringComparison.Ordinal), QtMinW, QtMinH, requireFrame: false),
        _ => FindLargest(new HashSet<uint> { rootPid }, c => c.StartsWith("HwndWrapper[", StringComparison.Ordinal), 200, 150, requireFrame: true),
    };

    /// <summary>
    /// Cửa sổ chính Zalo: top-level, class Chrome_WidgetWin_1, đúng pid, có WS_CAPTION (hoặc đã bị ta gỡ khung / Zalo tự
    /// bỏ caption giữ THICKFRAME); visible hoặc (dự phòng) đang ẩn ở khay; diện tích lớn nhất.
    /// </summary>
    public static IntPtr FindZaloMain(uint mainPid, int minW = 0, int minH = 0)
    {
        IntPtr best = IntPtr.Zero, bestTray = IntPtr.Zero; long bestArea = -1, bestTrayArea = -1;
        EnumWindows((h, _) =>
        {
            if (PidOf(h) != mainPid || ClassOf(h) != ChromeClass) return true;
            long st = Style(h);
            bool framed = (st & WS_CAPTION) == WS_CAPTION;
            // Đã bị ta gỡ khung: không caption + (tool window hoặc có owner). Không bắt buộc tool window (chế độ --no-toolwindow).
            bool hasOwner = GetWindow(h, GW_OWNER) != IntPtr.Zero;
            bool strippedByUs = !framed && (ExStyle(h) & WS_EX_TOPMOST) == 0
                                && (hasOwner || ((ExStyle(h) & WS_EX_TOOLWINDOW) != 0 && minW > 0 && minH > 0));
            bool zaloFrameless = !framed && (st & WS_THICKFRAME) != 0
                                 && (ExStyle(h) & (WS_EX_TOOLWINDOW | WS_EX_TOPMOST)) == 0 && minW > 0 && minH > 0;
            if (!framed && !strippedByUs && !zaloFrameless) return true;
            var r = NormalRect(h);
            if (r.Width < minW || r.Height < minH) return true;
            long area = (long)r.Width * r.Height;
            if (IsWindowVisible(h)) { if (area > bestArea) { bestArea = area; best = h; } }
            else if (area > bestTrayArea) { bestTrayArea = area; bestTray = h; }
            return true;
        }, IntPtr.Zero);
        return best != IntPtr.Zero ? best : bestTray;
    }

    /// <summary>Cửa sổ top-level HIỂN THỊ lớn nhất của các pid cho trước, class thỏa điều kiện, không topmost/tool (trừ khi ta đã gỡ khung).</summary>
    public static IntPtr FindLargest(IReadOnlySet<uint> pids, Func<string, bool> classOk, int minW, int minH, bool requireFrame)
    {
        IntPtr best = IntPtr.Zero; long bestArea = -1;
        EnumWindows((h, _) =>
        {
            if (!pids.Contains(PidOf(h)) || !IsWindowVisible(h) || !classOk(ClassOf(h))) return true;
            long st = Style(h), ex = ExStyle(h);
            bool owned = GetWindow(h, GW_OWNER) != IntPtr.Zero;
            bool strippedByUs = owned && (st & WS_CAPTION) != WS_CAPTION;   // không bắt buộc tool window (--no-toolwindow)
            if ((ex & WS_EX_TOPMOST) != 0) return true;
            if ((ex & WS_EX_TOOLWINDOW) != 0 && !strippedByUs) return true;
            if (requireFrame && (st & WS_CAPTION) != WS_CAPTION && !strippedByUs) return true;
            var r = NormalRect(h);
            if (r.Width < minW || r.Height < minH) return true;
            long area = (long)r.Width * r.Height;
            if (area > bestArea) { bestArea = area; best = h; }
            return true;
        }, IntPtr.Zero);
        return best;
    }

    /// <summary>Mọi cửa sổ top-level (kể cả ẩn) của một pid.</summary>
    public static List<IntPtr> TopLevelOf(uint pid)
    {
        var list = new List<IntPtr>();
        EnumWindows((h, _) => { if (PidOf(h) == pid) list.Add(h); return true; }, IntPtr.Zero);
        return list;
    }
}
