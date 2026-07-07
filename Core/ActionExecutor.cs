using System.Diagnostics;
using MouseFlow.Models;
using static MouseFlow.Core.NativeMethods;

namespace MouseFlow.Core;

/// <summary>
/// Eşlenmiş eylemleri gerçekleştirir. Tuşlar SendInput ile enjekte edilir;
/// uygulama başlatma Process.Start ile yapılır. Tüm çağrılar kanca iş
/// parçacığından ayrı bir işçi iş parçacığında yürütülür.
/// </summary>
public sealed class ActionExecutor
{
    // Bizim enjekte ettiğimiz girdileri (gerekirse) tanımak için imza.
    private static readonly UIntPtr InjectSignature = new(0x4D_46_4C_57); // "MFLW"

    private static readonly Dictionary<ActionType, ushort> MediaKeys = new()
    {
        [ActionType.MediaPlayPause] = 0xB3,
        [ActionType.MediaNext] = 0xB0,
        [ActionType.MediaPrevious] = 0xB1,
        [ActionType.MediaVolumeUp] = 0xAF,
        [ActionType.MediaVolumeDown] = 0xAE,
        [ActionType.MediaMute] = 0xAD,
    };

    /// <summary>Bir eylemi çalıştırır. İstisnalar yakalanır (sessiz).</summary>
    public void Execute(MappedAction action)
    {
        if (action.IsEmpty)
            return;

        try
        {
            switch (action.Type)
            {
                case ActionType.SendKeys:
                    SendGesture(action.Parameter);
                    break;

                case ActionType.SendText:
                    SendUnicodeText(action.Parameter);
                    break;

                case ActionType.LaunchApp:
                    LaunchApp(action.Parameter);
                    break;

                case ActionType.ClipboardCopy:
                    SendGesture("Ctrl+C");
                    break;
                case ActionType.ClipboardCut:
                    SendGesture("Ctrl+X");
                    break;
                case ActionType.ClipboardPaste:
                    SendGesture("Ctrl+V");
                    break;

                case ActionType.Screenshot:
                    SendGesture("Win+Shift+S");
                    break;

                case ActionType.VirtualDesktopLeft:
                    SendGesture("Win+Ctrl+Left");
                    break;
                case ActionType.VirtualDesktopRight:
                    SendGesture("Win+Ctrl+Right");
                    break;

                case ActionType.MediaPlayPause:
                case ActionType.MediaNext:
                case ActionType.MediaPrevious:
                case ActionType.MediaVolumeUp:
                case ActionType.MediaVolumeDown:
                case ActionType.MediaMute:
                    SendSingleKey(MediaKeys[action.Type], extended: true);
                    break;
            }
        }
        catch
        {
            // Tek bir başarısız eylem uygulamayı düşürmemeli.
        }
    }

    // --------------------------------------------------------- tuş gönderme
    public static bool IsValidGesture(string gesture) => KeyGesture.Parse(gesture) != null;

    private void SendGesture(string gesture)
    {
        var g = KeyGesture.Parse(gesture);
        if (g == null)
            return;

        var inputs = new List<INPUT>(g.Modifiers.Count * 2 + 2);

        // Değiştiricileri bas
        foreach (var mod in g.Modifiers)
            inputs.Add(KeyDown(mod, IsExtended(mod)));

        // Ana tuş bas-bırak
        if (g.HasMainKey)
        {
            inputs.Add(KeyDown(g.MainKey, g.MainKeyExtended));
            inputs.Add(KeyUp(g.MainKey, g.MainKeyExtended));
        }

        // Değiştiricileri ters sırada bırak
        for (int i = g.Modifiers.Count - 1; i >= 0; i--)
            inputs.Add(KeyUp(g.Modifiers[i], IsExtended(g.Modifiers[i])));

        SendBatch(inputs);
    }

    private void SendSingleKey(ushort vk, bool extended)
    {
        SendBatch(new List<INPUT> { KeyDown(vk, extended), KeyUp(vk, extended) });
    }

    /// <summary>
    /// Düz metni karakter karakter enjekte eder. KEYEVENTF_UNICODE kullanıldığı
    /// için klavye düzeninden bağımsızdır ve Türkçe karakterler (ş, ğ, ı, İ,
    /// ö, ü, ç) bozulmadan gider. Satır sonları Enter tuşuna çevrilir.
    /// </summary>
    private void SendUnicodeText(string text)
    {
        SendBatch(BuildTextInputs(text));
    }

