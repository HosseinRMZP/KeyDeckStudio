using KeyDeckStudio.Core.KeyboardLayouts;

namespace KeyDeckStudio.Application.Abstractions;

/// <summary>Loads validated built-in keyboard layout templates.</summary>
public interface IKeyboardLayoutRepository
{
    /// <summary>Gets every enabled built-in template.</summary>
    Task<IReadOnlyList<KeyboardLayoutDefinition>> GetBuiltInAsync(CancellationToken cancellationToken);

    /// <summary>Gets one built-in template by identifier.</summary>
    Task<KeyboardLayoutDefinition?> GetByIdAsync(string layoutId, CancellationToken cancellationToken);
}
