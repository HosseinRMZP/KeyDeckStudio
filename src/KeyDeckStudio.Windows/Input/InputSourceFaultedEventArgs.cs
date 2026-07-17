namespace KeyDeckStudio.Windows.Input;

/// <summary>Describes an unexpected failure of the Raw Input message loop.</summary>
public sealed class InputSourceFaultedEventArgs : EventArgs
{
    /// <summary>Initializes an input-source fault event.</summary>
    public InputSourceFaultedEventArgs(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        Exception = exception;
    }

    /// <summary>Gets the unexpected message-loop failure.</summary>
    public Exception Exception { get; }
}
