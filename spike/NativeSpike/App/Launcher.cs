using System.Diagnostics;
using NativeSpike.Core;

namespace NativeSpike.App;

public sealed class NoEngineException : Exception { public NoEngineException(string m) : base(m) { } }

public sealed record LaunchPlan(AccountId Acc, string Exe, IReadOnlyList<string> Args, Dictionary<string, string> Env, string Mode);

/// <summary>
/// Dựng và chạy tiến trình TK (skill an-toan-tien-trinh §2): exe chỉ dưới &lt;root&gt;\engines\, kiểm Authenticode trước
/// MỖI lần chạy, môi trường con gỡ ELECTRON*/VSCODE*/NODE_*/CHROME*, Telegram luôn -workdir dưới gốc, ghi od.pid atomic.
/// </summary>
public sealed class Launcher
{
    public const string DummyExeName = "NativeSpike.Dummy.exe";

    private readonly SpikeRoot _root;
    private readonly ZaloInstall _zalo;
    private readonly IProcessProbe _probe;
    private readonly SafeLog _log;

    public Launcher(SpikeRoot root, ZaloInstall zalo, IProcessProbe probe, SafeLog log)
    { _root = root; _zalo = zalo; _probe = probe; _log = log; }

    public bool HasTelegramEngine => File.Exists(_root.TelegramExe);
    public string DummyExe => Path.Combine(_root.DummyEngineDir, DummyExeName);

    public async Task<LaunchPlan> PlanAsync(AccountId acc, IProgress<double>? progress, CancellationToken ct)
    {
        var dir = _root.AccountDir(acc);
        switch (acc.Platform)
        {
            case NativePlatform.ZaloPc:
            {
                var exe = await _zalo.EnsureNoCapCopyAsync(progress, ct);   // kiểm chữ ký VNG cả nguồn lẫn bản sao
                if (!Authenticode.VerifyZalo(exe)) throw new InvalidOperationException("Chữ ký Zalo.exe không hợp lệ");
                var env = ChildEnvironment.BuildIsolated(ChildEnvironment.FromCurrent(), dir, _root.Root);
                return new LaunchPlan(acc, exe, Array.Empty<string>(), env, "nocap");
            }
            case NativePlatform.TelegramDesktop:
            {
                var exe = _root.TelegramExe;
                if (!File.Exists(exe)) throw new NoEngineException("Chưa có engine");
                if (!Authenticode.VerifyTelegram(exe)) throw new InvalidOperationException("Chữ ký Telegram.exe không phải Telegram FZ-LLC");
                var args = TelegramArgs.Build(dir, _root.Root);
                var env = ChildEnvironment.Stripped(ChildEnvironment.FromCurrent());
                return new LaunchPlan(acc, exe, args, env, "portable");
            }
            default:
            {
                var exe = DummyExe;
                if (!File.Exists(exe)) throw new NoEngineException("Chưa có app giả trong engines\\dummy");
                var env = ChildEnvironment.BuildIsolated(ChildEnvironment.FromCurrent(), dir, _root.Root);
                return new LaunchPlan(acc, exe, new[] { "--env-out", Path.Combine(dir, "dummy-env.txt") }, env, "dummy");
            }
        }
    }

    /// <summary>Chạy kế hoạch đã dựng. Kiểm an toàn lần cuối ngay trước Process.Start. Trả về tiến trình đã ghi od.pid.</summary>
    public VerifiedProcess Start(LaunchPlan plan)
    {
        var acc = plan.Acc;
        var dir = _root.AccountDir(acc);
        if (!SpikeRoot.IsUnder(plan.Exe, _root.EnginesDir)) throw new InvalidOperationException("Exe nằm ngoài engines");
        foreach (var k in plan.Env.Keys)
            if (ChildEnvironment.ShouldStrip(k)) throw new InvalidOperationException("Môi trường con còn biến cấm");
        if (acc.Platform == NativePlatform.TelegramDesktop && !TelegramArgs.IsSafe(plan.Args, _root.Root))
            throw new InvalidOperationException("Telegram thiếu -workdir dưới gốc");
        if (acc.Platform != NativePlatform.TelegramDesktop)
            foreach (var v in ChildEnvironment.ProfileVars)
                if (!plan.Env.TryGetValue(v, out var val) ||
                    !(SpikeRoot.IsUnder(val, dir) || string.Equals(Path.GetFullPath(val), dir, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException($"{v} không nằm dưới thư mục TK");
        if (acc.Platform != NativePlatform.TelegramDesktop)
        {
            if (!ChildEnvironment.HomePairIs(plan.Env, dir)) throw new InvalidOperationException("HOMEDRIVE+HOMEPATH không trỏ về thư mục TK");
            if (plan.Env.Keys.Any(k => k.StartsWith(ChildEnvironment.OneDrivePrefix, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Môi trường con còn biến OneDrive*");
        }

        Directory.CreateDirectory(dir);
        if (acc.Platform != NativePlatform.TelegramDesktop) ChildEnvironment.EnsureDirectories(dir);

        var psi = new ProcessStartInfo(plan.Exe)
        {
            WorkingDirectory = Path.GetDirectoryName(plan.Exe)!,
            UseShellExecute = false,
            CreateNoWindow = false,
        };
        foreach (var a in plan.Args) psi.ArgumentList.Add(a);
        psi.Environment.Clear();
        foreach (var kv in plan.Env) psi.Environment[kv.Key] = kv.Value;

        int pid;
        ProcessInfo? info;
        using (var p = Process.Start(psi) ?? throw new InvalidOperationException("Process.Start trả về null"))
        {
            pid = p.Id;
            // Đọc thời điểm tạo + exe TRÊN handle của chính Process.Start (không mở lại theo PID).
            info = WinProcessProbe.Read(p.Handle, pid);
        }
        if (info?.ExePath == null) throw new InvalidOperationException("Tiến trình thoát ngay khi khởi động");
        new PidRecord(pid, info.CreatedUtc, info.ExePath).WriteAtomic(_root.PidFile(acc));
        _log.Info(acc.Value, "LAUNCH", $"mode={plan.Mode} exe={Path.GetFileName(info.ExePath)} pid={pid} " +
            $"workdir_arg={(plan.Args.Contains("-workdir") ? "true" : "false")} noupdate={(plan.Args.Contains("-noupdate") ? "true" : "false")}");
        return new VerifiedProcess(pid, info.CreatedUtc, info.ExePath);
    }
}
