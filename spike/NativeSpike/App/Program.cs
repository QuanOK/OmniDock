using System.Windows;
using NativeSpike.Core;

namespace NativeSpike.App;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // An toàn kép: gỡ ELECTRON*/VSCODE*/NODE_*/CHROME* khỏi môi trường của chính NativeSpike.
        foreach (System.Collections.DictionaryEntry e in Environment.GetEnvironmentVariables())
            if (ChildEnvironment.ShouldStrip((string)e.Key)) Environment.SetEnvironmentVariable((string)e.Key, null);

        bool selftest = args.Contains("--selftest");
        if (args.Contains("--no-toolwindow")) SpikeController.UseToolWindow = false;
        string? smoke = null;
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "--smoke") smoke = args[i + 1];

        IEnumerable<AccountId> accounts = AccountId.NativeAccounts;
        string? selftestRoot = null;
        if (selftest)
        {
            selftestRoot = Path.Combine(Path.GetTempPath(), $"omnidock-native-selftest-{DateTime.Now:yyyyMMdd-HHmmss}-{Environment.ProcessId}");
            Directory.CreateDirectory(selftestRoot);
            Environment.SetEnvironmentVariable(SpikeRoot.EnvVar, selftestRoot);
            accounts = new[] { AccountId.Parse("dummy-1") };
        }

        var root = SpikeRoot.FromEnvironment();
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var w = new MainWindow(root, accounts);
        if (selftest) { w.Title += " — selftest"; w.Driver = mw => SelfTest.RunAsync(mw, selftestRoot!); }
        else if (smoke != null)
        {
            var list = smoke.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(AccountId.Parse).ToList();
            if (list.Any(a => a.Platform == NativePlatform.Dummy)) throw new ArgumentException("--smoke chỉ cho zalopc/tgdesk");
            w.Title += " — smoke";
            w.Driver = mw => Smoke.RunAsync(mw, list);
        }
        else w.Closed += (_, _) => app.Shutdown(0);
        w.Show();
        return app.Run();
    }
}
