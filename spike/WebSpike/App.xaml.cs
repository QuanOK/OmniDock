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
            // N7: Selftest LUÔN tạo thư mục con mới selftest-<guid> (dưới OMNIDOCK_SPIKE_ROOT nếu có đặt, hoặc dưới %TEMP%).
            SpikeRoot spikeRoot;
            try
            {
                var envRoot = Environment.GetEnvironmentVariable(SpikeRoot.EnvVarName);
                spikeRoot = SpikeRoot.CreateUniqueSelftestRoot(envRoot);
            }
            catch
            {
                Shutdown(1);
                return;
            }

            var runner = new SelftestRunner(spikeRoot, mode);
            _ = runner.RunAndShutdownAsync();
            return;
        }

        var root = new SpikeRoot();
        var log = new SafeLog(root);
        log.LogApp(AppLogAction.Start, mode);

        var config = AccountCatalog.LoadConfigOrCreate(root);
        var window = new MainWindow(root, mode, config.Accounts, log, config.ExtraAuthHosts);
        MainWindow = window;
        window.Closed += (_, _) =>
        {
            log.LogApp(AppLogAction.Exit, mode);
            Shutdown(0);
        };
        window.Show();
    }
}
