namespace KeyDeckStudio.Core.Input;

/// <summary>
/// Identifies whether a normalized event presses or releases a key.
/// </summary>
public enum KeyTransition
{
    /// <summary>The key transitioned to its down state.</summary>
    Down = 0,

    /// <summary>The key transitioned to its up state.</summary>
    Up = 1,
}
