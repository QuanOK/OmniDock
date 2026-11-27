using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace WebSpike.Core;

public sealed record WebAccountInfo(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("platform")] string Platform,
    [property: JsonPropertyName("url")] string Url,
    [property: JsonPropertyName("extraAuthHosts"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? ExtraAuthHosts = null);

public sealed record WebAccountsConfig(
    [property: JsonPropertyName("accounts")] IReadOnlyList<WebAccountInfo> Accounts,
    [property: JsonPropertyName("extraAuthHosts")] IReadOnlyList<string> ExtraAuthHosts);

/// <summary>Danh mục 10 tài khoản Web mặc định theo S0-SPEC §2, đọc/ghi web-accounts.json (hỗ trợ extraAuthHosts cho SSO).</summary>
public static class AccountCatalog
{
    private static readonly Regex ValidDomainRegex = new(
        "^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?(?:\\.[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?)+$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public static IReadOnlyList<WebAccountInfo> Defaults { get; } = new List<WebAccountInfo>
    {
        new("zalo-1",      "zalo",      "https://chat.zalo.me/"),
        new("zalo-2",      "zalo",      "https://chat.zalo.me/"),
        new("messenger-1", "messenger", "https://www.facebook.com/messages/"),
        new("messenger-2", "messenger", "https://www.facebook.com/messages/"),
        new("teams-1",     "teams",     "https://teams.microsoft.com/v2/"),
        new("teams-2",     "teams",     "https://teams.microsoft.com/v2/"),
        new("telegram-1",  "telegram",  "https://web.telegram.org/k/"),
        new("telegram-2",  "telegram",  "https://web.telegram.org/a/"),
        new("whatsapp-1",  "whatsapp",  "https://web.whatsapp.com/"),
        new("whatsapp-2",  "whatsapp",  "https://web.whatsapp.com/"),
    };

    /// <summary>Đọc web-accounts.json (hỗ trợ cả dạng object { extraAuthHosts, accounts } và mảng cũ); nếu chưa có thì tạo mặc định.</summary>
    public static WebAccountsConfig LoadConfigOrCreate(SpikeRoot root)
    {
        if (!File.Exists(root.AccountsFile))
        {
            var defaultCfg = new WebAccountsConfig(Defaults, Array.Empty<string>());
            SaveConfig(root, defaultCfg);
            return defaultCfg;
        }

        try
        {
            var json = File.ReadAllText(root.AccountsFile);
            using var doc = JsonDocument.Parse(json);
            var rootElem = doc.RootElement;

            List<WebAccountInfo>? parsedAccounts = null;
            var extraHosts = new List<string>();

            if (rootElem.ValueKind == JsonValueKind.Array)
            {
                parsedAccounts = JsonSerializer.Deserialize<List<WebAccountInfo>>(json, JsonOpts);
            }
            else if (rootElem.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in rootElem.EnumerateObject())
                {
                    if (prop.Name.Equals("accounts", StringComparison.OrdinalIgnoreCase)
                        && prop.Value.ValueKind == JsonValueKind.Array)
                    {
                        parsedAccounts = prop.Value.Deserialize<List<WebAccountInfo>>(JsonOpts);
                    }
                    else if (prop.Name.Equals("extraAuthHosts", StringComparison.OrdinalIgnoreCase)
                        && prop.Value.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var h in prop.Value.EnumerateArray())
                        {
                            if (h.ValueKind == JsonValueKind.String && NormalizeDomain(h.GetString()) is { } norm)
                                extraHosts.Add(norm);
                        }
                    }
                }
            }

            if (parsedAccounts == null || parsedAccounts.Count == 0)
            {
                var defaultCfg = new WebAccountsConfig(Defaults, DeduplicateHosts(extraHosts));
                SaveConfig(root, defaultCfg);
                return defaultCfg;
            }

            var valid = new List<WebAccountInfo>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in parsedAccounts)
            {
                if (item == null || !AccountId.IsValid(item.Id) || !seen.Add(item.Id)) continue;
                if (!Uri.TryCreate(item.Url, UriKind.Absolute, out var u)
                    || (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps))
                    continue;
                var platform = string.IsNullOrWhiteSpace(item.Platform) ? "web" : item.Platform.Trim().ToLowerInvariant();
                IReadOnlyList<string>? accExtra = null;
                if (item.ExtraAuthHosts is { Count: > 0 })
                {
                    var normList = item.ExtraAuthHosts
                        .Select(NormalizeDomain)
                        .Where(d => d != null)
                        .Select(d => d!)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    if (normList.Count > 0) accExtra = normList;
                }
                valid.Add(new WebAccountInfo(item.Id, platform, u.AbsoluteUri, accExtra));
            }

            return new WebAccountsConfig(
                valid.Count > 0 ? valid : Defaults,
                DeduplicateHosts(extraHosts));
        }
        catch
        {
            return new WebAccountsConfig(Defaults, Array.Empty<string>());
        }
    }

    public static IReadOnlyList<WebAccountInfo> LoadOrCreate(SpikeRoot root) =>
        LoadConfigOrCreate(root).Accounts;

    public static void SaveConfig(SpikeRoot root, WebAccountsConfig config)
    {
        var json = JsonSerializer.Serialize(config, JsonOpts);
        AtomicFile.WriteAllText(root.AccountsFile, json);
    }

    public static void Save(SpikeRoot root, IReadOnlyList<WebAccountInfo> accounts, IReadOnlyList<string>? extraAuthHosts = null) =>
        SaveConfig(root, new WebAccountsConfig(accounts, extraAuthHosts ?? Array.Empty<string>()));

    public static string? NormalizeDomain(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var s = raw.Trim().TrimStart('.').ToLowerInvariant();
        return ValidDomainRegex.IsMatch(s) ? s : null;
    }

    private static IReadOnlyList<string> DeduplicateHosts(IEnumerable<string> hosts) =>
        hosts.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
}
