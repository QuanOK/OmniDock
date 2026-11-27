using System.IO;
using System.Text;

namespace WebSpike.Core;

/// <summary>
/// Tạo đường dẫn tải về an toàn trong downloads\&lt;acc&gt; theo S0-SPEC §5:
/// bỏ thư mục, chặn '..', chặn đường dẫn tuyệt đối/tên thiết bị Windows, tên trùng thêm ' (n)'.
/// </summary>
public static class DownloadPath
{
    private const int MaxStemLength = 80;
    private const int MaxExtLength = 16;

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    private static readonly HashSet<char> InvalidChars = new(
        Path.GetInvalidFileNameChars().Concat(new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|' }));

    /// <summary>
    /// Trả về đường dẫn đầy đủ nằm nghiêm ngặt dưới <paramref name="accountDownloadDir"/>.
    /// </summary>
    public static string BuildSafePath(
        string accountDownloadDir,
        string? suggestedNameOrPath,
        Func<string, bool>? fileExists = null)
    {
        if (string.IsNullOrWhiteSpace(accountDownloadDir))
            throw new ArgumentException("Thư mục tải về không được rỗng.", nameof(accountDownloadDir));

        var dirFull = Path.GetFullPath(accountDownloadDir);
        var exists = fileExists ?? File.Exists;

        var safeFileName = SanitizeFileName(suggestedNameOrPath);
        SplitName(safeFileName, out var stem, out var ext);

        var candidate = Path.GetFullPath(Path.Combine(dirFull, stem + ext));
        if (!SpikeRoot.IsUnder(candidate, dirFull))
        {
            stem = "download";
            ext = string.Empty;
            candidate = Path.GetFullPath(Path.Combine(dirFull, stem));
        }

        int n = 1;
        while (exists(candidate))
        {
            candidate = Path.GetFullPath(Path.Combine(dirFull, $"{stem} ({n}){ext}"));
            if (!SpikeRoot.IsUnder(candidate, dirFull))
                throw new InvalidOperationException("Đường dẫn tải về vượt ra ngoài thư mục tài khoản.");
            n++;
        }

        return candidate;
    }

    /// <summary>Làm sạch tên file: bỏ hoàn toàn phần thư mục, chặn '..', lọc ký tự cấm, chống tên rỗng/thiết bị.</summary>
    public static string SanitizeFileName(string? suggestedNameOrPath)
    {
        if (string.IsNullOrWhiteSpace(suggestedNameOrPath))
            return "download";

        // Tách theo cả '\' và '/' để chống đường dẫn Windows lẫn POSIX (ví dụ ..\..\x.exe hoặc C:\x).
        var parts = suggestedNameOrPath.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
        var leaf = parts.Length > 0 ? parts[^1] : string.Empty;

        // Lọc ký tự cấm và ký tự điều khiển.
        var sb = new StringBuilder(leaf.Length);
        foreach (var ch in leaf)
        {
            if (ch < 32 || InvalidChars.Contains(ch))
                sb.Append('_');
            else
                sb.Append(ch);
        }

        var cleaned = sb.ToString().Trim().TrimEnd('.');
        while (cleaned.Contains("..", StringComparison.Ordinal))
            cleaned = cleaned.Replace("..", "_", StringComparison.Ordinal);

        if (string.IsNullOrWhiteSpace(cleaned) || cleaned == "." || cleaned == "..")
            return "download";

        SplitName(cleaned, out var stem, out var ext);
        stem = stem.Trim().TrimEnd('.');
        if (string.IsNullOrWhiteSpace(stem) || ReservedNames.Contains(stem))
            stem = "download";
        if (stem.Length > MaxStemLength)
            stem = stem[..MaxStemLength].TrimEnd();

        if (ext.Length > MaxExtLength)
            ext = ext[..MaxExtLength];

        return stem + ext;
    }

    /// <summary>
    /// Lấy đuôi file an toàn để ghi log (KHÔNG ghi tên file). Trả về "none" nếu không có đuôi hợp lệ.
    /// </summary>
    public static string SafeExtension(string? fileNameOrPath)
    {
        if (string.IsNullOrWhiteSpace(fileNameOrPath)) return "none";
        var leaf = SanitizeFileName(fileNameOrPath);
        SplitName(leaf, out _, out var ext);
        if (string.IsNullOrEmpty(ext) || ext.Length <= 1) return "none";

        var sb = new StringBuilder(ext.Length);
        sb.Append('.');
        foreach (var ch in ext[1..].ToLowerInvariant())
        {
            if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9'))
                sb.Append(ch);
        }
        return sb.Length > 1 ? sb.ToString() : "none";
    }

    private static void SplitName(string fileName, out string stem, out string ext)
    {
        var dot = fileName.LastIndexOf('.');
        if (dot > 0 && dot < fileName.Length - 1)
        {
            stem = fileName[..dot];
            ext = fileName[dot..];
        }
        else
        {
            stem = fileName;
            ext = string.Empty;
        }
    }
}
