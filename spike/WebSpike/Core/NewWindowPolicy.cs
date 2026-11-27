// Nguồn: MultiDepLao src/MultiDepLao.Core/WebAccountLogic.cs (GPL-3.0) — mở rộng cho 5 nền tảng theo S0-SPEC §5
namespace WebSpike.Core;

public enum NewWindowAction
{
    /// <summary>Mở cửa sổ WPF con dùng CÙNG environment/profile của tài khoản (host nền tảng/đăng nhập).</summary>
    ChildWindow,
    /// <summary>Mở bằng trình duyệt mặc định của hệ điều hành (host ngoài).</summary>
    ExternalBrowser,
    /// <summary>Popup trống (about:blank / URI rỗng) do người dùng bấm: dùng WebView ẩn chờ điều hướng http(s) đầu tiên để quyết định.</summary>
    DeferredPopup,
    /// <summary>Chặn (scheme không hợp lệ hoặc popup không do người dùng bấm).</summary>
    Block,
}

public enum ChildNavigationAction
{
    Allow,
    CancelAndOpenExternal,
    Cancel,
}

/// <summary>Chính sách phân loại NewWindowRequested và điều hướng cửa sổ con theo S0-SPEC §5.</summary>
public static class NewWindowPolicy
{
    public static readonly string[] PlatformAndAuthDomains =
    {
        // Microsoft / Teams
        "microsoft.com",
        "microsoftonline.com",
        "live.com",
        "office.com",
        "office365.com",
        "msauth.net",
        "msftauth.net",
        "sharepoint.com",
        "onedrive.com",
        "skype.com",
        "teams.cdn.office.net",
        // Facebook / Messenger
        "facebook.com",
        "messenger.com",
        "fb.com",
        "fbcdn.net",
        "fbsbx.com",
        "meta.com",
        // Zalo
        "zalo.me",
        "zaloapp.com",
        "zdn.vn",
        "zing.vn",
        // Telegram
        "telegram.org",
        "t.me",
        // WhatsApp
        "whatsapp.com",
        "whatsapp.net",
    };

    public static NewWindowAction Classify(
        string? rawUri,
        bool isUserInitiated,
        IReadOnlyList<string>? extraInternalDomains = null)
    {
        // Popup rỗng / about:blank chỉ được phép mở dạng chờ (DeferredPopup) khi do người dùng bấm; tự mở -> Block.
        if (string.IsNullOrWhiteSpace(rawUri))
            return isUserInitiated ? NewWindowAction.DeferredPopup : NewWindowAction.Block;

        if (!Uri.TryCreate(rawUri.Trim(), UriKind.Absolute, out var u))
            return NewWindowAction.Block;

        if (u.Scheme.Equals("about", StringComparison.OrdinalIgnoreCase))
            return isUserInitiated ? NewWindowAction.DeferredPopup : NewWindowAction.Block;

        if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps)
            return NewWindowAction.Block;

        if (IsHostAllowed(u.Host, extraInternalDomains))
            return NewWindowAction.ChildWindow;

        return isUserInitiated ? NewWindowAction.ExternalBrowser : NewWindowAction.Block;
    }

    /// <summary>
    /// Kiểm tra điều hướng trong cửa sổ con (PopupWindow):
    /// - about:* -> Allow (trạng thái khởi đầu)
    /// - http(s) thuộc danh sách nền tảng/đăng nhập (kèm extraAuthHosts) -> Allow
    /// - http(s) ngoài danh sách -> CancelAndOpenExternal
    /// - scheme khác -> Cancel
    /// </summary>
    public static ChildNavigationAction ClassifyChildNavigation(
        string? rawUri,
        IReadOnlyList<string>? extraInternalDomains = null)
    {
        if (string.IsNullOrWhiteSpace(rawUri))
            return ChildNavigationAction.Cancel;

        if (!Uri.TryCreate(rawUri.Trim(), UriKind.Absolute, out var u))
            return ChildNavigationAction.Cancel;

        if (u.Scheme.Equals("about", StringComparison.OrdinalIgnoreCase))
            return ChildNavigationAction.Allow;

        if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps)
            return ChildNavigationAction.Cancel;

        return IsHostAllowed(u.Host, extraInternalDomains)
            ? ChildNavigationAction.Allow
            : ChildNavigationAction.CancelAndOpenExternal;
    }

    /// <summary>true nếu URI là http(s) và host thuộc danh sách nền tảng/đăng nhập (hoặc extraInternalDomains).</summary>
    public static bool IsAllowedInternalUri(string? rawUri, IReadOnlyList<string>? extraInternalDomains = null)
    {
        if (string.IsNullOrWhiteSpace(rawUri)) return false;
        if (!Uri.TryCreate(rawUri.Trim(), UriKind.Absolute, out var u)) return false;
        if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps) return false;
        return IsHostAllowed(u.Host, extraInternalDomains);
    }

    public static bool IsHostAllowed(string? host, IReadOnlyList<string>? extraInternalDomains = null) =>
        IsHostInList(host, PlatformAndAuthDomains)
        || (extraInternalDomains != null && IsHostInList(host, extraInternalDomains));

    /// <summary>true nếu host khớp chính xác hoặc là subdomain (chống giả mạo kiểu evilzalo.me).</summary>
    public static bool IsHostInList(string? host, IReadOnlyList<string> domains)
    {
        if (string.IsNullOrWhiteSpace(host)) return false;
        foreach (var d in domains)
        {
            if (string.IsNullOrWhiteSpace(d)) continue;
            if (host.Equals(d, StringComparison.OrdinalIgnoreCase)
                || host.EndsWith("." + d, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
