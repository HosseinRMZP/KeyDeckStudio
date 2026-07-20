namespace KeyDeckStudio.Core.Input;

/// <summary>
/// Describes a physical keyboard observed by the Windows input adapter.
/// </summary>
public sealed class KeyboardDevice
{
    /// <summary>
    /// Initializes a keyboard device description.
    /// </summary>
    /// <param name="id">Stable, local device identifier used by bindings.</param>
    /// <param name="devicePath">Windows device interface path.</param>
    /// <param name="displayName">Human-readable display name.</param>
    /// <param name="vendorId">USB vendor identifier, or zero when unavailable.</param>
    /// <param name="productId">USB product identifier, or zero when unavailable.</param>
    /// <param name="serialNumber">Device serial number when Windows exposes one.</param>
    /// <param name="keyboardType">Keyboard type reported by Windows.</param>
    /// <param name="lastSeen">Most recent observation time.</param>
    /// <param name="isConnected">Whether the device is currently connected.</param>
    /// <param name="isAuxiliary">Whether the interface is an auxiliary keyboard-class input.</param>
    public KeyboardDevice(
        string id,
        string devicePath,
        string displayName,
        ushort vendorId,
        ushort productId,
        string? serialNumber,
        string keyboardType,
        DateTimeOffset lastSeen,
        bool isConnected,
        bool isAuxiliary = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(devicePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentException.ThrowIfNullOrWhiteSpace(keyboardType);

        Id = id;
        DevicePath = devicePath;
        DisplayName = displayName;
        VendorId = vendorId;
        ProductId = productId;
        SerialNumber = string.IsNullOrWhiteSpace(serialNumber) ? null : serialNumber;
        KeyboardType = keyboardType;
        LastSeen = lastSeen;
        IsConnected = isConnected;
        IsAuxiliary = isAuxiliary;
    }

    /// <summary>Gets the stable, local identifier used by bindings.</summary>
    public string Id { get; }

    /// <summary>Gets the Windows device interface path.</summary>
    public string DevicePath { get; }

    /// <summary>Gets the human-readable device name.</summary>
    public string DisplayName { get; }

    /// <summary>Gets the USB vendor identifier, or zero when unavailable.</summary>
    public ushort VendorId { get; }

    /// <summary>Gets the USB product identifier, or zero when unavailable.</summary>
    public ushort ProductId { get; }

    /// <summary>Gets the serial number when Windows exposes one.</summary>
    public string? SerialNumber { get; }

    /// <summary>Gets the keyboard type reported by Windows.</summary>
    public string KeyboardType { get; }

    /// <summary>Gets the most recent observation time.</summary>
    public DateTimeOffset LastSeen { get; }

    /// <summary>Gets a value indicating whether the device is connected.</summary>
    public bool IsConnected { get; }

    /// <summary>Gets a value indicating whether the input is auxiliary and hidden by default.</summary>
    public bool IsAuxiliary { get; }
}
