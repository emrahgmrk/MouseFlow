namespace MouseFlow.Models;

/// <summary>Bir eylem türü ve (gerekiyorsa) tek bir metin parametresi.</summary>
public sealed class MappedAction
{
    public ActionType Type { get; set; } = ActionType.None;

    /// <summary>
    /// SendKeys için tuş kombinasyonu ("Ctrl+C"), LaunchApp için hedef yol.
    /// Diğer türlerde kullanılmaz.
    /// </summary>
    public string Parameter { get; set; } = string.Empty;

    public bool IsEmpty => Type == ActionType.None;

    public MappedAction Clone() => new() { Type = Type, Parameter = Parameter };

    /// <summary>Kullanıcıya gösterilecek okunabilir açıklama.</summary>
    public string Describe()
    {
        return Type switch
        {
            ActionType.None => "— (atanmadı)",
            ActionType.SendKeys => string.IsNullOrWhiteSpace(Parameter)
                ? "Tuş gönder" : $"Tuş gönder: {Parameter}",
            ActionType.SendText => string.IsNullOrEmpty(Parameter)
                ? "Metin gönder" : $"Metin gönder: “{Preview(Parameter)}”",
            ActionType.LaunchApp => string.IsNullOrWhiteSpace(Parameter)
                ? "Uygulama başlat" : $"Başlat: {ShortenPath(Parameter)}",
            ActionType.ClipboardCopy => "Kopyala (Ctrl+C)",
            ActionType.ClipboardCut => "Kes (Ctrl+X)",
            ActionType.ClipboardPaste => "Yapıştır (Ctrl+V)",
            ActionType.Screenshot => "Ekran görüntüsü (Win+Shift+S)",
            ActionType.MediaPlayPause => "Medya: Oynat/Duraklat",
            ActionType.MediaNext => "Medya: Sonraki",
            ActionType.MediaPrevious => "Medya: Önceki",
            ActionType.MediaVolumeUp => "Ses: Artır",
            ActionType.MediaVolumeDown => "Ses: Azalt",
            ActionType.MediaMute => "Ses: Sessize al",
            ActionType.VirtualDesktopLeft => "Sanal masaüstü: Sol",
            ActionType.VirtualDesktopRight => "Sanal masaüstü: Sağ",
            _ => Type.ToString(),
        };
    }

    private static string ShortenPath(string path)
    {
        try
        {
            var name = System.IO.Path.GetFileName(path.Trim('"'));
            return string.IsNullOrEmpty(name) ? path : name;
        }
        catch
        {
            return path;
        }
    }

    /// <summary>Metni tek satırda ve en fazla ~40 karakter önizlemeye indirger.</summary>
    private static string Preview(string text)
    {
        var flat = text.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
        return flat.Length > 40 ? flat[..40] + "…" : flat;
    }
}
