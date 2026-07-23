using KeyDeckStudio.Core.Media;

namespace KeyDeckStudio.Application.Media;

/// <summary>Coordinates one cancellable inert media-preview preparation at a time.</summary>
public sealed class LocalMediaPreviewCoordinator(ILocalMediaPreviewSource source) : IDisposable
{
    private readonly object sync = new();
    private CancellationTokenSource? activeCancellation;
    private long generation;
    private LocalMediaPreviewSnapshot current = LocalMediaPreviewSnapshot.None;
    private bool disposed;

    /// <summary>Gets the latest authoritative preparation state.</summary>
    public LocalMediaPreviewSnapshot Current
    {
        get
        {
            lock (sync)
            {
                return current;
            }
        }
    }

    /// <summary>Cancels any earlier preparation and resolves one new opaque media reference.</summary>
    public async Task<LocalMediaPreviewPreparationResult> PrepareAsync(
        string referenceId,
        LocalMediaKind expectedKind,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(referenceId);
        if (!Enum.IsDefined(expectedKind))
        {
            throw new ArgumentOutOfRangeException(nameof(expectedKind), expectedKind, null);
        }

        CancellationTokenSource previousCancellation;
        CancellationTokenSource currentCancellation;
        long currentGeneration;
        Guid sessionId;
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            previousCancellation = activeCancellation ?? new CancellationTokenSource();
            currentCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            activeCancellation = currentCancellation;
            currentGeneration = ++generation;
            sessionId = Guid.NewGuid();
            current = new LocalMediaPreviewSnapshot(
                LocalMediaPreviewState.Preparing,
                sessionId,
                expectedKind);
        }

        previousCancellation.Cancel();
        previousCancellation.Dispose();

        try
        {
            var resolution = await source.ResolveAsync(
                referenceId,
                expectedKind,
                currentCancellation.Token).ConfigureAwait(false);
            var result = ToPreparationResult(sessionId, expectedKind, resolution);
            lock (sync)
            {
                if (disposed || generation != currentGeneration || activeCancellation != currentCancellation)
                {
                    return LocalMediaPreviewPreparationResult.Superseded(sessionId, expectedKind);
                }

                current = ToSnapshot(result);
                return result;
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return LocalMediaPreviewPreparationResult.Superseded(sessionId, expectedKind);
        }
        catch (OperationCanceledException)
        {
            ClearIfCurrent(currentGeneration, currentCancellation);
            throw;
        }
        catch
        {
            ClearIfCurrent(currentGeneration, currentCancellation);
            throw;
        }
        finally
        {
            lock (sync)
            {
                if (activeCancellation != currentCancellation)
                {
                    currentCancellation.Dispose();
                }
            }
        }
    }

    /// <summary>Cancels preparation and clears the current inert preview session.</summary>
    public void Stop()
    {
        CancellationTokenSource? cancellation;
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            cancellation = activeCancellation;
            activeCancellation = null;
            generation++;
            current = LocalMediaPreviewSnapshot.None;
        }

