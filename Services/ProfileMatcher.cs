using MouseFlow.Models;

namespace MouseFlow.Services;

/// <summary>
/// Aktif sürecin adına göre uygun profili seçer. Süreç adına özel bir
/// profil yoksa varsayılan (TargetProcess = "*") profil kullanılır.
/// </summary>
public sealed class ProfileMatcher
{
    // Değişmez anlık görüntü; UpdateProfiles yeni bir liste ATAR (referans
    // ataması atomiktir), böylece Match başka iş parçacığından güvenle okur.
    private volatile IReadOnlyList<Profile> _profiles = Array.Empty<Profile>();

    public void UpdateProfiles(IEnumerable<Profile> profiles)
    {
        _profiles = profiles.ToList();
    }

    /// <summary>
    /// Verilen süreç adı (uzantılı ya da uzantısız olabilir) için profili
    /// bulur. Eşleşme büyük/küçük harf duyarsızdır.
    /// </summary>
    public Profile? Match(string? processName)
    {
        var profiles = _profiles; // referansı bir kez yakala (thread güvenliği)
        if (profiles.Count == 0)
            return null;

        var name = NormalizeProcessName(processName);

        if (!string.IsNullOrEmpty(name))
        {
            foreach (var profile in profiles)
            {
                if (profile.IsDefault)
                    continue;
                var target = NormalizeProcessName(profile.TargetProcess);
                if (!string.IsNullOrEmpty(target) && string.Equals(target, name,
                        StringComparison.OrdinalIgnoreCase))
                    return profile;
            }
        }

        // Uygulamaya özel eşleşme yoksa ilk varsayılan profil.
        return profiles.FirstOrDefault(p => p.IsDefault) ?? profiles[0];
    }

    private static string NormalizeProcessName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;
        var trimmed = raw.Trim();
        if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            trimmed = trimmed[..^4];
        return trimmed;
    }
}
