using KeyDeckStudio.Core.Bindings;

namespace KeyDeckStudio.Application.Abstractions;

/// <summary>
/// Persists and queries Phase 1 key bindings without exposing storage details.
/// </summary>
public interface IBindingRepository
{
    /// <summary>
    /// Gets a bounded collection of bindings for one exact device identifier.
    /// </summary>
    /// <param name="deviceId">Stable device identifier.</param>
    /// <param name="maximumCount">Maximum number of bindings to return.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The device's bindings, up to <paramref name="maximumCount"/> items.</returns>
    Task<IReadOnlyList<KeyBinding>> GetForDeviceAsync(
        string deviceId,
        int maximumCount,
        CancellationToken cancellationToken);

    /// <summary>
    /// Inserts or replaces a binding by its identifier.
    /// </summary>
    /// <param name="binding">Binding to persist.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that represents the operation.</returns>
    Task UpsertAsync(KeyBinding binding, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes a binding by identifier.
    /// </summary>
    /// <param name="bindingId">Binding identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><see langword="true"/> when a binding was removed.</returns>
    Task<bool> DeleteAsync(Guid bindingId, CancellationToken cancellationToken);
}
