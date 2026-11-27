using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WebSpike.Core;

public sealed record WebAccountInfo(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("platform")] string Platform,
    [property: JsonPropertyName("url")] string Url);

/// <summary>Danh mục 10 tài khoản Web mặc định theo S0-SPEC §2, đọc/ghi web-accounts.json.</summary>
public static class AccountCatalog
{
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

    /// <summary>Đọc web-accounts.json; nếu chưa có thì ghi danh mục mặc định rồi trả về.</summary>
    public static IReadOnlyList<WebAccountInfo> LoadOrCreate(SpikeRoot root)
    {
        if (!File.Exists(root.AccountsFile))
        {
            Save(root, Defaults);
            return Defaults;
        }

        try
        {
            var json = File.ReadAllText(root.AccountsFile);
            var parsed = JsonSerializer.Deserialize<List<WebAccountInfo>>(json, JsonOpts);
            if (parsed == null || parsed.Count == 0)
            {
                Save(root, Defaults);
                return Defaults;
            }

            var valid = new List<WebAccountInfo>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in parsed)
            {
                if (item == null || !AccountId.IsValid(item.Id) || !seen.Add(item.Id)) continue;
                if (!Uri.TryCreate(item.Url, UriKind.Absolute, out var u)
                    || (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps))
                    continue;
                var platform = string.IsNullOrWhiteSpace(item.Platform) ? "web" : item.Platform.Trim().ToLowerInvariant();
                valid.Add(new WebAccountInfo(item.Id, platform, u.AbsoluteUri));
            }
            return valid.Count > 0 ? valid : Defaults;
        }
        catch
        {
            return Defaults;
        }
    }

    public static void Save(SpikeRoot root, IReadOnlyList<WebAccountInfo> accounts)
    {
        var json = JsonSerializer.Serialize(accounts, JsonOpts);
        AtomicFile.WriteAllText(root.AccountsFile, json);
    }
}
