namespace KeyDeckStudio.Core.KeyboardLayouts;

/// <summary>Logical visual group for a physical key.</summary>
public enum KeyboardKeyGroup
{
    /// <summary>Main alphanumeric block.</summary>
    Alphanumeric = 0,

    /// <summary>Function-key row.</summary>
    Function = 1,

    /// <summary>Navigation and arrow cluster.</summary>
    Navigation = 2,

    /// <summary>Numeric keypad cluster.</summary>
    Numpad = 3,

    /// <summary>Modifier key.</summary>
    Modifier = 4,

    /// <summary>System or editing key.</summary>
    System = 5,

    /// <summary>Unknown or custom group.</summary>
    Other = 6,
}
