// Nguồn: MultiDepLao src/MultiDepLao.Core/AppPaths.cs (GPL-3.0) — điều chỉnh cho bố cục thư mục S0-SPEC §1
using System.IO;

namespace WebSpike.Core;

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
