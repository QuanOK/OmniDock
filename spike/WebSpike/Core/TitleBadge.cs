using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace WebSpike.Core;

/// <summary>
/// Kết quả phân tích tiêu đề đã làm sạch; chỉ tạo được từ <see cref="TitleBadge.Analyze"/>
/// để ngăn mã ngoài tạo tùy ý chuỗi Shape/Brand không qua bộ làm sạch.
/// </summary>
public sealed class TitleBadgeResult
{
    internal TitleBadgeResult(int? count, string shape, string? brand)
    {
        Count = count;
        Shape = shape;
        Brand = brand;
    }

    public int? Count { get; }
    public string Shape { get; }
    public string? Brand { get; }

    /// <summary>Theo S0-SPEC §3: chỉ ghi TITLE khi count hoặc shape đổi so với lần trước của TK đó.</summary>
    public bool DiffersFrom(TitleBadgeResult? previous) =>
        previous is null || Count != previous.Count || !string.Equals(Shape, previous.Shape, StringComparison.Ordinal);
}

/// <summary>
/// Phân tích và làm sạch tiêu đề trang web theo S0-SPEC §3 và §4.
/// Shape chỉ bao gồm 'a', '9' và ký tự ASCII in được không phải chữ/số (không chứa ngoặc kép, không rò emoji/RLO/chữ cái).
/// </summary>
public static class TitleBadge
{
    public const int MaxShapeLength = 40;

    // Theo S0-SPEC §4: số trong ngoặc ở đầu (N) hoặc [N] (không nhận ngoặc lệch (3] / [3)), hoặc ở cuối (N); N+ -> N.
    private static readonly Regex LeadingCountRegex = new(
        @"^\s*(?:\(\s*(\d+)\s*\+?\s*\)|\[\s*(\d+)\s*\+?\s*\])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex TrailingCountRegex = new(
        @"\(\s*(\d+)\s*\+?\s*\)\s*$",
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
        string? digits = null;
        if (m.Success)
        {
            digits = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
        }
        else
        {
            m = TrailingCountRegex.Match(rawTitle);
            if (m.Success)
                digits = m.Groups[1].Value;
        }

        if (!string.IsNullOrEmpty(digits)
            && int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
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
    /// - Mỗi dãy chữ cái (mọi ngôn ngữ, kể cả tổ hợp dấu tiếng Việt NFD) và khoảng trắng nằm giữa chữ -> 'a';
    /// - Mỗi dãy số (Nd/Nl/No như 0-9, ², ①, Ⅻ) -> '9';
    /// - Bỏ ký tự định dạng/điều khiển (Cf như RLO U+202E, ZWJ; C0/C1); chuẩn hóa Zl/Zp (U+2028/U+2029/U+0085) về ' ';
    /// - Ký tự ASCII không phải chữ/số giữ nguyên ('"' -> '\''); dấu gạch/nháy Unicode -> '-'/'\''; ký tự phi-ASCII khác (emoji...) -> '*';
    /// - Cắt tối đa 40 rune (không bao giờ cắt đôi cặp surrogate).
    /// </summary>
    public static string BuildShape(string? rawTitle)
    {
        if (string.IsNullOrEmpty(rawTitle)) return string.Empty;

        var runes = rawTitle.EnumerateRunes().ToArray();
        var sb = new StringBuilder(Math.Min(runes.Length, MaxShapeLength));
        int emittedRunes = 0;
        int i = 0;

        while (i < runes.Length && emittedRunes < MaxShapeLength)
        {
            var r = runes[i];

            if (Rune.IsLetter(r))
            {
                // Tiêu thụ dãy chữ cái (kèm dấu tổ hợp Mn/Mc/Me) và khoảng trắng nằm giữa chữ.
                i++;
                while (i < runes.Length)
                {
                    if (IsLetterOrCombiningMark(runes[i]))
                    {
                        i++;
                        continue;
                    }
                    if (IsSpaceOrLineSep(runes[i]))
                    {
                        int ws = i;
                        while (ws < runes.Length && IsSpaceOrLineSep(runes[ws])) ws++;
                        if (ws < runes.Length && Rune.IsLetter(runes[ws]))
                        {
                            i = ws + 1;
                            continue;
                        }
                    }
                    break;
                }
                sb.Append('a');
                emittedRunes++;
                continue;
            }

            if (Rune.IsNumber(r))
            {
                while (i < runes.Length && Rune.IsNumber(runes[i])) i++;
                sb.Append('9');
                emittedRunes++;
                continue;
            }

            var cat = Rune.GetUnicodeCategory(r);

            // Bỏ ký tự định dạng (Cf: RLO U+202E, ZWJ U+200D...), dấu tổ hợp lẻ (ví dụ U+FE0F của emoji).
            if (cat is UnicodeCategory.Format
                or UnicodeCategory.NonSpacingMark
                or UnicodeCategory.SpacingCombiningMark
                or UnicodeCategory.EnclosingMark)
            {
                i++;
                continue;
            }

            // Khoảng trắng và dấu tách dòng/đoạn (Zl U+2028, Zp U+2029, C1 U+0085, \r, \n, \t, Zs) -> dấu cách ASCII.
            if (IsSpaceOrLineSep(r))
            {
                sb.Append(' ');
                emittedRunes++;
                i++;
                continue;
            }

            // Bỏ ký tự điều khiển C0/C1 còn lại.
            if (cat == UnicodeCategory.Control || r.Value < 32 || r.Value == 127 || (r.Value >= 0x80 && r.Value <= 0x9F))
            {
                i++;
                continue;
            }

            // Ký tự ASCII in được không phải chữ/số.
            if (r.Value >= 0x20 && r.Value <= 0x7E)
            {
                sb.Append(r.Value == '"' ? '\'' : (char)r.Value);
                emittedRunes++;
                i++;
                continue;
            }

            // Chuẩn hóa ký tự phi-ASCII (dấu gạch, dấu nháy, emoji/biểu tượng) về ASCII an toàn.
            if (cat == UnicodeCategory.DashPunctuation || r.Value == 0x2212)
                sb.Append('-');
            else if (r.Value is 0x2018 or 0x2019 or 0x201C or 0x201D)
                sb.Append('\'');
            else
                sb.Append('*');

            emittedRunes++;
            i++;
        }

        return sb.ToString();
    }

    /// <summary>Kiểm định bất biến: shape chỉ gồm 'a', '9' và ký tự ASCII in được không phải chữ/số (khác '"'), tối đa 40 ký tự.</summary>
    public static bool IsSafeShape(string? shape)
    {
        if (shape is null || shape.Length > MaxShapeLength) return false;
        foreach (var ch in shape)
        {
            if (ch == 'a' || ch == '9') continue;
            if (ch < 0x20 || ch > 0x7E) return false;
            if (ch == '"') return false;
            if ((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9'))
                return false;
        }
        return true;
    }

    private static bool IsLetterOrCombiningMark(Rune r)
    {
        if (Rune.IsLetter(r)) return true;
        var cat = Rune.GetUnicodeCategory(r);
        return cat is UnicodeCategory.NonSpacingMark
            or UnicodeCategory.SpacingCombiningMark
            or UnicodeCategory.EnclosingMark;
    }

    private static bool IsSpaceOrLineSep(Rune r)
    {
        if (r.Value is ' ' or '\t' or '\r' or '\n' or 0x0085 or 0x2028 or 0x2029) return true;
        var cat = Rune.GetUnicodeCategory(r);
        return cat is UnicodeCategory.SpaceSeparator
            or UnicodeCategory.LineSeparator
            or UnicodeCategory.ParagraphSeparator;
    }
}
