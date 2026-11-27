// Nguồn: MultiDepLao src/MultiDepLao.Core/ChildEnvironment.cs (GPL-3.0) — thêm kiểm thư mục hồ sơ nằm dưới gốc spike.
namespace NativeSpike.Core;

/// <summary>
/// Môi trường tiến trình con: bắt đầu từ môi trường hiện tại, GỠ mọi biến có tiền tố ELECTRON / VSCODE / NODE_ / CHROME
/// (không phân biệt hoa thường). Zalo PC: USERPROFILE/APPDATA/LOCALAPPDATA/TEMP/TMP trỏ dưới thư mục TK.
/// </summary>
public static class ChildEnvironment
{
    public static readonly string[] StripPrefixes = { "ELECTRON", "VSCODE", "NODE_", "CHROME" };
    public static readonly string[] ProfileVars = { "USERPROFILE", "APPDATA", "LOCALAPPDATA", "TEMP", "TMP" };

    public static bool ShouldStrip(string name) =>
        StripPrefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase));

    public static Dictionary<string, string> FromCurrent()
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (System.Collections.DictionaryEntry e in Environment.GetEnvironmentVariables())
            d[(string)e.Key] = (string?)e.Value ?? "";
        return d;
    }

    public static string RoamingDir(string profileDir) => Path.Combine(profileDir, "AppData", "Roaming");
    public static string LocalDir(string profileDir) => Path.Combine(profileDir, "AppData", "Local");
    public static string TempDir(string profileDir) => Path.Combine(LocalDir(profileDir), "Temp");

    /// <summary>Chỉ gỡ 4 tiền tố (Telegram: dữ liệu cô lập bằng -workdir).</summary>
    public static Dictionary<string, string> Stripped(IEnumerable<KeyValuePair<string, string>> currentEnv)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in currentEnv)
        {
            if (ShouldStrip(kv.Key)) continue;
            d[kv.Key] = kv.Value;
        }
        return d;
    }

    /// <summary>Gỡ 4 tiền tố + đặt biến hồ sơ dưới <paramref name="profileDir"/>. Ném nếu profileDir không nằm dưới gốc spike.</summary>
    public static Dictionary<string, string> BuildIsolated(IEnumerable<KeyValuePair<string, string>> currentEnv, string profileDir, string spikeRoot)
    {
        if (!SpikeRoot.IsUnder(profileDir, spikeRoot)) throw new ArgumentException("Thư mục hồ sơ nằm ngoài gốc spike", nameof(profileDir));
        profileDir = Path.GetFullPath(profileDir);
        var d = Stripped(currentEnv);
        d["USERPROFILE"] = profileDir;
        d["APPDATA"] = RoamingDir(profileDir);
        d["LOCALAPPDATA"] = LocalDir(profileDir);
        d["TEMP"] = TempDir(profileDir);
        d["TMP"] = TempDir(profileDir);
        foreach (var v in ProfileVars)
            if (!SpikeRoot.IsUnder(d[v], spikeRoot)) throw new InvalidOperationException($"{v} nằm ngoài gốc spike");
        return d;
    }

    public static void EnsureDirectories(string profileDir)
    {
        Directory.CreateDirectory(RoamingDir(profileDir));
        Directory.CreateDirectory(LocalDir(profileDir));
        Directory.CreateDirectory(TempDir(profileDir));
    }
}
