using System.Windows;
using Microsoft.Web.WebView2.Wpf;

namespace WebSpike;

/// <summary>Cửa sổ WPF con cho NewWindowRequested cùng nền tảng/đăng nhập (dùng chung environment/profile của TK).</summary>
public partial class PopupWindow : Window
{
    public WebView2 WebView => WebViewControl;

    public PopupWindow(string accountId, string hostOnly, bool hiddenCatcher = false)
    {
        InitializeComponent();
        Title = $"[{accountId}] {hostOnly}";

        if (hiddenCatcher)
        {
            ShowInTaskbar = false;
            ShowActivated = false;
            Opacity = 0;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = -32000;
            Top = -32000;
        }

        Closed += (_, _) =>
        {
            try { WebViewControl.Dispose(); } catch { /* bỏ qua */ }
        };
    }

    /// <summary>Chuyển cửa sổ bắt popup ẩn thành cửa sổ con hiển thị bình thường khi điều hướng đầu tiên thuộc host cho phép.</summary>
    public void PromoteToVisible(string accountId, string hostOnly)
    {
        Title = $"[{accountId}] {hostOnly}";
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Left + Math.Max(0, (workArea.Width - Width) / 2);
        Top = workArea.Top + Math.Max(0, (workArea.Height - Height) / 2);
        ShowInTaskbar = true;
        Opacity = 1;
        Activate();
    }
}
