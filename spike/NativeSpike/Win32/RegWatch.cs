using Microsoft.Win32;
using NativeSpike.Core;

namespace NativeSpike.Win32;

/// <summary>
/// REGWATCH: CHỈ ĐỌC registry HKCU (OpenSubKey writable:false, không bao giờ ghi) để phát hiện app chạy từ engines\ tự
/// đăng ký protocol / tự khởi động trỏ về thư mục spike (lượt smoke đầu: bản nocap Zalo đã ghi đè zalo\shell\open\command).
/// Log chỉ tên khóa cố định + changed + points_to=spike|real|other|missing; giá trị thô (có tên người dùng) chỉ giữ trong bộ nhớ.
/// </summary>
public sealed class RegWatch
{
    public readonly record struct Entry(bool Exists, string? Raw);

    private static readonly (string Name, string Path)[] CommandKeys =
    {
        ("zalo_cmd", @"Software\Classes\zalo\shell\open\command"),
        ("tg_cmd", @"Software\Classes\tg\shell\open\command"),
        ("tonsite_cmd", @"Software\Classes\tonsite\shell\open\command"),
        ("TelegramDesktop.tg_cmd", @"Software\Classes\TelegramDesktop.tg\shell\open\command"),
    };
    private static readonly (string Name, string Path)[] ExistKeys =
    {
        ("TelegramDesktop.tg", @"Software\Classes\TelegramDesktop.tg"),
        ("Software_TelegramDesktop", @"Software\TelegramDesktop"),
    };
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private readonly string _spikeRoot;
    private readonly string[] _realRoots;
    private Dictionary<string, Entry>? _baseline, _prev;

    public RegWatch(string spikeRoot)
    {
        _spikeRoot = spikeRoot;
        _realRoots = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Zalo"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Telegram Desktop"),
        };
    }

    public static Dictionary<string, Entry> Read()
    {
        var d = new Dictionary<string, Entry>(StringComparer.Ordinal);
        var hkcu = Registry.CurrentUser;
        foreach (var (name, path) in CommandKeys)
        {
            using var k = hkcu.OpenSubKey(path, writable: false);
            d[name] = new Entry(k != null, k?.GetValue(null) as string);
        }
        foreach (var (name, path) in ExistKeys)
        {
            using var k = hkcu.OpenSubKey(path, writable: false);
            d[name] = new Entry(k != null, null);
        }
        using (var run = hkcu.OpenSubKey(RunKey, writable: false))
        {
            if (run != null)
                foreach (var v in run.GetValueNames())
                    if (v.Equals("Zalo", StringComparison.OrdinalIgnoreCase) || v.StartsWith("Telegram", StringComparison.OrdinalIgnoreCase))
                        d["run_" + SafeName(v)] = new Entry(true, run.GetValue(v) as string);
        }
        return d;
    }

    /// <summary>Tên giá trị Run chỉ giữ [A-Za-z0-9._-] (tên nhãn hiệu cố định, không chứa đường dẫn).</summary>
    public static string SafeName(string s) =>
        new string(s.Select(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-' ? c : '_').Take(40).ToArray());

    /// <summary>Đường dẫn exe từ lệnh <c>"C:\...\x.exe" "--" "%1"</c> hoặc <c>C:\x.exe -a</c>.</summary>
    public static string? ExeOf(string? cmd)
    {
        if (string.IsNullOrWhiteSpace(cmd)) return null;
        var s = cmd.Trim();
        if (s.StartsWith('"')) { int e = s.IndexOf('"', 1); return e > 1 ? s[1..e] : null; }
        int sp = s.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return sp > 0 ? s[..(sp + 4)] : s.Split(' ')[0];
    }

    public static string Classify(Entry e, string spikeRoot, IEnumerable<string> realRoots)
    {
        if (!e.Exists) return "missing";
        if (e.Raw == null) return "other";
        if (e.Raw.Contains(spikeRoot, StringComparison.OrdinalIgnoreCase)) return "spike";
        var exe = ExeOf(e.Raw);
        if (exe != null && SpikeRoot.IsUnder(exe, spikeRoot)) return "spike";
        if (exe != null && realRoots.Any(r => SpikeRoot.IsUnder(exe, r))) return "real";
        return "other";
    }

    /// <summary>Đọc lại, ghi một dòng REGWATCH mỗi khóa. Trả về các khóa đang trỏ vào spike hoặc đã đổi so với lúc đầu.</summary>
    public List<string> Check(SafeLog log, string? acc, string phase)
    {
        var flagged = new List<string>();
        Dictionary<string, Entry> cur;
        try { cur = Read(); }
        catch (Exception ex) { log.Warn(acc, "REGWATCH", $"phase={phase} error={ex.GetType().Name}"); return flagged; }
        _baseline ??= cur;
        var prev = _prev ?? cur;
        foreach (var key in cur.Keys.Union(_baseline.Keys).Union(prev.Keys).OrderBy(k => k, StringComparer.Ordinal))
        {
            var now = cur.TryGetValue(key, out var c) ? c : new Entry(false, null);
            var before = prev.TryGetValue(key, out var p) ? p : new Entry(false, null);
            var start = _baseline.TryGetValue(key, out var b) ? b : new Entry(false, null);
            bool changed = now != before, sinceStart = now != start;
            var to = Classify(now, _spikeRoot, _realRoots);
            log.Info(acc, "REGWATCH", $"phase={phase} key={key} exists={(now.Exists ? "true" : "false")} changed={(changed ? "true" : "false")} " +
                $"since_start={(sinceStart ? "true" : "false")} points_to={to}");
            if (to == "spike" || sinceStart) flagged.Add($"{key}:points_to={to}:since_start={(sinceStart ? "true" : "false")}");
        }
        _prev = cur;
        return flagged;
    }
}
