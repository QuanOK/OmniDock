// Nguồn: MultiDepLao src/MultiDepLao.Core/AppPaths.cs (GPL-3.0) — điều chỉnh cho bố cục thư mục S0-SPEC §1
using System.IO;

namespace WebSpike.Core;

public enum IsolationMode { Udf, Profile }

public static class IsolationModeExtensions
{
    public static string ToCliName(this IsolationMode mode) =>
        mode == IsolationMode.Profile ? "profile" : "udf";
}

/// <summary>
/// Quản lý thư mục dữ liệu của WebSpike theo S0-SPEC §1.
/// Gốc mặc định: %LOCALAPPDATA%\OmniDock-Spike\ (ghi đè bằng OMNIDOCK_SPIKE_ROOT).
/// Không tự tạo thư mục trong constructor; mọi đường dẫn theo tài khoản đều kiểm AccountId và IsUnder.
/// </summary>
public sealed class SpikeRoot
{
    public const string EnvVarName = "OMNIDOCK_SPIKE_ROOT";

    public string Root { get; }
    public string WebUdfRoot { get; }
    public string WebSharedDir { get; }
    public string DownloadsRoot { get; }
    public string LogsDir { get; }
    public string WebLogFile { get; }
    public string WebMemCsvFile { get; }
    public string SelftestSummaryFile { get; }
    public string AccountsFile { get; }

    public SpikeRoot(string? rootOverride = null)
    {
        var chosen = ResolveRoot(rootOverride, Environment.GetEnvironmentVariable(EnvVarName));
        Root = Path.GetFullPath(chosen);
        WebUdfRoot = Path.Combine(Root, "web", "udf");
        WebSharedDir = Path.Combine(Root, "web", "shared");
        DownloadsRoot = Path.Combine(Root, "downloads");
        LogsDir = Path.Combine(Root, "logs");
        WebLogFile = Path.Combine(LogsDir, "web-spike.log");
        WebMemCsvFile = Path.Combine(LogsDir, "web-mem.csv");
        SelftestSummaryFile = Path.Combine(LogsDir, "selftest.txt");
        AccountsFile = Path.Combine(Root, "web-accounts.json");
    }

    /// <summary>Xác định thư mục gốc: ưu tiên rootOverride → envValue → %LOCALAPPDATA%\OmniDock-Spike.</summary>
    public static string ResolveRoot(string? rootOverride, string? envValue)
    {
        if (!string.IsNullOrWhiteSpace(rootOverride))
            return Path.GetFullPath(rootOverride.Trim());
        if (!string.IsNullOrWhiteSpace(envValue))
            return Path.GetFullPath(envValue.Trim());
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
            localAppData = Path.GetTempPath();
        return Path.GetFullPath(Path.Combine(localAppData, "OmniDock-Spike"));
    }

    /// <summary>
    /// Tạo gốc tạm MỚI duy nhất (selftest-&lt;guid&gt;) dưới OMNIDOCK_SPIKE_ROOT nếu có đặt, hoặc dưới %TEMP%.
    /// Từ chối chạy nếu thư mục đích đã tồn tại (chống dương tính giả do log/UDF cũ).
    /// </summary>
    public static SpikeRoot CreateUniqueSelftestRoot(string? envOverride = null)
    {
        var baseDir = !string.IsNullOrWhiteSpace(envOverride)
            ? Path.GetFullPath(envOverride.Trim())
            : Path.GetFullPath(Path.GetTempPath());
        var subName = $"selftest-{Guid.NewGuid():N}";
        return CreateUniqueSelftestRootAt(baseDir, subName);
    }

    public static SpikeRoot CreateUniqueSelftestRootAt(string baseDir, string subFolderName)
    {
        if (string.IsNullOrWhiteSpace(baseDir))
            throw new ArgumentException("Thư mục cơ sở selftest không được rỗng.", nameof(baseDir));
        if (string.IsNullOrWhiteSpace(subFolderName) || subFolderName.IndexOfAny(new[] { '\\', '/', ':' }) >= 0 || subFolderName.Contains(".."))
            throw new ArgumentException("Tên thư mục con selftest không hợp lệ.", nameof(subFolderName));

        var baseFull = Path.GetFullPath(baseDir);
        var target = Path.GetFullPath(Path.Combine(baseFull, subFolderName));
        if (!IsUnder(target, baseFull))
            throw new ArgumentException("Thư mục selftest nằm ngoài thư mục cơ sở.", nameof(subFolderName));

        if (Directory.Exists(target) || File.Exists(target))
            throw new IOException("Thư mục gốc selftest đã tồn tại; từ chối tái sử dụng.");

        Directory.CreateDirectory(target);
        return new SpikeRoot(target);
    }

    public string WebUdfDir(string accountId) => SubDirUnder(WebUdfRoot, accountId);

    public string DownloadDir(string accountId) => SubDirUnder(DownloadsRoot, accountId);

    private string SubDirUnder(string parentRoot, string accountId)
    {
        var validId = AccountId.RequireValid(accountId);
        var full = Path.GetFullPath(Path.Combine(parentRoot, validId));
        if (!IsUnder(full, parentRoot) || !IsUnder(full, Root))
            throw new ArgumentException("Đường dẫn tài khoản nằm ngoài thư mục gốc.", nameof(accountId));
        return full;
    }

    /// <summary>true nếu path (sau chuẩn hóa) nằm NGHIÊM NGẶT dưới root.</summary>
    public static bool IsUnder(string path, string root)
    {
        if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(root)) return false;
        var p = Path.GetFullPath(path);
        var r = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
        return p.Length > r.Length && p.StartsWith(r, StringComparison.OrdinalIgnoreCase);
    }
}
