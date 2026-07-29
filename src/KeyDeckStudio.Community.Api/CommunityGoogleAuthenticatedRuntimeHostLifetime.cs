using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

internal sealed class CommunityGoogleAuthenticatedRuntimeHostStopResult
{
    private CommunityGoogleAuthenticatedRuntimeHostStopResult(bool isStopped)
    {
        IsStopped = isStopped;
    }

    internal static CommunityGoogleAuthenticatedRuntimeHostStopResult
        Stopped { get; } = new(true);

    internal static CommunityGoogleAuthenticatedRuntimeHostStopResult
        DrainTimedOut { get; } = new(false);

    internal bool IsStopped { get; }

    public override string ToString() =>
        $"{nameof(CommunityGoogleAuthenticatedRuntimeHostStopResult)} {{ " +
        $"IsStopped = {IsStopped}, Runtime = [REDACTED] }}";
}

/// <summary>
/// Owns an unregistered runtime lifetime through fail-closed startup and
/// bounded shutdown observation.
/// </summary>
internal sealed class CommunityGoogleAuthenticatedRuntimeHostLifetime :
    IAsyncDisposable
{
    internal static readonly TimeSpan MaximumDrainTime =
        TimeSpan.FromSeconds(15);

    private readonly object sync = new();
    private readonly CommunityGoogleAuthenticatedRuntimeStartupLifetime
        lifetime;
    private readonly TimeSpan drainTime;
    private Task? shutdownTask;
    private int shutdownRequested;

    internal CommunityGoogleAuthenticatedRuntimeHostLifetime(
        CommunityGoogleAuthenticatedRuntimeStartupLifetime lifetime,
        TimeSpan? drainTime = null)
    {
        ArgumentNullException.ThrowIfNull(lifetime);
        var selectedDrainTime = drainTime ?? MaximumDrainTime;
        if (selectedDrainTime <= TimeSpan.Zero ||
            selectedDrainTime > MaximumDrainTime)
        {
            throw new ArgumentOutOfRangeException(
                nameof(drainTime),
                "Drain time must be positive and no greater than the " +
                "fixed maximum.");
        }

        this.lifetime = lifetime;
        this.drainTime = selectedDrainTime;
    }

    internal bool IsShutdownRequested =>
        Volatile.Read(ref shutdownRequested) != 0;

    internal async ValueTask<
        CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult> StartAsync(
            CancellationToken cancellationToken)
    {
        if (IsShutdownRequested)
        {
            return CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult
                .Closed;
        }

        try
        {
            var result = await lifetime.StartAsync(cancellationToken)
                .ConfigureAwait(false);
            if (!result.IsStarted)
            {
                await EnsureShutdownTask().ConfigureAwait(false);
                return result;
            }

            return IsShutdownRequested
                ? CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult
                    .Closed
                : result;
        }
        catch
        {
            await EnsureShutdownTask().ConfigureAwait(false);
            throw;
        }
    }

    internal ValueTask<CommunityGoogleAuthorizationPreparationResult?>
        PrepareAsync(
            CommunityGoogleBoundAuthorizationPreparationRequest request,
            CancellationToken cancellationToken) =>
        lifetime.PrepareAsync(request, cancellationToken);

    internal ValueTask<AuthenticatedSignInCompletionResult> CompleteAsync(
        CommunityGoogleCallbackRequest request,
        CancellationToken cancellationToken) =>
        lifetime.CompleteAsync(request, cancellationToken);

    internal async ValueTask<
        CommunityGoogleAuthenticatedRuntimeHostStopResult> StopAsync(
            CancellationToken cancellationToken)
    {
        var ownedShutdown = EnsureShutdownTask();
        try
        {
            await ownedShutdown.WaitAsync(drainTime, cancellationToken)
                .ConfigureAwait(false);
            return CommunityGoogleAuthenticatedRuntimeHostStopResult.Stopped;
        }
        catch (TimeoutException)
        {
            return CommunityGoogleAuthenticatedRuntimeHostStopResult
                .DrainTimedOut;
        }
    }

    public async ValueTask DisposeAsync() =>
        await EnsureShutdownTask().ConfigureAwait(false);

    public override string ToString() =>
        $"{nameof(CommunityGoogleAuthenticatedRuntimeHostLifetime)} {{ " +
        $"ShutdownRequested = {IsShutdownRequested}, " +
        $"MaximumDrain = [BOUNDED], Runtime = [REDACTED] }}";

    private Task EnsureShutdownTask()
    {
        lock (sync)
        {
            Interlocked.Exchange(ref shutdownRequested, 1);
            lifetime.RequestShutdown();
            return shutdownTask ??= lifetime.DisposeAsync().AsTask();
        }
    }
}
