namespace NativeSpike.Core;

/// <summary>
/// Gốc dữ liệu spike (S0-SPEC §1): <c>%LOCALAPPDATA%\OmniDock-Spike\</c>, biến <c>OMNIDOCK_SPIKE_ROOT</c> ghi đè.
/// Mọi đường dẫn dựng từ đây đều đi qua <see cref="Under"/> (GetFullPath + kiểm nằm NGHIÊM NGẶT dưới gốc).
/// </summary>
public sealed class SpikeRoot
{
    public const string EnvVar = "OMNIDOCK_SPIKE_ROOT";

    public string Root { get; }

    public SpikeRoot(string root)
    {
        if (string.IsNullOrWhiteSpace(root)) throw new ArgumentException("Gốc rỗng", nameof(root));
        if (!Path.IsPathFullyQualified(root)) throw new ArgumentException("Gốc phải là đường dẫn tuyệt đối", nameof(root));
        Root = Path.GetFullPath(root).TrimEnd('\\', '/');
    }

    /// <summary>Gốc theo biến môi trường (nếu có) hoặc mặc định.</summary>
    public static SpikeRoot FromEnvironment(Func<string, string?>? getEnv = null)
    {
        getEnv ??= Environment.GetEnvironmentVariable;
        var o = getEnv(EnvVar);
        if (!string.IsNullOrWhiteSpace(o)) return new SpikeRoot(o);
        return new SpikeRoot(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OmniDock-Spike"));
    }

    /// <summary>true nếu <paramref name="path"/> (sau chuẩn hóa) nằm NGHIÊM NGẶT dưới <paramref name="root"/>.</summary>
    public static bool IsUnder(string? path, string root)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        try
        {
            if (!Path.IsPathFullyQualified(path)) return false;
            var p = Path.GetFullPath(path).TrimEnd('\\', '/');
            var r = Path.GetFullPath(root).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            return p.Length > r.Length && p.StartsWith(r, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException) { return false; }
    }

    /// <summary>Ghép các phần dưới gốc; ném nếu kết quả không nằm dưới gốc (chặn <c>..</c>, đường dẫn tuyệt đối...).</summary>
    public string Under(params string[] parts)
    {
        foreach (var p in parts)
            if (string.IsNullOrEmpty(p) || Path.IsPathRooted(p)) throw new ArgumentException($"Phần đường dẫn không hợp lệ");
        var full = Path.GetFullPath(Path.Combine(new[] { Root }.Concat(parts).ToArray()));
        if (!IsUnder(full, Root)) throw new ArgumentException("Đường dẫn nằm ngoài gốc spike");
        return full;
    }

    public string EnginesDir => Under("engines");
    public string ZaloNoCapRoot => Under("engines", "zalo-nocap");
    public string TelegramEngineDir => Under("engines", "telegram");
    public string TelegramExe => Under("engines", "telegram", "Telegram.exe");
    public string DummyEngineDir => Under("engines", "dummy");
    public string LogsDir => Under("logs");
    public string LogFile => Under("logs", "native-spike.log");
    public string MemCsv => Under("logs", "native-mem.csv");

    /// <summary>Thư mục TK: zalopc → native\zalo\&lt;acc&gt;, tgdesk → native\telegram\&lt;acc&gt;, dummy → native\dummy\&lt;acc&gt;.</summary>
    public string AccountDir(AccountId acc) => Under("native", acc.Platform switch
    {
        NativePlatform.ZaloPc => "zalo",
        NativePlatform.TelegramDesktop => "telegram",
        NativePlatform.Dummy => "dummy",
        _ => throw new ArgumentOutOfRangeException(nameof(acc)),
    }, acc.Value);

    public string PidFile(AccountId acc) => Path.Combine(AccountDir(acc), "od.pid");

    public string DownloadsDir(AccountId acc) => Under("downloads", acc.Value);
}
