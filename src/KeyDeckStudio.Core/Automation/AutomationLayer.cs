using KeyDeckStudio.Core.Bindings;

namespace KeyDeckStudio.Core.Automation;

/// <summary>Defines one bounded local layer of device-scoped key bindings.</summary>
public sealed class AutomationLayer
{
    /// <summary>Largest accepted layer name.</summary>
    public const int MaximumNameLength = 64;

    /// <summary>Largest accepted binding count in one layer.</summary>
    public const int MaximumBindings = 256;

    /// <summary>Initializes one immutable automation layer.</summary>
    public AutomationLayer(Guid id, string name, IEnumerable<KeyBinding> bindings, bool isEnabled = true)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("An automation-layer identifier cannot be empty.", nameof(id));
        }

        ValidateName(name);
        ArgumentNullException.ThrowIfNull(bindings);
        var bindingSnapshot = bindings.ToArray();
        if (bindingSnapshot.Length > MaximumBindings)
        {
            throw new ArgumentOutOfRangeException(nameof(bindings), "An automation layer contains too many bindings.");
        }

        if (bindingSnapshot.Any(binding => binding is null))
        {
            throw new ArgumentException("An automation layer cannot contain a null binding.", nameof(bindings));
        }

        if (bindingSnapshot.Select(binding => binding.Id).Distinct().Count() != bindingSnapshot.Length)
        {
            throw new ArgumentException("Binding identifiers must be unique within an automation layer.", nameof(bindings));
        }

        if (bindingSnapshot
            .GroupBy(binding => (binding.DeviceId, binding.Trigger.ScanCode, binding.Trigger.IsExtended))
            .Any(group => group.Count() > 1))
        {
            throw new ArgumentException(
                "An automation layer may contain only one binding for each device and physical key.",
                nameof(bindings));
        }

        Id = id;
        Name = name;
        Bindings = Array.AsReadOnly(bindingSnapshot);
        IsEnabled = isEnabled;
    }

    /// <summary>Gets the stable layer identifier.</summary>
    public Guid Id { get; }

    /// <summary>Gets the normalized user-facing layer name.</summary>
    public string Name { get; }

    /// <summary>Gets the immutable binding snapshot.</summary>
    public IReadOnlyList<KeyBinding> Bindings { get; }

    /// <summary>Gets whether this layer may become active.</summary>
    public bool IsEnabled { get; }

    private static void ValidateName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) ||
            name.Length > MaximumNameLength ||
            !string.Equals(name, name.Trim(), StringComparison.Ordinal) ||
            name.Any(char.IsControl))
        {
            throw new ArgumentException("An automation-layer name is invalid.", nameof(name));
        }
    }
}
