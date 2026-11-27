// Nguồn: MultiDepLao src/MultiDepLao.Core/WebAccountLogic.cs (GPL-3.0) — mở rộng cho 5 nền tảng theo S0-SPEC §5
namespace WebSpike.Core;

public enum NewWindowAction
{
    /// <summary>Mở cửa sổ WPF con dùng CÙNG environment/profile của tài khoản (host nền tảng/đăng nhập).</summary>
    ChildWindow,
    /// <summary>Mở bằng trình duyệt mặc định của hệ điều hành (host ngoài).</summary>
    ExternalBrowser,
    /// <summary>Chặn (scheme không hợp lệ hoặc popup tự mở ngoài nền tảng không do người dùng bấm).</summary>
    Block,
}

/// <summary>Chính sách phân loại NewWindowRequested theo S0-SPEC §5.</summary>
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
        if (string.IsNullOrWhiteSpace(rawUri))
            return isUserInitiated ? NewWindowAction.ChildWindow : NewWindowAction.Block;

        if (!Uri.TryCreate(rawUri.Trim(), UriKind.Absolute, out var u))
            return NewWindowAction.Block;

        if (u.Scheme.Equals("about", StringComparison.OrdinalIgnoreCase))
            return NewWindowAction.ChildWindow;

        if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps)
            return NewWindowAction.Block;

        if (IsHostInList(u.Host, PlatformAndAuthDomains)
            || (extraInternalDomains != null && IsHostInList(u.Host, extraInternalDomains)))
            return NewWindowAction.ChildWindow;

        return isUserInitiated ? NewWindowAction.ExternalBrowser : NewWindowAction.Block;
    }

    /// <summary>true nếu host khớp chính xác hoặc là subdomain (chống giả mạo kiểu evilzalo.me).</summary>
    public static bool IsHostInList(string? host, IReadOnlyList<string> domains)
    {
        if (string.IsNullOrWhiteSpace(host)) return false;
        foreach (var d in domains)
        {
            if (host.Equals(d, StringComparison.OrdinalIgnoreCase)
                || host.EndsWith("." + d, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
