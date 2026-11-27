// Nguồn: MultiDepLao src/MultiDepLao.Core/FaviconUnreadDetector.cs (GPL-3.0)
namespace WebSpike.Core;

/// <summary>
/// Nhận biết "có tin chưa đọc" của Zalo Web qua dạng URI favicon (data: hay http/https).
/// Chỉ xem dạng địa chỉ favicon và nó có đổi hay không; không lưu, không giải mã ảnh, không ghi URL vào log.
/// </summary>
public sealed class FaviconUnreadDetector
{
    private readonly object _l = new();
    private string? _last;
    private bool _hasUnread;

    public bool HasUnread { get { lock (_l) return _hasUnread; } }

    public event Action? NewMessage;
    public event Action<bool>? UnreadChanged;
    public event Action? Updated;

    public static bool IsBadge(string? uri) =>
        uri != null && uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase);

    /// <summary>Phân loại favicon an toàn để ghi log theo S0-SPEC §4: data | http | other | none.</summary>
    public static FaviconKind KindEnumOf(string? uri)
    {
        if (string.IsNullOrEmpty(uri)) return FaviconKind.None;
        if (uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) return FaviconKind.Data;
        if (uri.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || uri.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return FaviconKind.Http;
        return FaviconKind.Other;
    }

    public static string KindOf(string? uri) => KindEnumOf(uri) switch
    {
        FaviconKind.Data => "data",
        FaviconKind.Http => "http",
        FaviconKind.Other => "other",
        _ => "none",
    };

    public const int MoreThanFive = 6;

    private static readonly Dictionary<string, int> KnownBadges = new(StringComparer.Ordinal)
    {
        ["eb03ac"] = 1, ["350909"] = 2, ["16d2d9"] = 3, ["d7c078"] = 4, ["d5f9c5"] = 5, ["61e5e6"] = MoreThanFive,
        ["8d5fdc"] = 1, ["9b6008"] = MoreThanFive,
    };

    public static int? CountOf(string? uri) =>
        IsBadge(uri) && KnownBadges.TryGetValue(ShortHash(uri), out var n) ? n : null;

    public static string ShortHash(string? v)
    {
        uint h = 2166136261;
        foreach (char c in v ?? "") { h ^= c; h *= 16777619; }
        return (h & 0xFFFFFF).ToString("x6");
    }

    public int? Count { get { lock (_l) return CountOf(_last); } }

    /// <summary>Cập nhật favicon; trả về true nếu URI favicon khác lần trước.</summary>
    public bool OnFavicon(string? uri)
    {
        bool badge = IsBadge(uri), changed, isNew, uriChanged;
        lock (_l)
        {
            uriChanged = !string.Equals(uri, _last, StringComparison.Ordinal);
            isNew = badge && uriChanged
                    && !(CountOf(uri) is int now && CountOf(_last) is int before && now < before);
            changed = badge != _hasUnread;
            _hasUnread = badge;
            _last = uri;
        }
        if (changed) UnreadChanged?.Invoke(badge);
        if (isNew) NewMessage?.Invoke();
        if (uriChanged) Updated?.Invoke();
        return uriChanged;
    }
}
