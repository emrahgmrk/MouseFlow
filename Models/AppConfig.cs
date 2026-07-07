namespace MouseFlow.Models;

public enum AppTheme { Dark, Light }

/// <summary>Diske (JSON) kaydedilen tüm uygulama durumu.</summary>
public sealed class AppConfig
{
    public List<Profile> Profiles { get; set; } = new();

    public AppTheme Theme { get; set; } = AppTheme.Dark;

    public bool StartWithWindows { get; set; }

    /// <summary>Genişletme/eylem motoru etkin mi (tepsi menüsünden duraklatılır).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Kısa/uzun basma ayrımı için eşik (ms).</summary>
    public int LongPressThresholdMs { get; set; } = 500;

    /// <summary>Ana pencere kapatılınca tepsiye küçül (true) veya çık (false).</summary>
    public bool MinimizeToTrayOnClose { get; set; } = true;

    public static AppConfig CreateDefault()
    {
        var config = new AppConfig();

        // Varsayılan (tüm uygulamalar) profil — güvenli, yalnızca yan
        // düğmeleri kullanır; sol/sağ/orta düğmeye dokunmaz.
        var genel = new Profile
        {
            Name = "Genel (Tüm Uygulamalar)",
            TargetProcess = "*",
            Mappings = new List<ButtonMapping>
            {
                new()
                {
                    Button = MouseButtonKind.XButton1,
                    ShortPress = new MappedAction { Type = ActionType.ClipboardCopy },
                    LongPress = new MappedAction { Type = ActionType.None },
                },
                new()
                {
                    Button = MouseButtonKind.XButton2,
                    ShortPress = new MappedAction { Type = ActionType.ClipboardPaste },
                    LongPress = new MappedAction { Type = ActionType.None },
                },
                new()
                {
                    Button = MouseButtonKind.Middle,
                    ShortPress = new MappedAction { Type = ActionType.None },
                    LongPress = new MappedAction { Type = ActionType.Screenshot },
                },
            },
        };

        // Örnek uygulamaya özel profil (tarayıcı) — devre dışı düğmelerle
        // gelir, kullanıcı düzenleyebilir.
        var tarayici = new Profile
        {
            Name = "Tarayıcı (Chrome)",
            TargetProcess = "chrome",
            Mappings = new List<ButtonMapping>
            {
                new()
                {
                    Button = MouseButtonKind.XButton1,
                    ShortPress = new MappedAction { Type = ActionType.SendKeys, Parameter = "Ctrl+Shift+T" },
                    LongPress = new MappedAction { Type = ActionType.None },
                },
            },
        };

        config.Profiles.Add(genel);
        config.Profiles.Add(tarayici);
        return config;
    }
}
