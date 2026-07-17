using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Application.Input;

/// <summary>
/// Decouples the lightweight Raw Input callback from asynchronous event processing.
/// </summary>
public interface IKeyEventBuffer
{
    /// <summary>Gets the fixed maximum number of buffered events.</summary>
    int Capacity { get; }

    /// <summary>Attempts to enqueue without blocking the input callback.</summary>
    /// <param name="keyEvent">Normalized event to enqueue.</param>
    /// <returns><see langword="false"/> when the bounded buffer is full or completed.</returns>
    bool TryEnqueue(NormalizedKeyEvent keyEvent);

    /// <summary>Asynchronously reads the next event.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The next buffered event.</returns>
    ValueTask<NormalizedKeyEvent> DequeueAsync(CancellationToken cancellationToken);
}
