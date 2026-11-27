using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using WebSpike.Core;

namespace WebSpike;

public partial class MainWindow : Window
{
    private readonly SpikeRoot _root;
    private readonly IsolationMode _mode;
    private readonly SafeLog _log;
    private readonly WebHostManager _host;
    private readonly DispatcherTimer _ramTimer;

    public MainWindow(
        SpikeRoot root,
        IsolationMode mode,
        IReadOnlyList<WebAccountInfo> accounts,
        SafeLog log,
        IReadOnlyList<string>? extraAuthHosts = null)
    {
        InitializeComponent();
        _root = root;
        _mode = mode;
        _log = log;

        Title = $"OmniDock WebSpike — chế độ {mode.ToCliName()}";
        ModeText.Text = $"Chế độ: {mode.ToCliName().ToUpperInvariant()}";

        _host = new WebHostManager(_root, _mode, _log, WebHostPanel, accounts, extraInternalDomains: extraAuthHosts);
        _host.SessionUpdated += OnSessionUpdated;

        AccountList.ItemsSource = _host.Sessions;
        if (_host.Sessions.Count > 0)
            AccountList.SelectedIndex = 0;

        // Đo RAM định kỳ mỗi 60 giây theo S0-SPEC §5.
        _ramTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
        _ramTimer.Tick += async (_, _) => await MeasureAndDisplayRamAsync();
        _ramTimer.Start();

        Closed += (_, _) =>
        {
            _ramTimer.Stop();
            _host.Dispose();
        };
    }

    private WebAccountSession? SelectedSession => AccountList.SelectedItem as WebAccountSession;

    private void OnSessionUpdated(WebAccountSession s)
    {
        if (ReferenceEquals(s, SelectedSession))
            RefreshSelectedToolbar();
    }

    private void OnAccountSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var s = SelectedSession;
        _host.SelectAccount(s?.Id);
        RefreshSelectedToolbar();
    }

    private void RefreshSelectedToolbar()
    {
        var s = SelectedSession;
        if (s == null)
        {
            SelectedAccountText.Text = "Chưa chọn tài khoản";
            BtnStart.IsEnabled = BtnStop.IsEnabled = BtnSuspend.IsEnabled = BtnResume.IsEnabled =
                BtnLowMem.IsEnabled = BtnReload.IsEnabled = BtnOpenDownload.IsEnabled = false;
            EmptyHintText.Visibility = Visibility.Visible;
            return;
        }

        SelectedAccountText.Text = $"{s.Id} [{s.StateLabel}]";
        // N8: khóa cả nút Bật và Tắt khi tài khoản đang ở trạng thái chuyển tiếp Starting/Stopping.
        bool isTransitioning = s.State is AccountRunState.Starting or AccountRunState.Stopping;
        BtnStart.IsEnabled = !isTransitioning && s.State is AccountRunState.Stopped or AccountRunState.Failed;
        BtnStop.IsEnabled = !isTransitioning && s.State is AccountRunState.Running or AccountRunState.Suspended or AccountRunState.Failed;
        BtnSuspend.IsEnabled = s.State == AccountRunState.Running;
        BtnResume.IsEnabled = s.State == AccountRunState.Suspended;
        BtnLowMem.IsEnabled = s.State == AccountRunState.Running;
        BtnLowMem.IsChecked = s.LowMemory;
        BtnReload.IsEnabled = s.State == AccountRunState.Running;
        BtnOpenDownload.IsEnabled = true;

        EmptyHintText.Visibility = s.State is AccountRunState.Running or AccountRunState.Starting
            ? Visibility.Collapsed
            : Visibility.Visible;
        EmptyHintText.Text = s.State == AccountRunState.Suspended
            ? $"Tài khoản {s.Id} đang ngủ. Bấm 'Thức' để tiếp tục."
            : $"Tài khoản {s.Id} đang ở trạng thái {s.StateLabel}. Bấm 'Bật' để mở.";
    }

    private async void OnStartAllClick(object sender, RoutedEventArgs e)
    {
        foreach (var s in _host.Sessions)
        {
            if (s.State is AccountRunState.Stopped or AccountRunState.Failed)
                await _host.StartAsync(s.Id);
        }
        RefreshSelectedToolbar();
    }

    private async void OnMeasureRamClick(object sender, RoutedEventArgs e) =>
        await MeasureAndDisplayRamAsync();

    private async Task MeasureAndDisplayRamAsync()
    {
        var totalMb = await _host.MeasureRamAsync();
        TotalRamText.Text = totalMb > 0 ? $"Tổng RAM: {totalMb:F0} MB" : "Tổng RAM: -";
    }

    private void OnOpenLogsClick(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(_root.LogsDir);
        try { Process.Start(new ProcessStartInfo(_root.LogsDir) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { _log.LogError(LogScope.App, ErrorAction.OpenLogs, LogValue.FromException(ex), ex.HResult); }
    }

    private void OnAutoLowMemChanged(object sender, RoutedEventArgs e) =>
        _host.AutoLowMemoryWhenHidden = AutoLowMemCheck.IsChecked == true;

    private async void OnStartClick(object sender, RoutedEventArgs e)
    {
        if (SelectedSession is { } s)
            await _host.StartAsync(s.Id);
        RefreshSelectedToolbar();
    }

    private void OnStopClick(object sender, RoutedEventArgs e)
    {
        if (SelectedSession is { } s)
            _host.Stop(s.Id);
        RefreshSelectedToolbar();
    }

    private async void OnSuspendClick(object sender, RoutedEventArgs e)
    {
        if (SelectedSession is { } s)
            await _host.SuspendAsync(s.Id);
        RefreshSelectedToolbar();
    }

    private void OnResumeClick(object sender, RoutedEventArgs e)
    {
        if (SelectedSession is { } s)
            _host.Resume(s.Id);
        RefreshSelectedToolbar();
    }

    private void OnLowMemToggleClick(object sender, RoutedEventArgs e)
    {
        if (SelectedSession is { } s)
            _host.SetLowMemory(s.Id, BtnLowMem.IsChecked == true);
        RefreshSelectedToolbar();
    }

    private void OnReloadClick(object sender, RoutedEventArgs e)
    {
        if (SelectedSession is { } s)
            _host.Reload(s.Id);
    }

    private void OnOpenDownloadClick(object sender, RoutedEventArgs e)
    {
        if (SelectedSession is { } s)
            _host.OpenDownloadFolder(s.Id);
    }
}
