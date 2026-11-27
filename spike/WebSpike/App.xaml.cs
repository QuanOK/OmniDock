using System.IO;
using System.Windows;
using WebSpike.Core;

namespace WebSpike;

public partial class App : Application
{
    public static IsolationMode ParseMode(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].Equals("--mode", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                return args[i + 1].Equals("profile", StringComparison.OrdinalIgnoreCase)
                    ? IsolationMode.Profile
                    : IsolationMode.Udf;

            if (args[i].StartsWith("--mode=", StringComparison.OrdinalIgnoreCase))
            {
                var val = args[i]["--mode=".Length..];
                return val.Equals("profile", StringComparison.OrdinalIgnoreCase)
                    ? IsolationMode.Profile
                    : IsolationMode.Udf;
            }
        }
        return IsolationMode.Udf;
    }

    public static bool HasFlag(string[] args, string flag) =>
        args.Any(a => a.Equals(flag, StringComparison.OrdinalIgnoreCase));

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var mode = ParseMode(e.Args);
        var isSelftest = HasFlag(e.Args, "--selftest");

        if (isSelftest)
        {
            // Selftest LUÔN dùng thư mục tạm: nếu OMNIDOCK_SPIKE_ROOT chưa đặt thì tự tạo gốc tạm mới.
            var envRoot = Environment.GetEnvironmentVariable(SpikeRoot.EnvVarName);
            var tempRoot = !string.IsNullOrWhiteSpace(envRoot)
                ? envRoot
                : Path.Combine(Path.GetTempPath(), $"OmniDock-WebSpike-Selftest-{mode.ToCliName()}-{Guid.NewGuid():N}");

            var spikeRoot = new SpikeRoot(tempRoot);
            var runner = new SelftestRunner(spikeRoot, mode);
            _ = runner.RunAndShutdownAsync();
            return;
        }

        var root = new SpikeRoot();
        var log = new SafeLog(root);
        log.LogApp("start", mode.ToCliName());

        var accounts = AccountCatalog.LoadOrCreate(root);
        var window = new MainWindow(root, mode, accounts, log);
        MainWindow = window;
        window.Closed += (_, _) =>
        {
            log.LogApp("exit", mode.ToCliName());
            Shutdown(0);
        };
        window.Show();
    }
}
