using MouseFlow.Models;

namespace MouseFlow.UI;

/// <summary>Sağ paneldeki bir düğme kartını besleyen basit görünüm modeli.</summary>
public sealed class ButtonRowVm
{
    public MouseButtonKind Button { get; init; }
    public string ButtonLabel { get; init; } = "";
    public string ShortText { get; init; } = "";
    public string LongText { get; init; } = "";
    public string Glyph { get; init; } = "";
}
