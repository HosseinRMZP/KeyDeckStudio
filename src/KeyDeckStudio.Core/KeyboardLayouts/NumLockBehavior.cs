namespace KeyDeckStudio.Core.KeyboardLayouts;

/// <summary>Describes how Num Lock affects a visual key.</summary>
public enum NumLockBehavior
{
    /// <summary>The key is independent of Num Lock.</summary>
    None = 0,

    /// <summary>The key toggles Num Lock.</summary>
    Toggles = 1,

    /// <summary>The same physical key emits numeric or navigation virtual keys.</summary>
    NumericOrNavigation = 2,

    /// <summary>The key is a numpad operator whose identity is stable across Num Lock.</summary>
    Operator = 3,
}
