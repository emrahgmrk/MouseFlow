namespace MouseFlow.Models;

/// <summary>Tek bir fare düğmesi için kısa/uzun basma eylemleri.</summary>
public sealed class ButtonMapping
{
    public MouseButtonKind Button { get; set; }

    public MappedAction ShortPress { get; set; } = new();
    public MappedAction LongPress { get; set; } = new();

    /// <summary>
    /// Bu düğme için herhangi bir eylem tanımlı mı? Değilse hook düğmeyi
    /// hiç yakalamaz (fiziksel tıklama normal çalışır).
    /// </summary>
    public bool HasAnyAction => !ShortPress.IsEmpty || !LongPress.IsEmpty;

    public ButtonMapping Clone() => new()
    {
        Button = Button,
        ShortPress = ShortPress.Clone(),
        LongPress = LongPress.Clone(),
    };

    public static string ButtonLabel(MouseButtonKind button) => button switch
    {
        MouseButtonKind.Left => "Sol düğme",
        MouseButtonKind.Right => "Sağ düğme",
        MouseButtonKind.Middle => "Orta düğme / Tekerlek",
        MouseButtonKind.XButton1 => "4. düğme (Geri)",
        MouseButtonKind.XButton2 => "5. düğme (İleri)",
        _ => button.ToString(),
    };
}
