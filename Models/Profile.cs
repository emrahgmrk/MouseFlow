namespace MouseFlow.Models;

/// <summary>
/// Bir uygulamaya (veya varsayılan olarak tümüne) ait düğme haritası.
/// </summary>
public sealed class Profile
{
    public string Name { get; set; } = "Yeni Profil";

    /// <summary>
    /// Eşleşeceği süreç adı (uzantısız, ör. "chrome"). "*" veya boş ise
    /// bu profil varsayılandır ve başka profil eşleşmediğinde kullanılır.
    /// </summary>
    public string TargetProcess { get; set; } = "*";

    public List<ButtonMapping> Mappings { get; set; } = new();

    public bool IsDefault => string.IsNullOrWhiteSpace(TargetProcess)
                             || TargetProcess.Trim() == "*";

    /// <summary>Bu düğme için haritayı döndürür; yoksa null.</summary>
    public ButtonMapping? FindMapping(MouseButtonKind button)
    {
        foreach (var m in Mappings)
            if (m.Button == button)
                return m;
        return null;
    }

    public Profile Clone() => new()
    {
        Name = Name,
        TargetProcess = TargetProcess,
        Mappings = Mappings.Select(m => m.Clone()).ToList(),
    };
}
