using System.Text;

namespace WebSpike.Core;

/// <summary>Trích xuất chỉ phần host (không path/query/fragment/userinfo) từ URL để ghi log an toàn theo S0-SPEC §3.</summary>
public static class HostOnly
{
    public const string InvalidHost = "invalid";

    public static string Extract(string? rawUri)
    {
        if (string.IsNullOrWhiteSpace(rawUri)) return InvalidHost;
        if (!Uri.TryCreate(rawUri.Trim(), UriKind.Absolute, out var u)) return InvalidHost;

        if (u.Scheme.Equals("about", StringComparison.OrdinalIgnoreCase))
            return "about";

        if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps)
            return InvalidHost;

        var host = u.IdnHost;
        if (string.IsNullOrWhiteSpace(host)) return InvalidHost;

        var sb = new StringBuilder(host.Length);
        foreach (var ch in host.ToLowerInvariant())
        {
            if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch is '.' or '-' or ':' or '[' or ']')
                sb.Append(ch);
        }

        return sb.Length > 0 ? sb.ToString() : InvalidHost;
    }
}
