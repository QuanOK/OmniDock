using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace WebSpike.Core;

/// <summary>
/// Tạo đường dẫn tải về an toàn trong downloads\&lt;acc&gt; theo S0-SPEC §5:
/// bỏ thư mục, chặn '..', chặn đường dẫn tuyệt đối/ADS/tên thiết bị Windows (kể cả nhiều chấm),
/// bỏ ký tự điều khiển/định hướng (U+202E...), giới hạn 120 ký tự giữ đuôi, tên trùng thêm ' (n)'.
/// </summary>
public static class DownloadPath
{
    public const int MaxFileNameLength = 120;
    private const int MaxPreservedExtLength = 16;

    private static readonly Regex ValidExtSyntaxRegex = new(
        "^[A-Za-z0-9]{1,8}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    // Danh sách trắng đuôi file phổ biến để ghi log (ngoài danh sách -> "other", không có -> "none").
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "pdf", "doc", "docx", "xls", "xlsx", "ppt", "pptx", "txt", "csv", "rtf", "odt", "ods", "odp", "md", "log",
        "zip", "rar", "7z", "tar", "gz", "tgz", "bz2", "xz",
        "jpg", "jpeg", "png", "gif", "webp", "heic", "heif", "bmp", "svg", "ico", "tif", "tiff", "avif",
        "mp3", "m4a", "ogg", "wav", "flac", "aac", "opus", "wma",
        "mp4", "mov", "webm", "mkv", "avi", "wmv", "m4v", "3gp",
        "apk", "exe", "msi", "dmg", "deb", "rpm",
        "json", "xml", "html", "htm", "yaml", "yml", "ini", "cfg",
        "vcf", "ics", "eml", "msg", "epub", "psd", "ai", "fig", "sketch", "dwg", "dxf",
    };

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
        "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "COM\u00B9", "COM\u00B2", "COM\u00B3", // COM¹, COM², COM³
        "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        "LPT\u00B9", "LPT\u00B2", "LPT\u00B3", // LPT¹, LPT², LPT³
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

    /// <summary>
    /// Làm sạch tên file: bỏ hoàn toàn phần thư mục, chặn '..', chặn ADS (':'), lọc ký tự cấm và ký tự định hướng (Cf/C0/C1),
    /// chặn tên thiết bị Windows (so phần trước dấu chấm ĐẦU TIÊN -> thêm tiền tố '_'), cắt tối đa 120 ký tự giữ đuôi.
    /// </summary>
    public static string SanitizeFileName(string? suggestedNameOrPath)
    {
        if (string.IsNullOrWhiteSpace(suggestedNameOrPath))
            return "download";

        // Tách theo cả '\' và '/' để chống đường dẫn Windows lẫn POSIX (ví dụ ..\..\x.exe hoặc C:\x).
        var parts = suggestedNameOrPath.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
        var leaf = parts.Length > 0 ? parts[^1] : string.Empty;

        // Lọc ký tự cấm (kể cả ':' chặn ADS), bỏ ký tự điều khiển C0/C1 và ký tự định dạng/định hướng (U+202E RLO...).
        var sb = new StringBuilder(leaf.Length);
        foreach (var rune in leaf.EnumerateRunes())
        {
            var cat = Rune.GetUnicodeCategory(rune);
            if (cat == UnicodeCategory.Format)
                continue;
            if (rune.Value < 32 || rune.Value == 127 || (rune.Value >= 0x80 && rune.Value <= 0x9F))
                continue;
            if (rune.IsBmp && InvalidChars.Contains((char)rune.Value))
                sb.Append('_');
            else
                sb.Append(rune.ToString());
        }

        var cleaned = sb.ToString().Trim().TrimEnd('.');
        while (cleaned.Contains("..", StringComparison.Ordinal))
            cleaned = cleaned.Replace("..", "_", StringComparison.Ordinal);
        cleaned = cleaned.Trim().TrimEnd('.');

        if (string.IsNullOrWhiteSpace(cleaned) || cleaned == "." || cleaned == "..")
            return "download";

        // Chặn tên thiết bị Windows: so phần trước dấu chấm ĐẦU TIÊN (đã bỏ dấu cách/chấm cuối) -> thêm tiền tố '_'.
        var firstDot = cleaned.IndexOf('.');
        var head = (firstDot >= 0 ? cleaned[..firstDot] : cleaned).Trim().TrimEnd('.');
        if (string.IsNullOrWhiteSpace(head))
            cleaned = "download" + cleaned;
        else if (ReservedNames.Contains(head))
            cleaned = "_" + cleaned;

        // Cắt tên dài quá 120 ký tự, giữ nguyên phần đuôi hợp lệ (≤ 16 ký tự, không khoảng trắng).
        if (cleaned.Length > MaxFileNameLength)
        {
            SplitName(cleaned, out var stem, out var ext);
            if (ext.Length <= 1 || ext.Length > MaxPreservedExtLength || ext.Any(char.IsWhiteSpace))
            {
                stem = cleaned;
                ext = string.Empty;
            }

            int maxStemChars = Math.Max(1, MaxFileNameLength - ext.Length);
            stem = TruncateUtf16Safe(stem, maxStemChars).TrimEnd(' ', '.');
            if (string.IsNullOrWhiteSpace(stem))
                stem = "download";

            cleaned = stem + ext;
        }

        return cleaned;
    }

