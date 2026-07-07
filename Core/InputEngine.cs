using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using MouseFlow.Models;
using MouseFlow.Services;
using static MouseFlow.Core.NativeMethods;

namespace MouseFlow.Core;

/// <summary>
/// Fare yeniden eşleme motoru. Adanmış bir iş parçacığında alçak seviyeli
/// fare kancası (WH_MOUSE_LL) ve aktif pencere olay kancasını kurar, kendi
/// mesaj döngüsünü çalıştırır. Kanca geri çağrısı yalnızca hızlı kararı
/// verip eylemi bir işçi iş parçacığına kuyruklar; SendInput/Process.Start
/// asla kanca içinde çalışmaz (LowLevelHooksTimeout'a takılmamak için).
///
/// İş parçacığı güvenliği: motor, kendisine verilen profillerin derin
/// kopyalarını tutar ve bunları hiç değiştirmez (değişmez anlık görüntü).
/// Böylece kanca iş parçacığı, arayüz düzenleme yaparken bile güvenle okur.
/// </summary>
public sealed class InputEngine
{
    private readonly ProfileMatcher _matcher = new();
    private readonly ActionExecutor _executor = new();

    // Kanca iş parçacığından okunan alanlar (atomik erişim yeterli).
    private volatile bool _enabled = true;
    private volatile int _longPressThreshold = 500;
    private volatile Profile? _activeProfile;

    // Delegeler alan olarak tutulur; yoksa GC toplar ve kanca çöker.
    private LowLevelMouseProc? _mouseProc;
    private WinEventProc? _winEventProc;

    private IntPtr _mouseHook = IntPtr.Zero;
    private IntPtr _winEventHook = IntPtr.Zero;

    private Thread? _inputThread;
    private uint _inputThreadId;

    private readonly BlockingCollection<MappedAction> _queue = new();
    private Thread? _workerThread;

    // Düğme başına basılma durumu (yalnızca kanca iş parçacığından erişilir).
    private readonly bool[] _pressed = new bool[5];
    private readonly long[] _downTick = new long[5];
    // DOWN anında yakalanan eşleme; UP kararı profil sonradan değişse bile
    // bu anlık görüntüye göre verilir (asimetrik yut/geçir olmaması için).
    private readonly ButtonMapping?[] _pressedMapping = new ButtonMapping?[5];

    /// <summary>(süreçAdı, profilAdı) — aktif profil değiştiğinde tetiklenir.</summary>
    public event Action<string, string>? ActiveProfileChanged;

    public bool Enabled => _enabled;
    public string ActiveProfileName => _activeProfile?.Name ?? "—";

    // --------------------------------------------------------- yaşam döngüsü
    public void Start(AppConfig config)
    {
        ApplyConfig(config);

        _workerThread = new Thread(WorkerLoop)
        {
            IsBackground = true,
            Name = "MouseFlow-Worker",
        };
        _workerThread.Start();

        _inputThread = new Thread(InputThreadBody)
        {
            IsBackground = true,
            Name = "MouseFlow-Input",
        };
        _inputThread.SetApartmentState(ApartmentState.STA);
        _inputThread.Start();
    }

    public void Stop()
    {
        if (_inputThreadId != 0)
            PostThreadMessage(_inputThreadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        _inputThread?.Join(2000);

        _queue.CompleteAdding();
        _workerThread?.Join(2000);
    }

    /// <summary>Arayüz herhangi bir değişiklik kaydettiğinde çağrılır.</summary>
    public void ApplyConfig(AppConfig config)
    {
        _enabled = config.Enabled;
        _longPressThreshold = config.LongPressThresholdMs;
        _matcher.UpdateProfiles(config.Profiles.Select(p => p.Clone()));
        ResolveAndSetActive(GetForegroundWindow());
    }

    public void SetEnabled(bool enabled) => _enabled = enabled;

    // ------------------------------------------------------- giriş thread'i
    private void InputThreadBody()
    {
        _inputThreadId = GetCurrentThreadId();
        _mouseProc = MouseProc;
        _winEventProc = OnForegroundChanged;

        IntPtr hMod = GetModuleHandle(null);
        _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, hMod, 0);
        _winEventHook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero, _winEventProc, 0, 0, WINEVENT_OUTOFCONTEXT);

        ResolveAndSetActive(GetForegroundWindow());

        // Mesaj döngüsü: alçak seviyeli kancanın çalışması için gereklidir.
        while (GetMessage(out MSG msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }

        if (_mouseHook != IntPtr.Zero) UnhookWindowsHookEx(_mouseHook);
        if (_winEventHook != IntPtr.Zero) UnhookWinEvent(_winEventHook);
        _mouseHook = _winEventHook = IntPtr.Zero;
    }

