namespace KeyDeckStudio.Community.Api;

/// <summary>Reads one bounded non-secret runtime readiness snapshot.</summary>
public interface ICommunityApiRuntimeReadinessSource
{
    /// <summary>Reads one snapshot while honoring caller cancellation.</summary>
    /// <param name="cancellationToken">The caller-owned cancellation token.</param>
    /// <returns>The non-secret runtime evidence.</returns>
    ValueTask<CommunityApiRuntimeReadinessEvidence> ReadAsync(
        CancellationToken cancellationToken);
}

/// <summary>The production-safe source used until real dependency probes are reviewed.</summary>
public sealed class UnavailableCommunityApiRuntimeReadinessSource :
    ICommunityApiRuntimeReadinessSource
{
    private UnavailableCommunityApiRuntimeReadinessSource()
    {
    }

    /// <summary>Gets the stateless singleton instance.</summary>
    public static UnavailableCommunityApiRuntimeReadinessSource Instance { get; } = new();

    /// <inheritdoc />
    public ValueTask<CommunityApiRuntimeReadinessEvidence> ReadAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(CommunityApiRuntimeReadinessEvidence.Unavailable);
    }
}

/// <summary>Enforces a hard timeout around one readiness-source operation.</summary>
public static class CommunityApiRuntimeReadinessReader
{
    /// <summary>The longest permitted source read.</summary>
    public static readonly TimeSpan MaximumReadTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Reads one snapshot; timeout fails closed while caller cancellation propagates.</summary>
    /// <param name="source">The readiness source.</param>
    /// <param name="timeout">A positive timeout no longer than five seconds.</param>
    /// <param name="cancellationToken">The caller-owned cancellation token.</param>
    /// <returns>The source result, or unavailable evidence after an internal timeout.</returns>
    public static async ValueTask<CommunityApiRuntimeReadinessEvidence> ReadAsync(
        ICommunityApiRuntimeReadinessSource source,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (timeout <= TimeSpan.Zero || timeout > MaximumReadTimeout)
        {
            throw new ArgumentOutOfRangeException(
                nameof(timeout),
                timeout,
                "Read timeout must be positive and no longer than five seconds.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linkedCancellation.CancelAfter(timeout);
        try
        {
            return await source.ReadAsync(linkedCancellation.Token)
                .AsTask()
                .WaitAsync(linkedCancellation.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return CommunityApiRuntimeReadinessEvidence.Unavailable;
        }
    }
}
