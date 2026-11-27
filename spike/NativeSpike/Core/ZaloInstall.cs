// Nguồn: MultiDepLao src/MultiDepLao.Core/ZaloInstall.cs (GPL-3.0) — chỉ phần FindLatest + EnsureNoCapCopyAsync,
// đích đổi sang <root>\engines\zalo-nocap\<ver>\, không xóa thư mục (bản sao dở dang được chép đè).
namespace NativeSpike.Core;

public sealed record ZaloVersion(Version Version, string DirName, string SourceDir)
{
    public string ExePath => Path.Combine(SourceDir, "Zalo.exe");
    public string VersionText => DirName.StartsWith("Zalo-", StringComparison.OrdinalIgnoreCase) ? DirName[5..] : DirName;
}

/// <summary>Tìm bản cài Zalo PC (CHỈ ĐỌC) và dựng bản sao không ZaloCap dưới engines.</summary>
public sealed class ZaloInstall
{
    public const string CompleteMarker = ".od-complete";
    public const string CopyingMarker = ".od-copying";
    public const string CapExeName = "ZaloCap.exe";

    private readonly SpikeRoot _root;
    private readonly Func<string, bool> _verifyExe;
    private readonly SafeLog? _log;
    private readonly SemaphoreSlim _copyLock = new(1, 1);
    public string InstallRoot { get; }

    public ZaloInstall(SpikeRoot root, string? installRoot = null, Func<string, bool>? verifyExe = null, SafeLog? log = null)
    {
        _root = root;
        _log = log;
        _verifyExe = verifyExe ?? Authenticode.VerifyZalo;
        InstallRoot = installRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Zalo");
    }

    public static Version? ParseVersion(string dirName)
    {
        if (!dirName.StartsWith("Zalo-", StringComparison.OrdinalIgnoreCase)) return null;
        return Version.TryParse(dirName.Substring(5), out var v) ? v : null;
    }

    /// <summary>Bản cài gốc mới nhất (so sánh theo số). Chỉ đọc.</summary>
    public ZaloVersion? FindLatest()
    {
        if (!Directory.Exists(InstallRoot)) return null;
        return Directory.EnumerateDirectories(InstallRoot)
            .Select(d => (d, v: ParseVersion(Path.GetFileName(d))))
            .Where(x => x.v != null && File.Exists(Path.Combine(x.d, "Zalo.exe")))
            .Select(x => new ZaloVersion(x.v!, Path.GetFileName(x.d), x.d))
            .OrderByDescending(x => x.Version).FirstOrDefault();
    }

    public string NoCapDirFor(ZaloVersion v) => _root.Under("engines", "zalo-nocap", v.VersionText);

    public bool IsCopyComplete(string dir) =>
        File.Exists(Path.Combine(dir, "Zalo.exe")) && File.Exists(Path.Combine(dir, CompleteMarker))
        && !File.Exists(Path.Combine(dir, CopyingMarker))
        && !Directory.EnumerateFiles(dir, CapExeName, SearchOption.AllDirectories).Any();

    /// <summary>Đảm bảo có bản sao nocap của bản cài mới nhất; trả về Zalo.exe trong bản sao (đã kiểm chữ ký).</summary>
    public async Task<string> EnsureNoCapCopyAsync(IProgress<double>? progress = null, CancellationToken ct = default)
    {
        await _copyLock.WaitAsync(ct);
        try { return await Task.Run(() => EnsureCore(progress, ct), ct); }
        finally { _copyLock.Release(); }
    }

    private string EnsureCore(IProgress<double>? progress, CancellationToken ct)
    {
        var src = FindLatest() ?? throw new FileNotFoundException("Không thấy Zalo PC dưới thư mục cài");
        var dst = NoCapDirFor(src);
        var dstExe = Path.Combine(dst, "Zalo.exe");
        if (Directory.Exists(dst) && IsCopyComplete(dst) && _verifyExe(dstExe)) { progress?.Report(1); return dstExe; }

        if (!_verifyExe(src.ExePath))
            throw new InvalidOperationException("Zalo.exe của bản cài gốc không có chữ ký hợp lệ của VNG; từ chối.");

        if (!SpikeRoot.IsUnder(dst, _root.ZaloNoCapRoot)) throw new InvalidOperationException("Đích ngoài zalo-nocap");
        Directory.CreateDirectory(dst);
        File.WriteAllText(Path.Combine(dst, CopyingMarker), DateTime.UtcNow.ToString("o"));
        File.Delete(Path.Combine(dst, CompleteMarker));

        var files = Directory.EnumerateFiles(src.SourceDir, "*", SearchOption.AllDirectories)
            .Where(f => !Path.GetFileName(f).Equals(CapExeName, StringComparison.OrdinalIgnoreCase))
            .Select(f => new FileInfo(f)).ToList();
        long total = Math.Max(1, files.Sum(f => f.Length)), done = 0;
        foreach (var dir in Directory.EnumerateDirectories(src.SourceDir, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(dst, Path.GetRelativePath(src.SourceDir, dir)));
        foreach (var f in files)
        {
            ct.ThrowIfCancellationRequested();
            var target = Path.Combine(dst, Path.GetRelativePath(src.SourceDir, f.FullName));
            if (!SpikeRoot.IsUnder(target, dst)) throw new InvalidOperationException("Tệp đích ngoài bản sao");
            for (int attempt = 1; ; attempt++)   // bản cài gốc có thể đang tự cập nhật / tệp đang bị mở trong tích tắc
            {
                try { File.Copy(f.FullName, target, true); break; }
                catch (IOException) when (attempt < 3) { Thread.Sleep(200 * attempt); }
            }
            done += f.Length;
            progress?.Report((double)done / total);
        }
        // ZaloCap.exe sót lại trong bản sao (lần chép cũ): xóa — chỉ trong dst đã kiểm nằm dưới zalo-nocap.
        foreach (var cap in Directory.EnumerateFiles(dst, CapExeName, SearchOption.AllDirectories).ToList())
            if (SpikeRoot.IsUnder(cap, dst) && SpikeRoot.IsUnder(dst, _root.ZaloNoCapRoot)) File.Delete(cap);
        File.Delete(Path.Combine(dst, CopyingMarker));
        File.WriteAllText(Path.Combine(dst, CompleteMarker), DateTime.UtcNow.ToString("o"));
        _log?.Info(null, "NOCAP", $"ver={src.VersionText} files={files.Count} mb={total / 1048576.0:F0}");

        if (!IsCopyComplete(dst)) throw new InvalidOperationException("Bản sao chưa hoàn tất hoặc còn ZaloCap");
        if (!_verifyExe(dstExe)) throw new InvalidOperationException("Bản sao Zalo.exe không qua kiểm chữ ký");
        return dstExe;
    }
}
