using Microsoft.Win32;

namespace MouseFlow.Services;

/// <summary>
/// Windows başlangıcında otomatik başlatma (HKCU Run anahtarı).
/// Yönetici izni gerektirmez; yalnızca oturum açan kullanıcı için.
/// </summary>
public static class AutostartService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "MouseFlow";

    private static string ExecutablePath =>
        Environment.ProcessPath ?? System.Diagnostics.Process.GetCurrentProcess().MainModule!.FileName;

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: false);
            var value = key?.GetValue(ValueName) as string;
            return !string.IsNullOrEmpty(value);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Otomatik başlatmayı açar/kapatır. Başarı durumunu döndürür.</summary>
    public static bool SetEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
            if (key == null)
                return false;

            if (enabled)
                // --tray: Windows açılışında pencere göstermeden tepside başla.
                key.SetValue(ValueName, $"\"{ExecutablePath}\" --tray");
            else if (key.GetValue(ValueName) != null)
                key.DeleteValue(ValueName, throwOnMissingValue: false);

            return true;
        }
        catch
        {
            return false;
        }
    }
}
