using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace WebSpike.Core;

public sealed record TitleBadgeResult(int? Count, string Shape, string? Brand)
{
    /// <summary>Theo S0-SPEC §3: chỉ ghi TITLE khi count hoặc shape đổi so với lần trước của TK đó.</summary>
    public bool DiffersFrom(TitleBadgeResult? previous) =>
        previous is null || Count != previous.Count || !string.Equals(Shape, previous.Shape, StringComparison.Ordinal);
}

/// <summary>
/// Phân tích và làm sạch tiêu đề trang web theo S0-SPEC §3 và §4.
/// Không bao giờ trả lại chữ cái thô từ tiêu đề người dùng.
/// </summary>
public static class TitleBadge
{
    public const int MaxShapeLength = 40;

    private static readonly Regex LeadingCountRegex = new(
        @"^\s*[\(\[]\s*(\d+)\s*\+?\s*[\)\]]",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex TrailingCountRegex = new(
        @"[\(\[]\s*(\d+)\s*\+?\s*[\)\]]\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    // Nhãn hiệu cố định theo §3 (Messenger trước Facebook để ưu tiên nhãn chính xác hơn nếu xuất hiện cùng lúc).
    private static readonly string[] Brands =
    {
        "Messenger",
        "Facebook",
        "Teams",
        "Telegram",
        "WhatsApp",
        "Zalo",
    };

    public static TitleBadgeResult Analyze(string? rawTitle)
    {
        var count = ExtractCount(rawTitle);
        var shape = BuildShape(rawTitle);
        var brand = DetectBrand(rawTitle);
        return new TitleBadgeResult(count, shape, brand);
    }

    public static int? ExtractCount(string? rawTitle)
    {
        if (string.IsNullOrWhiteSpace(rawTitle)) return null;

        var m = LeadingCountRegex.Match(rawTitle);
        if (!m.Success)
            m = TrailingCountRegex.Match(rawTitle);

        if (m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
            return n;

        return null;
    }

    public static string? DetectBrand(string? rawTitle)
    {
        if (string.IsNullOrWhiteSpace(rawTitle)) return null;
        foreach (var b in Brands)
        {
            if (rawTitle.Contains(b, StringComparison.OrdinalIgnoreCase))
                return b;
        }
        return null;
    }

    /// <summary>
    /// Hình dạng tiêu đề theo S0-SPEC §3:
    /// mỗi dãy liên tiếp gồm chữ cái (mọi ngôn ngữ, kể cả dấu tiếng Việt) và khoảng trắng nằm giữa chữ → 'a';
    /// mỗi dãy chữ số → '9'; ký tự khác giữ nguyên; cắt 40 ký tự.
    /// Đảm bảo kết quả KHÔNG chứa chữ cái nào ngoài 'a'.
    /// </summary>
    public static string BuildShape(string? rawTitle)
    {
        if (string.IsNullOrEmpty(rawTitle)) return string.Empty;

        var runes = rawTitle.EnumerateRunes().ToArray();
        var sb = new StringBuilder(Math.Min(runes.Length, MaxShapeLength));
        int i = 0;

        while (i < runes.Length && sb.Length < MaxShapeLength)
        {
            var r = runes[i];

            if (IsLetterLike(r))
            {
                // Tiêu thụ dãy chữ cái và khoảng trắng nằm giữa chữ.
                i++;
                while (i < runes.Length)
                {
                    if (IsLetterLike(runes[i]))
                    {
                        i++;
                        continue;
                    }
                    if (Rune.IsWhiteSpace(runes[i]))
                    {
                        int ws = i;
                        while (ws < runes.Length && Rune.IsWhiteSpace(runes[ws])) ws++;
                        if (ws < runes.Length && IsLetterLike(runes[ws]))
                        {
                            i = ws + 1;
                            continue;
                        }
                    }
                    break;
                }
                sb.Append('a');
                continue;
            }

            if (Rune.IsDigit(r))
            {
                while (i < runes.Length && Rune.IsDigit(runes[i])) i++;
                sb.Append('9');
                continue;
            }

            // Ký tự khác giữ nguyên, làm sạch ký tự điều khiển / ngoặc kép để an toàn 1 dòng log.
            if (r.Value < 32 || r.Value == 127)
                sb.Append(' ');
            else if (r.Value == '"')
                sb.Append('\'');
            else
                sb.Append(r.ToString());
            i++;
        }

        var result = sb.ToString();
        return result.Length > MaxShapeLength ? result[..MaxShapeLength] : result;
    }

    private static bool IsLetterLike(Rune r)
    {
        if (Rune.IsLetter(r)) return true;
        var cat = Rune.GetUnicodeCategory(r);
        return cat is UnicodeCategory.NonSpacingMark
            or UnicodeCategory.SpacingCombiningMark
            or UnicodeCategory.EnclosingMark;
    }
}
