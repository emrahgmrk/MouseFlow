namespace MouseFlow.Models;

/// <summary>Yeniden eşlenebilen fare düğmeleri. Orta düğme = tekerlek tıklaması.</summary>
public enum MouseButtonKind
{
    Left,
    Right,
    Middle,
    XButton1, // 4. düğme (geri)
    XButton2, // 5. düğme (ileri)
}

/// <summary>Basma süresine göre eylem ayrımı.</summary>
public enum PressKind
{
    Short, // kısa basma (eşik altında bırakma)
    Long,  // uzun basma (eşik üstü, varsayılan 500 ms)
}

/// <summary>Bir düğmeye atanabilecek eylem türleri.</summary>
public enum ActionType
{
    None,

    /// <summary>Tuş kombinasyonu gönder. Parametre: "Ctrl+Shift+T" gibi.</summary>
    SendKeys,

    /// <summary>Düz metin yaz. Parametre: yazılacak metin (ör. "001").</summary>
    SendText,

    /// <summary>Uygulama/dosya başlat. Parametre: yürütülebilir yolu (+ argümanlar).</summary>
    LaunchApp,

    ClipboardCopy,
    ClipboardCut,
    ClipboardPaste,

    Screenshot, // Win+Shift+S (alıntı aracı)

    MediaPlayPause,
    MediaNext,
    MediaPrevious,
    MediaVolumeUp,
    MediaVolumeDown,
    MediaMute,

    VirtualDesktopLeft,  // Win+Ctrl+Sol
    VirtualDesktopRight, // Win+Ctrl+Sağ
}
