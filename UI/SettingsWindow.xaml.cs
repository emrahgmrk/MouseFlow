using System.Windows;
using MouseFlow.Models;
using MouseFlow.Services;

namespace MouseFlow.UI;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();

        ThemeBox.ItemsSource = new[] { "Koyu", "Açık" };
        ThemeBox.SelectedIndex = App.Config.Theme == AppTheme.Dark ? 0 : 1;

        AutostartToggle.IsChecked = App.Config.StartWithWindows;
        MinimizeToggle.IsChecked = App.Config.MinimizeToTrayOnClose;
        ThresholdSlider.Value = App.Config.LongPressThresholdMs;
        ThresholdLabel.Text = $"{App.Config.LongPressThresholdMs} ms";

        SourceInitialized += (_, _) => ThemeManager.ApplyTitleBar(this);
    }

    private void ThresholdSlider_ValueChanged(object sender,
        RoutedPropertyChangedEventArgs<double> e)
    {
        if (ThresholdLabel != null)
            ThresholdLabel.Text = $"{(int)e.NewValue} ms";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var theme = ThemeBox.SelectedIndex == 1 ? AppTheme.Light : AppTheme.Dark;
        bool autostart = AutostartToggle.IsChecked == true;

        // Otomatik başlatmayı önce uygula; başarısızsa kullanıcıyı uyar ama
        // diğer ayarları yine kaydet.
        if (autostart != App.Config.StartWithWindows)
        {
            if (!AutostartService.SetEnabled(autostart))
            {
                MessageBox.Show(this,
                    "Otomatik başlatma ayarlanamadı (kayıt defterine erişilemedi). "
                    + "Diğer ayarlar yine de kaydedilecek.",
                    "MouseFlow", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        App.Config.Theme = theme;
        App.Config.StartWithWindows = autostart;
        App.Config.MinimizeToTrayOnClose = MinimizeToggle.IsChecked == true;
        App.Config.LongPressThresholdMs = (int)ThresholdSlider.Value;

        ThemeManager.Apply(theme);
        App.Settings.Save(App.Config);
        App.Engine.ApplyConfig(App.Config);

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
