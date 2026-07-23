using System.Security.Cryptography;
using System.Text;

namespace KeyDeckStudio.Windows.Displays;

/// <summary>Creates privacy-preserving monitor IDs from Windows device identity material.</summary>
public static class DisplayMonitorFingerprint
{
    private const string FingerprintVersion = "keydeck-monitor-v1";

    /// <summary>Creates a canonical opaque SHA-256 monitor ID.</summary>
    /// <param name="identityMaterial">A non-empty Windows monitor interface identity.</param>
    /// <returns>A lowercase opaque ID without the source device path.</returns>
    public static string Create(string identityMaterial)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identityMaterial);
        var normalized = identityMaterial
            .Trim()
            .TrimEnd('\0')
            .Replace('/', '\\')
            .ToUpperInvariant();
        var digest = SHA256.HashData(
            Encoding.UTF8.GetBytes($"{FingerprintVersion}|{normalized}"));
        return $"mon_{Convert.ToHexStringLower(digest)}";
    }
}
