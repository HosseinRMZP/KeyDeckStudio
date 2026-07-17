using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Windows.Input;

/// <summary>Contains the latest complete Raw Input keyboard snapshot.</summary>
public sealed class KeyboardDevicesChangedEventArgs : EventArgs
{
    /// <summary>Initializes a device snapshot event.</summary>
    public KeyboardDevicesChangedEventArgs(IReadOnlyList<KeyboardDevice> devices)
    {
        ArgumentNullException.ThrowIfNull(devices);
        Devices = devices;
    }

    /// <summary>Gets the keyboards that were connected when enumeration completed.</summary>
    public IReadOnlyList<KeyboardDevice> Devices { get; }
}
