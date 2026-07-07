using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using MouseFlow.Models;

namespace MouseFlow.Services;

/// <summary>
/// %AppData%\MouseFlow\config.json dosyasına yapılandırmayı yükler/kaydeder.
/// Yazma atomiktir (geçici dosya + taşıma); bozuk dosya yedeklenir.
/// </summary>
public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly string _dir;
    private readonly string _path;
    private readonly object _lock = new();

    public SettingsService(string? overrideDir = null)
    {
        _dir = overrideDir ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "MouseFlow");
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "config.json");
    }

    public string ConfigPath => _path;

    public bool ConfigExists => File.Exists(_path);

    public AppConfig Load()
    {
        lock (_lock)
        {
            if (!File.Exists(_path))
            {
                var def = AppConfig.CreateDefault();
                TryWriteDefaults(def);
                return def;
            }

            try
            {
                var json = File.ReadAllText(_path);
                var config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
                if (config == null)
                    throw new InvalidDataException("Yapılandırma boş çözümlendi.");
                Normalize(config);
                return config;
            }
            catch
            {
                // Bozuk dosya: yedekle ve varsayılanlarla devam et.
                TryBackupCorrupt();
                var def = AppConfig.CreateDefault();
                TryWriteDefaults(def);
                return def;
            }
        }
    }

    /// <summary>
    /// Yapılandırmayı diske yazar. Dosya geçici olarak kilitliyse (antivirüs,
    /// yedekleme, açık editör) istisna YUTULUR ve false döner; çağıran UI
    /// eylemi asla çökmez. Başarıda true döner.
    /// </summary>
    public bool Save(AppConfig config)
    {
        lock (_lock)
        {
            var json = JsonSerializer.Serialize(config, JsonOptions);
            for (int attempt = 0; attempt < 4; attempt++)
            {
                try
                {
                    WriteAtomic(json);
                    return true;
                }
                catch (Exception) when (attempt < 3)
                {
                    Thread.Sleep(40); // kısa kilit: tekrar dene
                }
                catch
                {
                    // Son deneme de başarısız: yetim .tmp'yi temizle, çökme.
                    TryDelete(_path + ".tmp");
                    return false;
                }
            }
            return false;
        }
    }

    private void WriteAtomic(string json)
    {
        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, json);
        if (File.Exists(_path))
            File.Replace(tmp, _path, null);
        else
            File.Move(tmp, _path);
    }

    private void TryWriteDefaults(AppConfig def)
    {
        try { WriteAtomic(JsonSerializer.Serialize(def, JsonOptions)); }
        catch { /* ilk yazım başarısızsa bellekteki varsayılanlarla devam */ }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    private void TryBackupCorrupt()
    {
        try
        {
            if (File.Exists(_path))
                File.Copy(_path, _path + ".bozuk", overwrite: true);
        }
        catch
        {
            // yedekleme başarısız olsa da akış devam etmeli
        }
    }

    /// <summary>Eksik alanları güvenli varsayılanlara çeker + varsayılan profil garantisi.</summary>
    private static void Normalize(AppConfig config)
    {
        NormalizeProfiles(config);
        EnsureDefaultProfile(config);
    }

    /// <summary>
    /// Yalnızca alan güvenliği: null alanları doldurur, eşiği kelepçeler,
    /// yinelenen eşlemeleri ayıklar. VARSAYILAN PROFİL EKLEMEZ — içe
    /// aktarmada boş bir varsayılanın mevcut profili ezmemesi için ayrıdır.
    /// </summary>
    private static void NormalizeProfiles(AppConfig config)
    {
        config.Profiles ??= new List<Profile>();
        // Kullanıcının değerini mantıklı bir aralığa KELEPÇELE (sabit bir
        // değere zıplatma); elle 100 yazan biri 150'ye çekilir, 500'e değil.
        config.LongPressThresholdMs = Math.Clamp(config.LongPressThresholdMs, 150, 2000);

        foreach (var profile in config.Profiles)
        {
            profile.Name ??= "Profil";
            profile.TargetProcess ??= "*";
            profile.Mappings ??= new List<ButtonMapping>();
            foreach (var m in profile.Mappings)
            {
                m.ShortPress ??= new MappedAction();
                m.LongPress ??= new MappedAction();
            }
            // Elle düzenlenmiş dosyada aynı düğme birden çok kez geçebilir;
            // her düğme için sonuncuyu tut (FindMapping ilkini döndürdüğü için
            // aksi hâlde ikincisi ölü kalırdı).
            DedupeMappings(profile);
        }
    }

    private static void EnsureDefaultProfile(AppConfig config)
    {
        if (!config.Profiles.Any(p => p.IsDefault))
        {
            config.Profiles.Insert(0, new Profile
            {
                Name = "Genel (Tüm Uygulamalar)",
                TargetProcess = "*",
            });
        }
    }

    private static void DedupeMappings(Profile profile)
    {
        var byButton = new Dictionary<MouseButtonKind, ButtonMapping>();
        foreach (var m in profile.Mappings)
            byButton[m.Button] = m; // sonuncu kazanır
        if (byButton.Count != profile.Mappings.Count)
            profile.Mappings = byButton.Values.ToList();
    }

    // --------------------------------------------------- dışa / içe aktarma
    /// <summary>Tüm yapılandırmayı (profiller + ayarlar) seçilen dosyaya yazar.</summary>
    public void Export(string path, AppConfig config)
    {
        File.WriteAllText(path, JsonSerializer.Serialize(config, JsonOptions));
    }

    /// <summary>
    /// Bir dışa aktarma dosyasından PROFİLLERİ içeri alır. Makineye özel
    /// ayarlara (tema, otomatik başlatma) dokunmaz.
    ///
    /// replace=true: mevcut tüm profiller silinip dosyadakiler alınır.
    /// replace=false: süreç adına göre birleştirilir; aynı hedefe sahip
    /// profil güncellenir, olmayanlar eklenir.
    /// (eklenen, guncellenen) sayısını döndürür.
    /// </summary>
    public (int added, int updated) ImportProfiles(string path, AppConfig into, bool replace)
    {
        var imported = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(path), JsonOptions)
                       ?? throw new InvalidDataException("Dosya çözümlenemedi.");
        // Yalnızca alan güvenliği; boş varsayılan enjekte ETME (birleştirmede
        // kullanıcının dolu varsayılan profilini ezmesin diye).
        NormalizeProfiles(imported);
        var incoming = imported.Profiles;
        if (incoming.Count == 0)
            throw new InvalidDataException("Dosyada profil bulunamadı.");

        int added = 0, updated = 0;
        if (replace)
        {
            into.Profiles = incoming.Select(p => p.Clone()).ToList();
            added = into.Profiles.Count;
        }
        else
        {
            foreach (var p in incoming)
            {
                var key = NormalizeTarget(p.TargetProcess);
                var existing = into.Profiles.FirstOrDefault(
                    x => NormalizeTarget(x.TargetProcess) == key);
                if (existing != null)
                {
                    existing.Name = p.Name;
                    existing.Mappings = p.Mappings.Select(m => m.Clone()).ToList();
                    updated++;
                }
                else
                {
                    into.Profiles.Add(p.Clone());
                    added++;
                }
            }
        }

        Normalize(into); // en az bir varsayılan + geçerlilik garantisi
        return (added, updated);
    }

    private static string NormalizeTarget(string? target)
        => (string.IsNullOrWhiteSpace(target) ? "*" : target.Trim()).ToLowerInvariant();
}
