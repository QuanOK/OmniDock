using System.Text;
using NativeSpike.Core;

namespace NativeSpike.Win32;

/// <summary>
/// Nơi DUY NHẤT đọc tiêu đề cửa sổ. Tiêu đề thô không rời hàm này: trả về ngay kết quả của TitleSanitizer.
/// Người gọi phải đảm bảo hwnd thuộc cây tiến trình của TK đã chốt.
/// </summary>
public static class TitleProbe
{
    public static TitleInfo? Read(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !Native.IsWindow(hwnd)) return null;
        var sb = new StringBuilder(512);
        Native.GetWindowTextW(hwnd, sb, sb.Capacity);
        var info = TitleSanitizer.Sanitize(sb.ToString());
        sb.Clear();
        return info;
    }
}
