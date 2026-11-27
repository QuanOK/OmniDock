using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace NativeSpike.Dummy;

/// <summary>
/// App giả: cửa sổ tiêu đề "(2) Dummy". Với <c>--env-out &lt;tệp&gt;</c>: ghi TÊN các biến môi trường nó thấy (không ghi giá trị),
/// cộng giá trị của 5 biến hồ sơ (đường dẫn dưới gốc tạm) — CHỈ khi tệp nằm dưới USERPROFILE của chính nó (tức là
/// môi trường đã được cô lập), để không bao giờ ghi vào hồ sơ thật.
/// Lệnh qua thông điệp đăng ký "OmniDock.NativeSpike.Dummy.Cmd": wParam 1 = FlashWindowEx, 2 = đổi tiêu đề.
/// </summary>
public static class Program
{
    public const string CmdMessage = "OmniDock.NativeSpike.Dummy.Cmd";
    public const string SecretTitle = "(5) Dummy Secretxyz Nguyễn Văn";

    [STAThread]
    public static int Main(string[] args)
    {
        string? envOut = null;
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "--env-out") envOut = args[i + 1];
        if (envOut != null) WriteEnv(envOut);

        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        var w = new Window
        {
            Title = "(2) Dummy",
            Width = 800, Height = 600,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = 120, Top = 120,
            Content = new TextBlock { Text = "NativeSpike Dummy", Margin = new Thickness(24), FontSize = 20 },
        };
        uint cmd = RegisterWindowMessage(CmdMessage);
        bool ignoreClose = false;
        w.Closing += (_, e) => { if (ignoreClose) e.Cancel = true; };
        w.SourceInitialized += (_, _) =>
        {
            var src = HwndSource.FromHwnd(new WindowInteropHelper(w).Handle);
            src.AddHook((IntPtr hwnd, int msg, IntPtr wp, IntPtr lp, ref bool handled) =>
            {
                if ((uint)msg == cmd)
                {
                    handled = true;
                    switch (wp.ToInt32())
                    {
                        case 1:
                            var fi = new FLASHWINFO { cbSize = (uint)Marshal.SizeOf<FLASHWINFO>(), hwnd = hwnd, dwFlags = 3 /*FLASHW_ALL*/, uCount = 3, dwTimeout = 0 };
                            FlashWindowEx(ref fi);
                            break;
                        case 2:
                            w.Title = SecretTitle;
                            break;
                        case 3:
                            ignoreClose = true;   // giả app "thu xuống khay": phớt lờ WM_CLOSE → selftest phải Ép tắt
                            break;
                    }
                }
                return IntPtr.Zero;
            });
        };
        return app.Run(w);
    }

    private static void WriteEnv(string file)
    {
        try
        {
            var profile = Environment.GetEnvironmentVariable("USERPROFILE");
            if (string.IsNullOrEmpty(profile)) return;
            var full = Path.GetFullPath(file);
            var root = Path.GetFullPath(profile).TrimEnd('\\') + "\\";
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return;   // môi trường chưa cô lập → không ghi
            var sb = new StringBuilder();
            var names = Environment.GetEnvironmentVariables().Keys.Cast<string>().OrderBy(n => n, StringComparer.OrdinalIgnoreCase);
            foreach (var n in names) sb.AppendLine("NAME " + n);
            foreach (var v in new[] { "USERPROFILE", "APPDATA", "LOCALAPPDATA", "TEMP", "TMP", "HOME", "HOMEDRIVE", "HOMEPATH" })
                sb.AppendLine($"VALUE {v}={Environment.GetEnvironmentVariable(v)}");
            File.WriteAllText(full, sb.ToString(), new UTF8Encoding(false));
        }
        catch { /* app giả: bỏ qua */ }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FLASHWINFO { public uint cbSize; public IntPtr hwnd; public uint dwFlags; public uint uCount; public uint dwTimeout; }

    [DllImport("user32.dll")] private static extern bool FlashWindowEx(ref FLASHWINFO fi);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string name);
}