    // ------------------------------------------------------- fare kancası
    private IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                var data = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                if ((data.flags & LLMHF_INJECTED) == 0)
                {
                    if (HandleMouse((int)wParam, data))
                        return (IntPtr)1; // olayı yut (yeniden eşlendi)
                }
            }
            catch
            {
                // Kanca geri çağrısında istisna yayılmamalı.
            }
        }

        return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    /// <summary>
    /// true dönerse olay yutulur. Karar simetriktir: bir DOWN yutulduysa
    /// (bkz. _pressed), profil/etkinlik sonradan değişse bile o düğmenin
    /// UP'ı da mutlaka yutulur ve durum temizlenir. Böylece uygulamaya
    /// "yarım tıklama" sızmaz ve _pressed durumu takılı kalmaz.
    /// </summary>
    private bool HandleMouse(int message, MSLLHOOKSTRUCT data)
    {
        bool isDown;
        MouseButtonKind button;

        switch (message)
        {
            case WM_LBUTTONDOWN: button = MouseButtonKind.Left; isDown = true; break;
            case WM_LBUTTONUP: button = MouseButtonKind.Left; isDown = false; break;
            case WM_RBUTTONDOWN: button = MouseButtonKind.Right; isDown = true; break;
            case WM_RBUTTONUP: button = MouseButtonKind.Right; isDown = false; break;
            case WM_MBUTTONDOWN: button = MouseButtonKind.Middle; isDown = true; break;
            case WM_MBUTTONUP: button = MouseButtonKind.Middle; isDown = false; break;
            case WM_XBUTTONDOWN:
                button = HiWord(data.mouseData) == XBUTTON1
                    ? MouseButtonKind.XButton1 : MouseButtonKind.XButton2;
                isDown = true;
                break;
            case WM_XBUTTONUP:
                button = HiWord(data.mouseData) == XBUTTON1
                    ? MouseButtonKind.XButton1 : MouseButtonKind.XButton2;
                isDown = false;
                break;
            default:
                return false; // tekerlek kaydırma, hareket vb. — dokunma
        }

        int i = (int)button;

        if (isDown)
        {
            // Yeni basmalar yalnızca motor etkinken ve düğme eşliyken yakalanır.
            if (!_enabled)
                return false;
            var mapping = _activeProfile?.FindMapping(button);
            if (mapping == null || !mapping.HasAnyAction)
                return false; // bu düğme yeniden eşlenmemiş; normal çalışsın

            _pressed[i] = true;
            _downTick[i] = Environment.TickCount64;

            if (mapping.LongPress.IsEmpty)
            {
                // Yalnızca kısa eylem tanımlı: kısa/uzun ayrımı için bırakmayı
                // BEKLEMEYE gerek yok — eylemi BASMA anında çalıştır (anında yanıt).
                if (!mapping.ShortPress.IsEmpty)
                    _queue.Add(mapping.ShortPress.Clone());
                _pressedMapping[i] = null; // bırakma yalnızca yutulsun, tekrar çalışmasın
            }
            else
            {
                // Hem kısa hem uzun tanımlı: karar bırakmada (süreye göre) verilir.
                _pressedMapping[i] = mapping;
            }
            return true; // basmayı yut
        }

        // Bırakma: yalnızca ilgili DOWN'ı biz yuttuysak müdahale et.
        if (!_pressed[i])
            return false;
        _pressed[i] = false;
        var captured = _pressedMapping[i];
        _pressedMapping[i] = null;
        if (captured == null)
            return true; // güvenlik: DOWN yutulduysa (veya basmada çalıştıysa) UP da yutulur

        long duration = Environment.TickCount64 - _downTick[i];
        bool isLong = duration >= _longPressThreshold;

        // Uygun eylemi seç; tercih edilen boşsa diğerine düş (bağışlayıcı).
        MappedAction chosen = isLong
            ? (!captured.LongPress.IsEmpty ? captured.LongPress : captured.ShortPress)
            : (!captured.ShortPress.IsEmpty ? captured.ShortPress : captured.LongPress);

        // Basma sırasında duraklatıldıysa eylemi çalıştırma; yine de yut ki
        // down/up dengesi bozulmasın.
        if (!chosen.IsEmpty && _enabled)
            _queue.Add(chosen.Clone());

        return true; // bırakmayı da yut
    }

    // ------------------------------------------------- aktif pencere kancası
    private void OnForegroundChanged(IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
        int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        if (eventType == EVENT_SYSTEM_FOREGROUND)
            ResolveAndSetActive(hwnd);
    }

    private static readonly int OwnProcessId = Environment.ProcessId;

    private void ResolveAndSetActive(IntPtr hwnd)
    {
        // MouseFlow'un KENDİ penceresi öndeyken yeniden eşleme yapma. Aksi
        // halde bir düğmeyi test ederken üretilen tuş/metin, uygulamanın
        // kendi ayar kutularına (ör. "Uygulama adı" alanına) yazılır.
        if (hwnd != IntPtr.Zero)
        {
            GetWindowThreadProcessId(hwnd, out uint fgPid);
            if (fgPid != 0 && (int)fgPid == OwnProcessId)
            {
                _activeProfile = null;
                ActiveProfileChanged?.Invoke("MouseFlow", "— (kendi penceresi)");
                return;
            }
        }

        string process = ResolveProcessName(hwnd);
        var profile = _matcher.Match(process);
        _activeProfile = profile;
        ActiveProfileChanged?.Invoke(process, profile?.Name ?? "—");
    }

    private static string ResolveProcessName(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
            return string.Empty;
        try
        {
            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0)
                return string.Empty;
            using var proc = Process.GetProcessById((int)pid);
            return proc.ProcessName; // uzantısız
        }
        catch
        {
            return string.Empty;
        }
    }

    // ------------------------------------------------------------- işçi
    private void WorkerLoop()
    {
        foreach (var action in _queue.GetConsumingEnumerable())
        {
            try
            {
                _executor.Execute(action);
            }
            catch
            {
                // tek eylem hatası motoru durdurmasın
            }
        }
    }
}