    private static List<INPUT> BuildTextInputs(string text)
    {
        var inputs = new List<INPUT>();
        if (string.IsNullOrEmpty(text))
            return inputs;

        var s = text.Replace("\r\n", "\n");
        for (int idx = 0; idx < s.Length; idx++)
        {
            char c = s[idx];
            if (c == '\n')
            {
                // Enter — Unicode U+000A çoğu uygulamada satır sonu üretmez.
                inputs.Add(KeyDown(0x0D, false)); // VK_RETURN
                inputs.Add(KeyUp(0x0D, false));
            }
            else if (c == '\r')
            {
                // yoksay (normalize edildi)
            }
            else if (char.IsHighSurrogate(c) && idx + 1 < s.Length
                     && char.IsLowSurrogate(s[idx + 1]))
            {
                // BMP dışı karakter (emoji, nadir CJK): iki kod birimi, hedef
                // uygulamanın çifti birleştirebilmesi için BİTİŞİK gönderilmeli.
                // Doğru sıra: down(yüksek), down(düşük), up(yüksek), up(düşük).
                char low = s[idx + 1];
                inputs.Add(UnicodeKey(c, up: false));
                inputs.Add(UnicodeKey(low, up: false));
                inputs.Add(UnicodeKey(c, up: true));
                inputs.Add(UnicodeKey(low, up: true));
                idx++; // düşük surrogate tüketildi
            }
            else
            {
                inputs.Add(UnicodeKey(c, up: false));
                inputs.Add(UnicodeKey(c, up: true));
            }
        }
        return inputs;
    }

    private static INPUT UnicodeKey(char codeUnit, bool up)
    {
        uint flags = KEYEVENTF_UNICODE;
        if (up) flags |= KEYEVENTF_KEYUP;
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            u = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = 0,           // UNICODE modunda sanal tuş 0 olmalı
                    wScan = codeUnit,  // UTF-16 kod birimi (yüzey çiftleri de çalışır)
                    dwFlags = flags,
                    time = 0,
                    dwExtraInfo = InjectSignature,
                },
            },
        };
    }

    private static bool IsExtended(ushort vk) => vk == KeyGesture.VK_LWIN;

    private static void SendBatch(List<INPUT> inputs)
    {
        if (inputs.Count == 0)
            return;
        var arr = inputs.ToArray();
        SendInput((uint)arr.Length, arr, System.Runtime.InteropServices.Marshal.SizeOf<INPUT>());
    }

    private static INPUT KeyDown(ushort vk, bool extended) => MakeKey(vk, extended, up: false);
    private static INPUT KeyUp(ushort vk, bool extended) => MakeKey(vk, extended, up: true);

    /// <summary>
    /// Yalnızca kendi kendine test için: verilen tuşu bas-bırak gönderir ve
    /// SendInput'un işlediği olay sayısını döndürür (INPUT yapısının doğru
    /// eşlendiğini doğrular). 2 dönmesi beklenir.
    /// </summary>
    internal static uint SendRawKeyForTest(ushort vk)
    {
        var arr = new[] { KeyDown(vk, false), KeyUp(vk, false) };
        return SendInput((uint)arr.Length, arr,
            System.Runtime.InteropServices.Marshal.SizeOf<INPUT>());
    }

    /// <summary>
    /// Yalnızca kendi kendine test için: metin için üretilecek INPUT olay
    /// sayısını döndürür (gerçek enjeksiyon YAPMAZ; yan etki olmadan satır
    /// sonu/karakter mantığını doğrular).
    /// </summary>
    internal static int BuildTextInputCountForTest(string text) => BuildTextInputs(text).Count;

    private static INPUT MakeKey(ushort vk, bool extended, bool up)
    {
        uint flags = 0;
        if (extended) flags |= KEYEVENTF_EXTENDEDKEY;
        if (up) flags |= KEYEVENTF_KEYUP;

        return new INPUT
        {
            type = INPUT_KEYBOARD,
            u = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = vk,
                    wScan = 0,
                    dwFlags = flags,
                    time = 0,
                    dwExtraInfo = InjectSignature,
                },
            },
        };
    }

    // ----------------------------------------------------- uygulama başlatma
    private static void LaunchApp(string parameter)
    {
        if (string.IsNullOrWhiteSpace(parameter))
            return;

        string fileName;
        string arguments = string.Empty;

        var trimmed = parameter.Trim();
        if (trimmed.StartsWith('"'))
        {
            int end = trimmed.IndexOf('"', 1);
            if (end > 0)
            {
                fileName = trimmed.Substring(1, end - 1);
                arguments = trimmed[(end + 1)..].Trim();
            }
            else
            {
                fileName = trimmed.Trim('"');
            }
        }
        else
        {
            fileName = trimmed;
        }

        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = true, // yol, URL veya belge açabilsin
        };
        Process.Start(psi);
    }
}
