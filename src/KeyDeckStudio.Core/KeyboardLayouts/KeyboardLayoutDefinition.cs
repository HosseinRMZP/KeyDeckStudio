namespace KeyDeckStudio.Core.KeyboardLayouts;

/// <summary>Defines a versioned, data-driven physical keyboard template.</summary>
/// <param name="Id">Stable template identifier.</param>
/// <param name="Name">Human-readable template name.</param>
/// <param name="Version">Positive schema/content version.</param>
/// <param name="WidthUnits">Total relative layout width.</param>
/// <param name="HeightUnits">Total relative layout height.</param>
/// <param name="Keys">Bounded key definitions.</param>
public sealed record KeyboardLayoutDefinition(
    string Id,
    string Name,
    int Version,
    double WidthUnits,
    double HeightUnits,
    IReadOnlyList<KeyboardKeyDefinition> Keys);
