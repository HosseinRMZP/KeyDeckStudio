namespace KeyDeckStudio.Core.KeyboardLayouts;

/// <summary>Accessible visual states supported by the keyboard designer.</summary>
public enum KeyVisualState
{
    /// <summary>No binding exists.</summary>
    Unassigned = 0,

    /// <summary>A binding exists.</summary>
    Assigned = 1,

    /// <summary>The physical key is currently pressed.</summary>
    Pressed = 2,

    /// <summary>The editor currently targets the key.</summary>
    Selected = 3,

    /// <summary>The key or binding is disabled.</summary>
    Disabled = 4,

    /// <summary>More than one mapping or binding conflicts.</summary>
    Conflict = 5,

    /// <summary>The binding is executing.</summary>
    Running = 6,

    /// <summary>The binding is invalid or failed.</summary>
    Error = 7,

    /// <summary>A toggle binding is on.</summary>
    ToggleOn = 8,

    /// <summary>A toggle binding is off.</summary>
    ToggleOff = 9,
}