    /// <summary>
    /// Lấy đuôi file an toàn để ghi log (KHÔNG bao giờ lộ tên file):
    /// chỉ hợp lệ khi phần sau dấu chấm cuối khớp ^[A-Za-z0-9]{1,8}$ VÀ thuộc danh sách trắng -> ".&lt;ext&gt;";
    /// có đuôi nhưng ngoài danh sách trắng -> "other"; không có đuôi -> "none".
    /// </summary>
    public static string SafeExtension(string? fileNameOrPath)
    {
        if (string.IsNullOrWhiteSpace(fileNameOrPath)) return "none";

        var parts = fileNameOrPath.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
        var leaf = parts.Length > 0 ? parts[^1].Trim().TrimEnd('.') : string.Empty;
        if (string.IsNullOrEmpty(leaf)) return "none";

        var dot = leaf.LastIndexOf('.');
        if (dot <= 0 || dot >= leaf.Length - 1) return "none";

        var rawExt = leaf[(dot + 1)..];
        if (string.IsNullOrWhiteSpace(rawExt)) return "none";

        if (ValidExtSyntaxRegex.IsMatch(rawExt))
        {
            var lower = rawExt.ToLowerInvariant();
            return AllowedExtensions.Contains(lower) ? "." + lower : "other";
        }

        // Chuỗi sau dấu chấm có khoảng trắng (ví dụ "Bien ban hop Mr. Nguyen Van A") không phải đuôi file.
        if (rawExt.Any(char.IsWhiteSpace))
            return "none";

        // Có phần sau dấu chấm nhưng quá 8 ký tự hoặc chứa ký tự khác (ví dụ "scan.SECRET7f3a") -> "other".
        return "other";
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

    private static string TruncateUtf16Safe(string value, int maxChars)
    {
        if (value.Length <= maxChars) return value;
        var sb = new StringBuilder(maxChars);
        foreach (var rune in value.EnumerateRunes())
        {
            if (sb.Length + rune.Utf16SequenceLength > maxChars) break;
            sb.Append(rune.ToString());
        }
        return sb.ToString();
    }
}

/// <summary>
/// Giữ chỗ đường dẫn đang tải dở theo từng tài khoản trong bộ nhớ (kết hợp File.Exists)
/// để 2 lượt tải trùng tên chạy đồng thời không bao giờ ghi đè nhau.
/// </summary>
public sealed class DownloadPathTracker
{
    private readonly object _lock = new();
    private readonly Dictionary<string, HashSet<string>> _inFlight = new(StringComparer.OrdinalIgnoreCase);

    public string ReservePath(
        string accountId,
        string accountDownloadDir,
        string? suggestedNameOrPath,
        Func<string, bool>? fileExists = null)
    {
        var validId = AccountId.RequireValid(accountId);
        var exists = fileExists ?? File.Exists;

        lock (_lock)
        {
            if (!_inFlight.TryGetValue(validId, out var active))
            {
                active = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                _inFlight[validId] = active;
            }

            var path = DownloadPath.BuildSafePath(
                accountDownloadDir,
                suggestedNameOrPath,
                p => exists(p) || active.Contains(p));
            active.Add(path);
            return path;
        }
    }

    public void Release(string accountId, string reservedPath)
    {
        if (string.IsNullOrEmpty(accountId) || string.IsNullOrEmpty(reservedPath)) return;
        lock (_lock)
        {
            if (_inFlight.TryGetValue(accountId, out var active))
            {
                active.Remove(reservedPath);
                if (active.Count == 0)
                    _inFlight.Remove(accountId);
            }
        }
    }

    public void ReleaseAll(string accountId)
    {
        if (string.IsNullOrEmpty(accountId)) return;
        lock (_lock)
        {
            _inFlight.Remove(accountId);
        }
    }
}
