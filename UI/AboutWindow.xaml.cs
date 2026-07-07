using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;
using MouseFlow.Models;

namespace MouseFlow.UI;

public partial class AboutWindow : Window
{
    private const string SiteUrl = "https://v9soft.com";

    public AboutWindow()
    {
        InitializeComponent();
        var version = typeof(App).Assembly.GetName().Version;
        VersionText.Text = $"Sürüm {version?.ToString(3) ?? "1.0.0"}  ·  V9Soft";
        SourceInitialized += (_, _) => ThemeManager.ApplyTitleBar(this);
    }

    private void OpenSite()
    {
        try
        {
            Process.Start(new ProcessStartInfo(SiteUrl) { UseShellExecute = true });
        }
        catch
        {
            // tarayıcı açılamazsa sessiz geç
        }
    }

    private void Logo_Click(object sender, RoutedEventArgs e) => OpenSite();

    private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        OpenSite();
        e.Handled = true;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
