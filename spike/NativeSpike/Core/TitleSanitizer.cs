using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace NativeSpike.Core;

/// <summary>Kết quả làm sạch tiêu đề: chỉ những gì được phép ghi log (S0-SPEC §3).</summary>
public sealed record TitleInfo(int? Count, string Shape, string? Brand)
{
    /// <summary><c>count=3 shape="(9) a | a" brand=Teams</c></summary>
    public string ToLogFields() =>
        $"count={(Count?.ToString(CultureInfo.InvariantCulture) ?? "null")} shape=\"{Escape(Shape)}\" brand={Brand ?? "null"}";

    private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
}

/// <summary>
/// Bộ làm sạch tiêu đề cửa sổ (S0-SPEC §3–4). Tiêu đề thô CHỈ đi vào đây; ra ngoài chỉ có count/shape/brand.
/// </summary>
public static class TitleSanitizer
{
    public const int MaxShape = 40;
    public static readonly string[] Brands = { "Zalo", "Messenger", "Facebook", "Teams", "Telegram", "WhatsApp" };

    private static readonly Regex StartCount = new(@"^\s*(?:\(([0-9]{1,6})\+?\)|\[([0-9]{1,6})\+?\])", RegexOptions.CultureInvariant);
    private static readonly Regex EndCount = new(@"\(([0-9]{1,6})\+?\)\s*$", RegexOptions.CultureInvariant);
    private static readonly Regex[] BrandRx = Brands
        .Select(b => new Regex(@"(?<![\p{L}\p{N}])" + Regex.Escape(b) + @"(?![\p{L}\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
        .ToArray();

    public static TitleInfo Sanitize(string? title)
    {
        title ??= "";
        return new TitleInfo(Count(title), Shape(title), Brand(title));
    }

    /// <summary>Số chưa đọc: <c>(N)</c> hoặc <c>[N]</c> ở đầu, hoặc <c>(N)</c> ở cuối; <c>N+</c> → N. Không có → null.</summary>
    public static int? Count(string title)
    {
        var m = StartCount.Match(title);
        if (m.Success) return int.Parse(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value, CultureInfo.InvariantCulture);
        m = EndCount.Match(title);
        if (m.Success) return int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        return null;
    }

    public static string? Brand(string title)
    {
        for (int i = 0; i < Brands.Length; i++) if (BrandRx[i].IsMatch(title)) return Brands[i];
        return null;
    }

    private static bool IsLetterish(string s, int i)
    {
        if (char.IsLetter(s, i)) return true;
        var cat = CharUnicodeInfo.GetUnicodeCategory(s, i);
        return cat is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark;
    }

    private static int Len(string s, int i) => char.IsSurrogatePair(s, i) ? 2 : 1;

    /// <summary>
    /// Mỗi dãy chữ cái (mọi ngôn ngữ, kể cả dấu) cùng khoảng trắng NẰM GIỮA chữ → <c>a</c>; mỗi dãy chữ số → <c>9</c>;
    /// ký tự điều khiển → <c>?</c>; ký tự khác giữ nguyên; cắt 40 ký tự (không cắt đôi cặp surrogate).
    /// </summary>
    public static string Shape(string title)
    {
        var sb = new StringBuilder();
        int n = title.Length, i = 0;
        while (i < n && sb.Length < MaxShape)
        {
            char c = title[i];
            if (IsLetterish(title, i))
            {
                int j = i;
                while (j < n)
                {
                    if (IsLetterish(title, j)) { j += Len(title, j); continue; }
                    if (char.IsWhiteSpace(title[j]))
                    {
                        int k = j;
                        while (k < n && char.IsWhiteSpace(title[k])) k++;
                        if (k < n && IsLetterish(title, k)) { j = k; continue; }
                    }
                    break;
                }
                sb.Append('a');
                i = j;
            }
            else if (char.IsDigit(title, i))
            {
                while (i < n && char.IsDigit(title, i)) i += Len(title, i);   // gồm chữ số ngoài BMP (cặp surrogate)
                sb.Append('9');
            }
            else if (char.IsControl(c)) { sb.Append('?'); i++; }
            else
            {
                int len = Len(title, i);
                if (sb.Length + len > MaxShape) break;
                sb.Append(title, i, len);
                i += len;
            }
        }
        return sb.ToString();
    }
}

/// <summary>Chỉ báo "đổi" khi count hoặc shape khác lần trước của cùng TK (S0-SPEC §3).</summary>
public sealed class TitleTracker
{
    private readonly Dictionary<string, TitleInfo> _last = new(StringComparer.Ordinal);

    public bool Update(string acc, TitleInfo info)
    {
        lock (_last)
        {
            if (_last.TryGetValue(acc, out var prev) && prev.Count == info.Count && prev.Shape == info.Shape) return false;
            _last[acc] = info;
            return true;
        }
    }

    public TitleInfo? Last(string acc) { lock (_last) return _last.TryGetValue(acc, out var t) ? t : null; }

    public void Reset(string acc) { lock (_last) _last.Remove(acc); }
}
