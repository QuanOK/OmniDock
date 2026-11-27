using System.Windows;
using Microsoft.Web.WebView2.Wpf;

namespace WebSpike;

/// <summary>Cửa sổ WPF con cho NewWindowRequested cùng nền tảng/đăng nhập (dùng chung environment/profile của TK).</summary>
public partial class PopupWindow : Window
{
    public WebView2 WebView => WebViewControl;

    public PopupWindow(string accountId, string hostOnly)
    {
        InitializeComponent();
        Title = $"[{accountId}] {hostOnly}";
        Closed += (_, _) =>
        {
            try { WebViewControl.Dispose(); } catch { /* bỏ qua */ }
        };
    }
}
