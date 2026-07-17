namespace KeyDeckStudio.Windows.Input;

/// <summary>Describes a background Raw Input device enumeration failure.</summary>
public sealed class DeviceEnumerationFailedEventArgs : EventArgs
{
    /// <summary>Initializes an enumeration error event.</summary>
    public DeviceEnumerationFailedEventArgs(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        Exception = exception;
    }

    /// <summary>Gets the failure reported by the Windows API.</summary>
    public Exception Exception { get; }
}
