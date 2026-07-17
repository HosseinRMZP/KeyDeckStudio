namespace KeyDeckStudio.Core.Input;

/// <summary>
/// Describes modifier state captured with a normalized keyboard event.
/// </summary>
[Flags]
public enum KeyModifiers
{
    /// <summary>No modifier is active.</summary>
    None = 0,

    /// <summary>One or more Shift keys are active.</summary>
    Shift = 1 << 0,

    /// <summary>One or more Control keys are active.</summary>
    Control = 1 << 1,

    /// <summary>One or more Alt keys are active.</summary>
    Alt = 1 << 2,

    /// <summary>One or more Windows keys are active.</summary>
    Windows = 1 << 3,

    /// <summary>Num Lock is active.</summary>
    NumLock = 1 << 4,
}
