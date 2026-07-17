using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace KeyDeckStudio.Windows.Input;

/// <summary>Creates privacy-preserving, stable identifiers for Raw Input keyboards.</summary>
public static partial class KeyboardDeviceFingerprint
{
    private const string FingerprintVersion = "keydeck-keyboard-v1";

    /// <summary>
    /// Hashes normalized device identity data. A runtime device handle is deliberately
    /// not accepted because Windows can replace it after reconnect or resume.
    /// </summary>
    /// <param name="deviceInterfacePath">The Raw Input device interface path.</param>
    /// <param name="vendorId">The USB/HID vendor identifier, or zero when unavailable.</param>
    /// <param name="productId">The USB/HID product identifier, or zero when unavailable.</param>
    /// <param name="serialNumber">A serial or stable instance component when available.</param>
    /// <returns>A versioned lowercase SHA-256 fingerprint.</returns>
    public static string Create(
        string deviceInterfacePath,
        ushort vendorId,
        ushort productId,
        string? serialNumber = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceInterfacePath);

        var normalizedPath = NormalizeDevicePath(deviceInterfacePath);
        var normalizedSerial = string.IsNullOrWhiteSpace(serialNumber)
            ? null
            : NormalizeIdentityComponent(serialNumber);

        // A reliable hardware serial should survive a USB-port move, while a
        // serial-less device must fall back to its interface path and remains
        // explicitly best effort.
        var identity = normalizedSerial is null
            ? string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"{FingerprintVersion}|PATH|{vendorId:X4}|{productId:X4}|{normalizedPath}")
            : string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"{FingerprintVersion}|SERIAL|{vendorId:X4}|{productId:X4}|{normalizedSerial}");
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(identity));

        return $"kbd_{Convert.ToHexStringLower(digest)}";
    }

    /// <summary>Normalizes a device interface path for case-insensitive comparison.</summary>
    public static string NormalizeDevicePath(string deviceInterfacePath)
    {
        ArgumentNullException.ThrowIfNull(deviceInterfacePath);

        var normalized = deviceInterfacePath
            .Trim()
            .TrimEnd('\0')
            .Replace('/', '\\')
            .ToUpperInvariant();

        return normalized;
    }

    /// <summary>Extracts VID and PID values embedded in a Raw Input device path.</summary>
    public static bool TryExtractVendorAndProductIds(
        string deviceInterfacePath,
        out ushort vendorId,
        out ushort productId)
    {
        ArgumentNullException.ThrowIfNull(deviceInterfacePath);

        var match = VidPidRegex().Match(deviceInterfacePath);
        if (match.Success
            && ushort.TryParse(
                match.Groups[1].Value,
                System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture,
                out vendorId)
            && ushort.TryParse(
                match.Groups[2].Value,
                System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture,
                out productId))
        {
            return true;
        }

        vendorId = 0;
        productId = 0;
        return false;
    }

    /// <summary>
    /// Returns the instance-like component of a HID interface path. This can be a
    /// true serial number, but Windows may use a port-related value for devices that
    /// do not expose one.
    /// </summary>
    public static string? TryExtractInstanceComponent(string deviceInterfacePath)
    {
        ArgumentNullException.ThrowIfNull(deviceInterfacePath);

        var pathParts = NormalizeDevicePath(deviceInterfacePath).Split('#');
        return pathParts.Length >= 3 && !string.IsNullOrWhiteSpace(pathParts[2])
            ? pathParts[2]
            : null;
    }

    private static string NormalizeIdentityComponent(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? "-"
            : value.Trim().TrimEnd('\0').ToUpperInvariant();

    [GeneratedRegex(@"VID_([0-9A-F]{4}).*PID_([0-9A-F]{4})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex VidPidRegex();

}