        cancellation?.Cancel();
        cancellation?.Dispose();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        CancellationTokenSource? cancellation;
        lock (sync)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            cancellation = activeCancellation;
            activeCancellation = null;
            generation++;
            current = LocalMediaPreviewSnapshot.None;
        }

        cancellation?.Cancel();
        cancellation?.Dispose();
    }

    private void ClearIfCurrent(long expectedGeneration, CancellationTokenSource expectedCancellation)
    {
        lock (sync)
        {
            if (!disposed && generation == expectedGeneration && activeCancellation == expectedCancellation)
            {
                activeCancellation = null;
                current = LocalMediaPreviewSnapshot.None;
            }
        }

        expectedCancellation.Dispose();
    }

    private static LocalMediaPreviewPreparationResult ToPreparationResult(
        Guid sessionId,
        LocalMediaKind expectedKind,
        LocalMediaPreviewResolution resolution)
    {
        if (!Enum.IsDefined(resolution.Status) || !Enum.IsDefined(resolution.Kind))
        {
            return LocalMediaPreviewPreparationResult.Stale(sessionId, expectedKind);
        }

        if (resolution.Status == LocalMediaPreviewResolutionStatus.Ready &&
            (resolution.Kind != expectedKind ||
             resolution.Asset is null ||
             resolution.Asset.Kind != expectedKind ||
             string.IsNullOrWhiteSpace(resolution.ControlledLocalPath)))
        {
            return LocalMediaPreviewPreparationResult.Stale(sessionId, expectedKind);
        }

        return resolution.Status switch
        {
            LocalMediaPreviewResolutionStatus.Ready => new LocalMediaPreviewPreparationResult(
                LocalMediaPreviewPreparationStatus.Ready,
                sessionId,
                expectedKind,
                resolution.Asset,
                resolution.ControlledLocalPath),
            LocalMediaPreviewResolutionStatus.NotFound =>
                LocalMediaPreviewPreparationResult.NotFound(sessionId, expectedKind),
            LocalMediaPreviewResolutionStatus.TypeMismatch =>
                LocalMediaPreviewPreparationResult.TypeMismatch(sessionId, expectedKind),
            _ => LocalMediaPreviewPreparationResult.Stale(sessionId, expectedKind),
        };
    }

    private static LocalMediaPreviewSnapshot ToSnapshot(LocalMediaPreviewPreparationResult result) =>
        new(
            result.Status == LocalMediaPreviewPreparationStatus.Ready
                ? LocalMediaPreviewState.Ready
                : LocalMediaPreviewState.Unavailable,
            result.SessionId,
            result.Kind,
            result.Asset,
            result.ControlledLocalPath);
}

/// <summary>Authoritative state of the inert preview coordinator.</summary>
public sealed record LocalMediaPreviewSnapshot(
    LocalMediaPreviewState State,
    Guid? SessionId = null,
    LocalMediaKind? Kind = null,
    LocalMediaAsset? Asset = null,
    string? ControlledLocalPath = null)
{
    /// <summary>Empty preview state.</summary>
    public static LocalMediaPreviewSnapshot None { get; } = new(LocalMediaPreviewState.None);
}

/// <summary>Closed preview coordinator states.</summary>
public enum LocalMediaPreviewState
{
    /// <summary>No preview is prepared.</summary>
    None = 0,

    /// <summary>One validated source is being resolved.</summary>
    Preparing = 1,

    /// <summary>Validated preview data is ready for a future consumer.</summary>
    Ready = 2,

    /// <summary>The requested source could not be prepared safely.</summary>
    Unavailable = 3,
}

/// <summary>Outcome of one preview preparation request.</summary>
public sealed record LocalMediaPreviewPreparationResult(
    LocalMediaPreviewPreparationStatus Status,
    Guid SessionId,
    LocalMediaKind Kind,
    LocalMediaAsset? Asset = null,
    string? ControlledLocalPath = null)
{
    internal static LocalMediaPreviewPreparationResult NotFound(Guid id, LocalMediaKind kind) =>
        new(LocalMediaPreviewPreparationStatus.NotFound, id, kind);

    internal static LocalMediaPreviewPreparationResult Stale(Guid id, LocalMediaKind kind) =>
        new(LocalMediaPreviewPreparationStatus.Stale, id, kind);

    internal static LocalMediaPreviewPreparationResult TypeMismatch(Guid id, LocalMediaKind kind) =>
        new(LocalMediaPreviewPreparationStatus.TypeMismatch, id, kind);

    internal static LocalMediaPreviewPreparationResult Superseded(Guid id, LocalMediaKind kind) =>
        new(LocalMediaPreviewPreparationStatus.Superseded, id, kind);
}

/// <summary>Closed preparation outcomes.</summary>
public enum LocalMediaPreviewPreparationStatus
{
    /// <summary>Validated controlled preview data is ready.</summary>
    Ready = 0,

    /// <summary>The opaque reference was not found.</summary>
    NotFound = 1,

    /// <summary>The imported bytes or metadata no longer match.</summary>
    Stale = 2,

    /// <summary>The reference belongs to another media kind.</summary>
    TypeMismatch = 3,

    /// <summary>A newer preparation or explicit stop replaced this request.</summary>
    Superseded = 4,
}
