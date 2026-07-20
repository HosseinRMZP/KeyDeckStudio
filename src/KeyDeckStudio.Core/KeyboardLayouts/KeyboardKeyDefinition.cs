namespace KeyDeckStudio.Core.KeyboardLayouts;

/// <summary>Defines one physical key in a versioned keyboard layout.</summary>
/// <param name="Id">Stable layout-local key identifier.</param>
/// <param name="Label">Primary keycap label.</param>
/// <param name="SecondaryLabel">Optional secondary keycap label.</param>
/// <param name="ScanCode">Physical scan code used for binding identity.</param>
/// <param name="VirtualKeys">Allowed virtual-key values for this physical key.</param>
/// <param name="IsExtended">Whether the E0/E1 extended flag is required.</param>
/// <param name="Row">Logical row.</param>
/// <param name="Column">Logical column.</param>
/// <param name="Width">Relative key width.</param>
/// <param name="Height">Relative key height.</param>
/// <param name="XOffset">Additional relative horizontal offset.</param>
/// <param name="YOffset">Additional relative vertical offset.</param>
/// <param name="Group">Visual key group.</param>
/// <param name="NumLockBehavior">Num Lock behavior for display and matching.</param>
/// <param name="IsSupported">Whether the key can be bound by this version.</param>
public sealed record KeyboardKeyDefinition(
    string Id,
    string Label,
    string? SecondaryLabel,
    ushort ScanCode,
    IReadOnlyList<ushort> VirtualKeys,
    bool IsExtended,
    double Row,
    double Column,
    double Width,
    double Height,
    double XOffset,
    double YOffset,
    KeyboardKeyGroup Group,
    NumLockBehavior NumLockBehavior,
    bool IsSupported = true);
