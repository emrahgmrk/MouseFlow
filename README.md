# MouseFlow

Windows 10 / 11 için **uygulamaya özel fare düğmesi yeniden eşleme** aracı.
Sol/sağ/orta ve yan düğmelere (4./5.) kısa ve uzun basma için ayrı eylemler
atayın; aktif uygulamaya göre profiller otomatik değişsin. Sistem tepsisinde
arka planda çalışır, tamamen yereldir.

Geliştirici: **[V9Soft](https://v9soft.com)** — Emrah GÜMRÜK

> **English summary:** MouseFlow is a per-application mouse-button remapper for
> Windows 10/11 (.NET 8 / WPF). Assign separate actions to short vs. long
> presses of the left/right/middle and 4th/5th mouse buttons; profiles switch
> automatically based on the foreground application. Runs in the system tray,
> fully local. Developed by V9Soft — Emrah GÜMRÜK.

---

## Özellikler

- 🖱️ **Düğme yeniden eşleme:** Sol, sağ, orta/tekerlek, 4. ve 5. düğme
- ⏱️ **Kısa / uzun basma:** Aynı düğmeye basma süresine göre iki farklı eylem
  (eşik ayarlanabilir, varsayılan 500 ms)
- 🎯 **Uygulamaya özel profiller:** Aktif pencerenin süreç adına göre profil
  otomatik değişir (ör. `chrome`, `notepad`, `code`)
- ⚡ **Eylem türleri:**
  - **Metin gönderme:** Düğmeye basınca düz metin yazar (ör. `001`, ad-soyad,
    e-posta imzası). Türkçe karakterler klavye düzeninden bağımsız doğru gider.
  - Tuş kombinasyonu gönderme (`Ctrl+Shift+T`, `Alt+F4`, `Win+D`, …)
  - Uygulama / dosya / bağlantı başlatma
  - Kopyala / Kes / Yapıştır
  - Ekran görüntüsü (Win+Shift+S)
  - Medya kontrolü (oynat/duraklat, sonraki, önceki, ses)
  - Sanal masaüstü geçişi (sol / sağ)
- 🎨 **Şık arayüz:** Modern flat tasarım, yuvarlatılmış köşeler, koyu/açık tema
- 💾 **Dışa / içe aktarma:** Tüm ayarları JSON dosyasına yedekleyin veya başka
  bilgisayara taşıyın (profilleri birleştirme veya tümünü değiştirme seçenekleriyle)
- 🔔 **Sistem tepsisi:** Aç / Ayarlar / Duraklat / Çıkış; kapatınca tepsiye küçülür
- 🚀 **Windows ile başlat:** Ayarlardan açılıp kapatılır (kayıt defteri, yönetici
  izni gerekmez)
- 💾 Yapılandırma yerel JSON dosyasında: `%AppData%\MouseFlow\config.json`

## Teknoloji

- **C# / .NET 8 / WPF** (tek proje, katmanlı klasör yapısı)
- Global fare kancası: `SetWindowsHookEx(WH_MOUSE_LL)` — adanmış bir iş
  parçacığında kendi mesaj döngüsüyle çalışır
- Eylemler: `SendInput` (tuş enjeksiyonu) ve `Process.Start`
- Aktif pencere tespiti: `SetWinEventHook(EVENT_SYSTEM_FOREGROUND)` +
  `GetWindowThreadProcessId`
- Tepsi simgesi: `Hardcodet.NotifyIcon.Wpf`

### Mimari

```
MouseFlow/
├─ Models/        Profile, ButtonMapping, MappedAction, ActionType, AppConfig
├─ Services/      SettingsService (JSON), AutostartService (HKCU), ProfileMatcher
├─ Core/          NativeMethods (P/Invoke), InputEngine (hook + motor),
│                 ActionExecutor (SendInput/Process.Start), KeyGesture, SelfTest
├─ UI/            ThemeManager, SettingsWindow, MappingEditorWindow, AboutWindow,
│                 Theme/ (Dark/Light/Styles.xaml)
├─ App.xaml(.cs)  Uygulama girişi, tek örnek, tepsi, yaşam döngüsü
├─ MainWindow     Profil listesi + düğme haritası kartları
└─ Assets/        app.ico, v9soft.png
```

**İş parçacığı modeli:** Fare kancası geri çağrısı yalnızca hızlı kararı verip
(yut / geçir) eylemi bir işçi iş parçacığına kuyruklar; `SendInput` ve
`Process.Start` asla kanca içinde çalışmaz (Windows'un `LowLevelHooksTimeout`
sınırına takılmamak için). Motor, profillerin derin kopyalarını değişmez anlık
görüntü olarak tutar; kanca iş parçacığı bunları kilitsiz okur.

## Kurulum ve çalıştırma (kaynak koddan)

Gereksinim: [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

```powershell
# Proje klasöründe:
dotnet run
```

Kurulumu doğrulamak için (GUI açmadan testler):

```powershell
dotnet run -- --selftest
```

## Tek .exe üretme (self-contained)

Python veya .NET kurulu olmayan bilgisayarlarda da çalışacak, tek dosyalık,
kendi çalışma zamanını içeren bir `.exe` üretir:

```powershell
build.bat
```

veya elle:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

Üretilen dosya: `bin\Release\net8.0-windows\win-x64\publish\MouseFlow.exe`

> Not: Self-contained tek dosya ~150 MB civarındadır (tüm .NET çalışma zamanını
> içerir). Daha küçük bir dağıtım için `--self-contained false` kullanıp hedef
> makinede .NET 8 Masaüstü Çalışma Zamanı'nın kurulu olmasını sağlayabilirsiniz.

## Kullanım

1. **Profil seçin** (sol panel). "Genel (Tüm Uygulamalar)" varsayılan profildir;
   başka profil eşleşmediğinde o kullanılır.
2. **Uygulamaya özel profil** için `+ Yeni Profil` deyin ve "Uygulama (süreç
   adı)" alanına hedef sürecin adını yazın (uzantısız, ör. `chrome`). O uygulama
   öne geldiğinde profil otomatik etkinleşir; sol üstteki "Aktif Profil"
   göstergesi hangi profilin çalıştığını gösterir.
3. **Düğme atayın:** İlgili düğme kartında **Düzenle**'ye tıklayın; kısa ve uzun
   basma için ayrı eylem seçin. Tuş kombinasyonu ve uygulama başlatma için
   parametre girin (ör. `Ctrl+Shift+T` veya `C:\Windows\notepad.exe`).
4. **Etkin anahtarı** (sağ üst) veya tepsi menüsündeki **Duraklat** ile motoru
   geçici olarak durdurabilirsiniz.
5. Pencereyi kapatmak uygulamayı kapatmaz; tepsiye küçülür. Çıkmak için tepsi
   simgesine sağ tıklayıp **Çıkış**'ı seçin.

### Tuş kombinasyonu biçimi

Değiştiriciler: `Ctrl`, `Shift`, `Alt`, `Win`. Ana tuşlar: harf/rakam,
`F1`–`F24`, `Left/Right/Up/Down`, `Enter`, `Esc`, `Tab`, `Space`, `Delete`,
`Home`, `End`, `PageUp`, `PageDown` vb.
Örnekler: `Ctrl+C`, `Ctrl+Shift+T`, `Alt+F4`, `Win+D`, `Win+Ctrl+Left`.

### Dışa / içe aktarma

Sol paneldeki **Dışa Aktar** düğmesi tüm ayarlarınızı (profiller + tercihler)
tek bir JSON dosyasına kaydeder. **İçe Aktar** aynı dosyayı geri yükler:

- **Birleştir:** Mevcut profiller korunur; aynı uygulamaya (süreç adına) ait
  profiller dosyadakiyle güncellenir, yeni profiller eklenir.
- **Tümünü Değiştir:** Mevcut tüm profiller silinip dosyadakiler alınır.

Dosyayı başka bir bilgisayara taşıyarak kurulumunuzu aktarabilirsiniz.

## Ayarlar

- **Tema:** Koyu / Açık (anında uygulanır)
- **Windows ile başlat:** Oturum açıldığında tepside otomatik çalışır
- **Kapatınca tepsiye küçül:** Kapalıyken pencere kapatma uygulamadan çıkar
- **Uzun basma eşiği:** 200–1000 ms

## Sınırlamalar

- **Yönetici uygulamaları:** MouseFlow normal kullanıcı yetkisiyle çalışırken,
  yönetici olarak açılmış pencerelerde (UIPI güvenlik sınırı) düğmeler yeniden
  eşlenemez. Gerekiyorsa MouseFlow'u da yönetici olarak başlatın.
- **"Anında" karar:** Yeniden eşlenen bir düğmenin hem basılması hem bırakılması
  yutulur; kısa/uzun ayrımı bırakma anında verilir. Bir düğmeye yalnızca uzun
  basma atadıysanız kısa basmada da o eylem çalışır (bağışlayıcı davranış).
- **Sürükleme:** Yeniden eşlenen bir düğmeyle sürükleme/çift tıklama yapılamaz
  (düğme yakalandığı için). Varsayılan profil sol/sağ düğmeye dokunmaz.
- Oyunlar ve tam ekran DirectX uygulamaları düşük seviyeli kancayı veya tuş
  enjeksiyonunu engelleyebilir.

## Sorun giderme

| Belirti | Çözüm |
|---------|-------|
| Hiçbir düğme çalışmıyor | Sağ üstteki "Etkin" açık mı / tepsiden duraklatılmamış mı bakın; `dotnet run -- --selftest` çalıştırın |
| Belirli bir uygulamada çalışmıyor | O uygulama yönetici olarak mı açık? MouseFlow'u yönetici başlatın |
| Profil değişmiyor | "Uygulama (süreç adı)" alanına doğru süreç adını (uzantısız) yazdığınızdan emin olun; Görev Yöneticisi > Ayrıntılar'da görebilirsiniz |
| Tuş kombinasyonu geçersiz uyarısı | Biçime uyun: `Ctrl+Shift+T` gibi; ana tuş yalnızca bir tane olmalı |
