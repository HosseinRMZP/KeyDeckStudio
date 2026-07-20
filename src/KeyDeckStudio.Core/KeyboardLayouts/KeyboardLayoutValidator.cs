namespace KeyDeckStudio.Core.KeyboardLayouts;

/// <summary>Validates untrusted or embedded keyboard-layout definitions.</summary>
public static class KeyboardLayoutValidator
{
    /// <summary>Maximum keys accepted in one template.</summary>
    public const int MaximumKeys = 256;

    /// <summary>Validates a complete layout and throws on ambiguous or unsafe data.</summary>
    /// <param name="layout">Layout to validate.</param>
    /// <exception cref="InvalidDataException">The layout is invalid or ambiguous.</exception>
    public static void Validate(KeyboardLayoutDefinition layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ValidateText(layout.Id, 64, "layout identifier");
        ValidateText(layout.Name, 120, "layout name");

        if (layout.Version != 1)
        {
            throw new InvalidDataException("Only keyboard-layout version 1 is supported.");
        }

        if (!IsFinitePositive(layout.WidthUnits, 64) || !IsFinitePositive(layout.HeightUnits, 32))
        {
            throw new InvalidDataException("Keyboard-layout dimensions are invalid.");
        }

        if (layout.Keys is null || layout.Keys.Count is < 1 or > MaximumKeys)
        {
            throw new InvalidDataException("Keyboard-layout key count is invalid.");
        }

        var identifiers = new HashSet<string>(StringComparer.Ordinal);
        var physicalMappings = new HashSet<(ushort ScanCode, bool IsExtended)>();
        foreach (var key in layout.Keys)
        {
            ArgumentNullException.ThrowIfNull(key);
            ValidateText(key.Id, 64, "key identifier");
            ValidateText(key.Label, 24, "key label");
            if (key.SecondaryLabel is { Length: > 24 })
            {
                throw new InvalidDataException("A secondary key label is too long.");
            }

            if (!identifiers.Add(key.Id))
            {
                throw new InvalidDataException($"Duplicate keyboard key identifier: {key.Id}.");
            }

            if (!Enum.IsDefined(key.Group) || !Enum.IsDefined(key.NumLockBehavior))
            {
                throw new InvalidDataException("A keyboard key contains an unknown enum value.");
            }

            if (!double.IsFinite(key.Row) || !double.IsFinite(key.Column) ||
                !double.IsFinite(key.XOffset) || !double.IsFinite(key.YOffset) ||
                key.Row < 0 || key.Column < 0 || key.XOffset < 0 || key.YOffset < 0 ||
                !IsFinitePositive(key.Width, 12) || !IsFinitePositive(key.Height, 8) ||
                key.Column + key.XOffset + key.Width > layout.WidthUnits + 0.001 ||
                key.Row + key.YOffset + key.Height > layout.HeightUnits + 0.001)
            {
                throw new InvalidDataException($"Keyboard key '{key.Id}' has invalid geometry.");
            }

            if (!key.IsSupported)
            {
                continue;
            }

            if (key.ScanCode == 0 || key.VirtualKeys is null ||
                key.VirtualKeys.Count is < 1 or > 8 || key.VirtualKeys.Any(value => value == 0))
            {
                throw new InvalidDataException($"Keyboard key '{key.Id}' has an invalid raw-input mapping.");
            }

            if (key.VirtualKeys.Distinct().Count() != key.VirtualKeys.Count)
            {
                throw new InvalidDataException($"Keyboard key '{key.Id}' contains duplicate virtual keys.");
            }

            if (!physicalMappings.Add((key.ScanCode, key.IsExtended)))
            {
                throw new InvalidDataException(
                    $"Duplicate scan/extended mapping for keyboard key '{key.Id}'.");
            }
        }
    }

    private static bool IsFinitePositive(double value, double maximum) =>
        double.IsFinite(value) && value > 0 && value <= maximum;

    private static void ValidateText(string? value, int maximumLength, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maximumLength)
        {
            throw new InvalidDataException($"The {fieldName} is missing or too long.");
        }
    }
}
