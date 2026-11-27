using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using NativeSpike.Core;
using static NativeSpike.Win32.Native;

namespace NativeSpike.App;

public partial class MainWindow : Window
{
    public SpikeController Controller { get; }
    private uint _shellMsg;
    private bool _shellHooked;

    /// <summary>Gọi sau khi cửa sổ đã hiện và controller đã chạy (selftest/smoke).</summary>
    public Func<MainWindow, Task>? Driver { get; set; }

    public MainWindow(SpikeRoot root, IEnumerable<AccountId> accounts)
    {
        InitializeComponent();
        Controller = new SpikeController(root, accounts, this, GluePanel);
        AccountList.ItemsSource = Controller.Slots;
        RootText.Text = "Gốc: " + root.Root;
        Controller.Log.LineWritten += line => Dispatcher.BeginInvoke(() => LastLine.Text = line);
        SourceInitialized += OnSourceInitialized;
        Loaded += async (_, _) =>
        {
            Controller.Start();
            if (Controller.Slots.Count > 0) AccountList.SelectedIndex = 0;
            if (Driver != null) await Driver(this);
        };
        LocationChanged += (_, _) => Controller.SyncSelected(false);
        SizeChanged += (_, _) => Controller.SyncSelected(false);
        StateChanged += (_, _) => Controller.HostStateChanged();
        Closed += (_, _) =>
        {
            if (_shellHooked) DeregisterShellHookWindow(new WindowInteropHelper(this).Handle);
            Controller.Dispose();
        };
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var h = new WindowInteropHelper(this).Handle;
        _shellMsg = RegisterWindowMessage("SHELLHOOK");
        _shellHooked = RegisterShellHookWindow(h);
        HwndSource.FromHwnd(h).AddHook(WndProc);
    }

    public bool ShellHooked => _shellHooked;

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (_shellMsg != 0 && (uint)msg == _shellMsg)
        {
            try { Controller.OnShellHook(wParam.ToInt32(), lParam); } catch { }
        }
        return IntPtr.Zero;
    }

    private AccountSlot? Sel => AccountList.SelectedItem as AccountSlot;

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e) => Controller.SetSelected(Sel);

    private async void OnStart(object sender, RoutedEventArgs e) { if (Sel is { } s) await Controller.StartAsync(s); }
    private async void OnClose(object sender, RoutedEventArgs e) { if (Sel is { } s) await Controller.CloseGracefulAsync(s); }

    private async void OnForce(object sender, RoutedEventArgs e)
    {
        if (Sel is not { } s) return;
        var ok = MessageBox.Show(this, $"Ép tắt {s.Acc.Value}? (chỉ các PID đã chốt của TK này)", "Ép tắt",
            MessageBoxButton.OKCancel, MessageBoxImage.Warning);
        if (ok == MessageBoxResult.OK) await Controller.ForceKillAsync(s);
    }

    private void OnToggleGlue(object sender, RoutedEventArgs e) { if (Sel is { } s) Controller.ToggleGlue(s); }
    private void OnOpenFolder(object sender, RoutedEventArgs e) { if (Sel is { } s) Controller.OpenFolder(s); }
    private void OnMeasureOne(object sender, RoutedEventArgs e) { if (Sel is { } s) Controller.Measure(s, "button"); }
    private void OnMeasure(object sender, RoutedEventArgs e) => Controller.MeasureAll("button");
    private void OnOpenLogs(object sender, RoutedEventArgs e) => Controller.OpenLogs();

    public void Select(AccountSlot s) => AccountList.SelectedItem = s;
}
