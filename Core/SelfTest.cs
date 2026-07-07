using System.IO;
using System.Text;
using MouseFlow.Models;
using MouseFlow.Services;
using static MouseFlow.Core.NativeMethods;

namespace MouseFlow.Core;

/// <summary>
/// "MouseFlow.exe --selftest" ile çalışan kurulum doğrulama testleri.
/// GUI açmadan; çekirdek mantığı, JSON deposunu ve en çok P/Invoke hatasına
/// açık kısımları (SendInput yapısı, kanca kurulumu) gerçek derleme üzerinde
/// sınar. Sonuçları stdout'a yazar ve hata sayısını çıkış kodu olarak döner.
/// </summary>
public static class SelfTest
{
    public static int Run()
    {
        var sb = new StringBuilder();
        int failed = 0;

        void Check(string name, Action test)
        {
            try
            {
                test();
                sb.AppendLine($"  [TAMAM] {name}");
            }
            catch (Exception ex)
            {
                failed++;
                sb.AppendLine($"  [HATA ] {name}: {ex.Message}");
            }
        }

        sb.AppendLine("MouseFlow kurulum testi");
        sb.AppendLine(new string('=', 52));

        Check("Tuş kombinasyonu ayrıştırma (KeyGesture)", TestKeyGesture);
        Check("Geçerlilik denetimi (IsValidGesture)", TestValidGesture);
        Check("Profil eşleştirme (ProfileMatcher)", TestProfileMatcher);
        Check("JSON depo yaz/oku + enum + kurtarma", TestSettingsRoundTrip);
        Check("Profil dışa/içe aktarma (birleştir + değiştir)", TestExportImport);
        Check("Eylem açıklamaları (MappedAction.Describe)", TestDescribe);
        Check("SendInput yapısı (klavye enjeksiyonu)", TestSendInput);
        Check("Metin gönderme (Unicode + satır sonu)", TestSendText);
        Check("Alçak seviyeli fare kancası kurulumu", TestMouseHookInstall);
        Check("Otomatik başlatma kaydı okuma", TestAutostartRead);

        sb.AppendLine(new string('=', 52));
        sb.AppendLine(failed == 0
            ? "Tüm testler geçti."
            : $"{failed} test başarısız.");

        Console.WriteLine(sb.ToString());
        return failed;
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new Exception(message);
    }

    private static void TestKeyGesture()
    {
        var g1 = KeyGesture.Parse("Ctrl+C");
        Assert(g1 != null && g1.HasMainKey && g1.MainKey == 'C'
               && g1.Modifiers.Contains(KeyGesture.VK_CONTROL), "Ctrl+C hatalı");

        var g2 = KeyGesture.Parse("Ctrl+Shift+T");
        Assert(g2 != null && g2.Modifiers.Count == 2 && g2.MainKey == 'T', "Ctrl+Shift+T hatalı");

        var g3 = KeyGesture.Parse("Win+Left");
        Assert(g3 != null && g3.Modifiers.Contains(KeyGesture.VK_LWIN)
               && g3.MainKey == 0x25 && g3.MainKeyExtended, "Win+Left hatalı");

        var g4 = KeyGesture.Parse("F5");
        Assert(g4 != null && g4.MainKey == 0x74, "F5 hatalı");

        Assert(KeyGesture.Parse("abc") == null, "geçersiz 'abc' kabul edildi");
        Assert(KeyGesture.Parse("Ctrl+X+Y") == null, "çift ana tuş kabul edildi");
        Assert(KeyGesture.Parse("") == null, "boş kabul edildi");
    }

    private static void TestValidGesture()
    {
        Assert(ActionExecutor.IsValidGesture("Alt+F4"), "Alt+F4 geçersiz sayıldı");
        Assert(ActionExecutor.IsValidGesture("Win+Shift+S"), "Win+Shift+S geçersiz sayıldı");
        Assert(!ActionExecutor.IsValidGesture("Kedi"), "'Kedi' geçerli sayıldı");
    }

