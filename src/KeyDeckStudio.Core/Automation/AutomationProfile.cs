namespace KeyDeckStudio.Core.Automation;

/// <summary>Defines one immutable machine-local automation configuration snapshot.</summary>
public sealed class AutomationProfile
{
    /// <summary>Current domain schema version.</summary>
    public const int CurrentVersion = 1;

    /// <summary>Largest accepted profile name.</summary>
    public const int MaximumNameLength = 64;

    /// <summary>Largest accepted layer count.</summary>
    public const int MaximumLayers = 16;

    /// <summary>Initializes one validated automation-profile snapshot.</summary>
    public AutomationProfile(
        int version,
        Guid id,
        string name,
        IEnumerable<AutomationLayer> layers,
        Guid defaultLayerId,
        Guid activeLayerId,
        long revision)
    {
        if (version != CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), "Only automation-profile version 1 is supported.");
        }

        if (id == Guid.Empty)
        {
            throw new ArgumentException("An automation-profile identifier cannot be empty.", nameof(id));
        }

        ValidateName(name);
        if (revision < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(revision), "An automation-profile revision must be positive.");
        }

        ArgumentNullException.ThrowIfNull(layers);
        var layerSnapshot = layers.ToArray();
        if (layerSnapshot.Length is < 1 or > MaximumLayers)
        {
            throw new ArgumentOutOfRangeException(nameof(layers), "An automation profile must contain one to sixteen layers.");
        }

        if (layerSnapshot.Any(layer => layer is null))
        {
            throw new ArgumentException("An automation profile cannot contain a null layer.", nameof(layers));
        }

        if (layerSnapshot.Select(layer => layer.Id).Distinct().Count() != layerSnapshot.Length ||
            layerSnapshot.Select(layer => layer.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != layerSnapshot.Length)
        {
            throw new ArgumentException("Automation-layer identifiers and names must be unique.", nameof(layers));
        }

        if (layerSnapshot.SelectMany(layer => layer.Bindings).Select(binding => binding.Id).Distinct().Count() !=
            layerSnapshot.Sum(layer => layer.Bindings.Count))
        {
            throw new ArgumentException("A binding identifier cannot belong to multiple automation layers.", nameof(layers));
        }

        var defaultLayer = layerSnapshot.SingleOrDefault(layer => layer.Id == defaultLayerId);
        var activeLayer = layerSnapshot.SingleOrDefault(layer => layer.Id == activeLayerId);
        if (defaultLayer is null || !defaultLayer.IsEnabled)
        {
            throw new ArgumentException("The default automation layer must exist and be enabled.", nameof(defaultLayerId));
        }

        if (activeLayer is null || !activeLayer.IsEnabled)
        {
            throw new ArgumentException("The active automation layer must exist and be enabled.", nameof(activeLayerId));
        }

        Version = version;
        Id = id;
        Name = name;
        Layers = Array.AsReadOnly(layerSnapshot);
        DefaultLayerId = defaultLayerId;
        ActiveLayerId = activeLayerId;
        Revision = revision;
    }

    /// <summary>Gets the schema version.</summary>
    public int Version { get; }

    /// <summary>Gets the stable local profile identifier.</summary>
    public Guid Id { get; }

    /// <summary>Gets the normalized user-facing profile name.</summary>
    public string Name { get; }

    /// <summary>Gets the immutable layer snapshot.</summary>
    public IReadOnlyList<AutomationLayer> Layers { get; }

    /// <summary>Gets the enabled fallback layer identifier.</summary>
    public Guid DefaultLayerId { get; }

    /// <summary>Gets the currently active layer identifier.</summary>
    public Guid ActiveLayerId { get; }

    /// <summary>Gets the positive optimistic-concurrency revision.</summary>
    public long Revision { get; }

    /// <summary>Attempts a fail-closed compare-and-swap layer change.</summary>
    public AutomationLayerSwitchResult SwitchLayer(Guid targetLayerId, long expectedRevision)
    {
        if (expectedRevision != Revision)
        {
            return new(AutomationLayerSwitchStatus.RevisionConflict, this);
        }

        var target = Layers.SingleOrDefault(layer => layer.Id == targetLayerId);
        if (target is null)
        {
            return new(AutomationLayerSwitchStatus.UnknownLayer, this);
        }

        if (!target.IsEnabled)
        {
            return new(AutomationLayerSwitchStatus.DisabledLayer, this);
        }

        if (target.Id == ActiveLayerId)
        {
            return new(AutomationLayerSwitchStatus.Unchanged, this);
        }

        if (Revision == long.MaxValue)
        {
            return new(AutomationLayerSwitchStatus.RevisionExhausted, this);
        }

        return new(
            AutomationLayerSwitchStatus.Switched,
            new AutomationProfile(Version, Id, Name, Layers, DefaultLayerId, target.Id, Revision + 1));
    }

    private static void ValidateName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) ||
            name.Length > MaximumNameLength ||
            !string.Equals(name, name.Trim(), StringComparison.Ordinal) ||
            name.Any(char.IsControl))
        {
            throw new ArgumentException("An automation-profile name is invalid.", nameof(name));
        }
    }
}

/// <summary>Outcome of a fail-closed local layer-switch request.</summary>
public enum AutomationLayerSwitchStatus
{
    /// <summary>The active layer changed and the revision advanced.</summary>
    Switched = 0,
    /// <summary>The requested layer was already active.</summary>
    Unchanged = 1,
    /// <summary>The caller used a stale or future revision.</summary>
    RevisionConflict = 2,
    /// <summary>The requested layer does not exist in the profile.</summary>
    UnknownLayer = 3,
    /// <summary>The requested layer exists but is disabled.</summary>
    DisabledLayer = 4,
    /// <summary>The revision cannot advance safely.</summary>
    RevisionExhausted = 5,
}

/// <summary>Returns both switch status and the resulting immutable snapshot.</summary>
public sealed record AutomationLayerSwitchResult(
    AutomationLayerSwitchStatus Status,
    AutomationProfile Snapshot);
