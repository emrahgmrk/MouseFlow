using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using MouseFlow.Models;

namespace MouseFlow.UI;

/// <summary>
/// Çalışma anında koyu/açık tema değişimi ve pencere başlık çubuğunun
/// koyu moda alınması (Win11 DWM özniteliği).
/// </summary>
public static class ThemeManager
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr,
        ref int attrValue, int attrSize);

    public static AppTheme Current { get; private set; } = AppTheme.Dark;

    public static void Apply(AppTheme theme)
    {
        Current = theme;
        var source = theme == AppTheme.Dark
            ? "/MouseFlow;component/UI/Theme/DarkTheme.xaml"
            : "/MouseFlow;component/UI/Theme/LightTheme.xaml";

        var dict = new ResourceDictionary
        {
            Source = new Uri(source, UriKind.Relative),
        };

        // İlk birleştirilmiş sözlük tema sözlüğüdür (App.xaml'daki sıra).
        Application.Current.Resources.MergedDictionaries[0] = dict;

        // Açık pencerelerin başlık çubuğunu güncelle.
        foreach (Window w in Application.Current.Windows)
            ApplyTitleBar(w);
    }

    /// <summary>Pencere başlık çubuğunu aktif temaya göre koyu/açık yapar.</summary>
    public static void ApplyTitleBar(Window window)
    {
        try
        {
            var helper = new WindowInteropHelper(window);
            IntPtr hwnd = helper.Handle;
            if (hwnd == IntPtr.Zero)
                return; // pencere henüz oluşturulmadı; SourceInitialized sonrası çağrılmalı
            int useDark = Current == AppTheme.Dark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));
        }
        catch
        {
            // DWM özniteliği desteklenmiyorsa yok say (eski Windows).
        }
    }
}