    private static void TestProfileMatcher()
    {
        var matcher = new ProfileMatcher();
        matcher.UpdateProfiles(new[]
        {
            new Profile { Name = "Genel", TargetProcess = "*" },
            new Profile { Name = "Chrome", TargetProcess = "chrome" },
        });

        Assert(matcher.Match("chrome")?.Name == "Chrome", "chrome eşleşmedi");
        Assert(matcher.Match("chrome.exe")?.Name == "Chrome", "chrome.exe eşleşmedi");
        Assert(matcher.Match("CHROME")?.Name == "Chrome", "büyük harf eşleşmedi");
        Assert(matcher.Match("notepad")?.Name == "Genel", "varsayılana düşmedi");
        Assert(matcher.Match(null)?.Name == "Genel", "null varsayılana düşmedi");
    }

    private static void TestSettingsRoundTrip()
    {
        string dir = Path.Combine(Path.GetTempPath(), "MouseFlow_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            var svc = new SettingsService(dir);
            var config = svc.Load(); // ilk yükleme varsayılanları yazar
            Assert(config.Profiles.Count > 0, "varsayılan profiller yok");

            // Varsayılan profilde bulunmayan bir düğme seç (Right boştur).
            var profile = config.Profiles[0];
            profile.Mappings.RemoveAll(x => x.Button == MouseButtonKind.Right);
            profile.Mappings.Add(new ButtonMapping
            {
                Button = MouseButtonKind.Right,
                ShortPress = new MappedAction { Type = ActionType.SendKeys, Parameter = "Ctrl+Ş" },
            });
            config.Theme = AppTheme.Light;
            svc.Save(config);

            var svc2 = new SettingsService(dir);
            var loaded = svc2.Load();
            Assert(loaded.Theme == AppTheme.Light, "tema yuvarlanmadı");
            var m = loaded.Profiles[0].Mappings.FirstOrDefault(x => x.Button == MouseButtonKind.Right);
            Assert(m != null && m.ShortPress.Type == ActionType.SendKeys
                   && m.ShortPress.Parameter == "Ctrl+Ş", "eşleme/Türkçe parametre yuvarlanmadı");

            // Eşik kelepçe: düşük değer tabana (150) çekilmeli, 500'e zıplamamalı.
            loaded.LongPressThresholdMs = 50;
            // Aynı düğmeye iki eşleme (elle düzenlenmiş dosya taklidi):
            loaded.Profiles[0].Mappings.Add(new ButtonMapping { Button = MouseButtonKind.Right });
            svc2.Save(loaded);
            var loaded2 = new SettingsService(dir).Load();
            Assert(loaded2.LongPressThresholdMs == 150,
                $"eşik kelepçelenmedi: {loaded2.LongPressThresholdMs}");
            Assert(loaded2.Profiles[0].Mappings.Count(x => x.Button == MouseButtonKind.Right) == 1,
                "yinelenen eşleme ayıklanmadı");

            // Bozuk dosya kurtarma
            File.WriteAllText(Path.Combine(dir, "config.json"), "{ bozuk json ][");
            var svc3 = new SettingsService(dir);
            var recovered = svc3.Load();
            Assert(recovered.Profiles.Count > 0, "bozuk dosyadan kurtarılamadı");
            Assert(File.Exists(Path.Combine(dir, "config.json.bozuk")), "bozuk yedeği alınmadı");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    private static void TestExportImport()
    {
        string dir = Path.Combine(Path.GetTempPath(), "MouseFlow_ei_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var svc = new SettingsService(dir);
            var file = Path.Combine(dir, "disa.json");

            // Kaynak yapılandırma: bir tarayıcı profili + Türkçe metin eylemi.
            var kaynak = AppConfig.CreateDefault();
            kaynak.Profiles.Add(new Profile
            {
                Name = "Oyun", TargetProcess = "oyun",
                Mappings = { new ButtonMapping
                {
                    Button = MouseButtonKind.XButton2,
                    ShortPress = new MappedAction { Type = ActionType.SendText, Parameter = "şifre-ĞÜ" },
                } },
            });
            svc.Export(file, kaynak);
            Assert(File.Exists(file), "dışa aktarma dosyası oluşmadı");

            // TÜMÜNÜ DEĞİŞTİR: tek varsayılan profilli bir hedefe içeri al.
            var hedef = new AppConfig { Profiles = { new Profile { Name = "Boş", TargetProcess = "*" } } };
            var (added, _) = svc.ImportProfiles(file, hedef, replace: true);
            Assert(added == kaynak.Profiles.Count, $"değiştirmede sayı yanlış: {added}");
            var oyun = hedef.Profiles.FirstOrDefault(p => p.TargetProcess == "oyun");
            Assert(oyun != null && oyun.FindMapping(MouseButtonKind.XButton2)!.ShortPress.Parameter == "şifre-ĞÜ",
                "değiştirmede Türkçe metin eylemi yuvarlanmadı");

            // BİRLEŞTİR: aynı 'oyun' hedefi güncellenmeli, yeni 'kod' eklenmeli.
            var birlestirilecek = new AppConfig { Profiles =
            {
                new Profile { Name = "Oyun-Yeni", TargetProcess = "oyun" },
                new Profile { Name = "Editör", TargetProcess = "kod" },
            } };
            var mergeFile = Path.Combine(dir, "merge.json");
            svc.Export(mergeFile, birlestirilecek);
            var (a2, u2) = svc.ImportProfiles(mergeFile, hedef, replace: false);
            Assert(a2 == 1 && u2 == 1, $"birleştirme sayıları yanlış: eklenen={a2} güncellenen={u2}");
            Assert(hedef.Profiles.Any(p => p.TargetProcess == "kod"), "yeni profil eklenmedi");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    private static void TestDescribe()
    {
        Assert(new MappedAction { Type = ActionType.ClipboardCopy }.Describe().Contains("Ctrl+C"),
            "kopyala açıklaması hatalı");
        Assert(new MappedAction { Type = ActionType.None }.Describe().Contains("atanmadı"),
            "boş açıklama hatalı");
    }

    private static void TestSendInput()
    {
        // Zararsız bir tuş (Sol Shift) gönder; SendInput 2 olay işlemeli.
        // 0 dönerse INPUT yapısı/çağrı imzası yanlış demektir.
        uint sent = ActionExecutor.SendRawKeyForTest(KeyGesture.VK_SHIFT);
        Assert(sent == 2, $"SendInput {sent} olay işledi (2 bekleniyordu)");
    }

    private static void TestSendText()
    {
        // "001" → 3 karakter × 2 (down+up) = 6 olay. Gerçek enjeksiyon
        // yapılmaz (yan etki yok); yalnızca INPUT üretim mantığı sınanır.
        Assert(ActionExecutor.BuildTextInputCountForTest("001") == 6, "001 olay sayısı yanlış");
        // Türkçe karakterler de birer kod birimi olarak gider.
        Assert(ActionExecutor.BuildTextInputCountForTest("şğ") == 4, "Türkçe metin olay sayısı yanlış");
        // Satır sonu Enter'a çevrilir: "a\nb" → a(2)+Enter(2)+b(2)=6.
        Assert(ActionExecutor.BuildTextInputCountForTest("a\nb") == 6, "satır sonu işlenmedi");
        // CRLF normalize edilir: "a\r\nb" da 6 olay (çift Enter olmamalı).
        Assert(ActionExecutor.BuildTextInputCountForTest("a\r\nb") == 6, "CRLF normalize edilmedi");
        Assert(ActionExecutor.BuildTextInputCountForTest("") == 0, "boş metin olay üretti");
        // Emoji (surrogate çifti): 2 kod birimi × 2 = 4 olay (bitişik down'lar).
        Assert(ActionExecutor.BuildTextInputCountForTest("\U0001F600") == 4,
            "emoji surrogate olay sayısı yanlış");
        Assert(ActionExecutor.BuildTextInputCountForTest("a\U0001F600b") == 8,
            "emoji karışık metin olay sayısı yanlış");
        // Describe metin türünü göstermeli.
        Assert(new MappedAction { Type = ActionType.SendText, Parameter = "001" }
            .Describe().Contains("001"), "SendText açıklaması hatalı");
    }

    private static void TestMouseHookInstall()
    {
        LowLevelMouseProc proc = (code, w, l) => CallNextHookEx(IntPtr.Zero, code, w, l);
        IntPtr hMod = GetModuleHandle(null);
        IntPtr hook = SetWindowsHookEx(WH_MOUSE_LL, proc, hMod, 0);
        try
        {
            Assert(hook != IntPtr.Zero, "SetWindowsHookEx başarısız (kanca kurulamadı)");
        }
        finally
        {
            if (hook != IntPtr.Zero)
                UnhookWindowsHookEx(hook);
            GC.KeepAlive(proc);
        }
    }

    private static void TestAutostartRead()
    {
        _ = AutostartService.IsEnabled(); // istisna fırlatmamalı
    }
}
