namespace KeyDeckStudio.Core.Runtime;

/// <summary>
/// Controls whether key bindings may launch actions globally.
/// </summary>
public enum GlobalOperatingMode
{
    /// <summary>Bindings may launch their configured actions.</summary>
    Enabled = 0,

    /// <summary>Actions are temporarily paused while input remains observable.</summary>
    Paused = 1,

    /// <summary>Actions are disabled while device and emergency input remains observable.</summary>
    Disabled = 2,
}
