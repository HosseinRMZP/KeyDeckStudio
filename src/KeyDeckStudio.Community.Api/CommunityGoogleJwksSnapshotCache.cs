namespace KeyDeckStudio.Community.Api;

/// <summary>Closed outcomes from a future Google JWKS document source.</summary>
internal enum CommunityGoogleJwksSourceStatus
{
    Succeeded = 0,
    Unavailable = 1,
}

/// <summary>Owned immutable copy of one bounded JWKS source result.</summary>
internal sealed class CommunityGoogleJwksSourceResult
{
    private const int MaximumDocumentBytes = 65_536;
    private readonly byte[]? document;

    internal CommunityGoogleJwksSourceResult(
        CommunityGoogleJwksSourceStatus status,
        ReadOnlySpan<byte> document,
        TimeSpan freshFor)
    {
        if (document.Length > MaximumDocumentBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(document));
        }

        Status = status;
        this.document = document.IsEmpty ? null : document.ToArray();
        FreshFor = freshFor;
    }

    internal CommunityGoogleJwksSourceStatus Status { get; }

    internal TimeSpan FreshFor { get; }

    internal int DocumentLength => document?.Length ?? 0;

    internal void CopyDocumentTo(Span<byte> destination)
    {
        var current = document ??
            throw new InvalidOperationException("JWKS document is unavailable.");
        if (destination.Length < current.Length)
        {
            throw new ArgumentException("Destination is too small.", nameof(destination));
        }

        current.CopyTo(destination);
    }

    public override string ToString() =>
        $"{nameof(CommunityGoogleJwksSourceResult)} {{ Status = {Status}, " +
        $"Document = {(document is null ? "[MISSING]" : "[REDACTED]")}, " +
        $"FreshFor = {FreshFor} }}";
}

/// <summary>
/// Unregistered source seam. A future HTTP source must enforce HTTPS, timeout,
/// cancellation, redirect and response-size policies before returning.
/// </summary>
internal interface ICommunityGoogleJwksSource
{
    ValueTask<CommunityGoogleJwksSourceResult> FetchAsync(
        CancellationToken cancellationToken);
}

/// <summary>Closed cache lookup outcomes.</summary>
internal enum CommunityGoogleJwksCacheStatus
{
    Available = 0,
    Unavailable = 1,
}

/// <summary>Immutable cache lookup result with no raw JWKS bytes.</summary>
internal sealed record CommunityGoogleJwksCacheResult(
    CommunityGoogleJwksCacheStatus Status,
    CommunityGoogleJwksSnapshot? Snapshot);

/// <summary>
/// Bounded fail-closed cache with one shared refresh for concurrent callers.
/// </summary>
internal sealed class CommunityGoogleJwksSnapshotCache
{
    internal static readonly TimeSpan MinimumFreshness = TimeSpan.FromMinutes(1);
    internal static readonly TimeSpan MaximumFreshness = TimeSpan.FromHours(24);

    private readonly object sync = new();
    private readonly ICommunityGoogleJwksSource source;
    private readonly TimeProvider timeProvider;
    private CacheEntry? cached;
    private Task<CommunityGoogleJwksCacheResult>? inFlightRefresh;
    private DateTimeOffset lastObservedAt = DateTimeOffset.MinValue;

    internal CommunityGoogleJwksSnapshotCache(
        ICommunityGoogleJwksSource source,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(timeProvider);
        this.source = source;
        this.timeProvider = timeProvider;
    }

    internal async ValueTask<CommunityGoogleJwksCacheResult> GetAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var observedAt = timeProvider.GetUtcNow().ToUniversalTime();
        Task<CommunityGoogleJwksCacheResult> refresh;
        TaskCompletionSource<CommunityGoogleJwksCacheResult>? refreshCompletion = null;
        lock (sync)
        {
            if (observedAt > lastObservedAt)
            {
                lastObservedAt = observedAt;
            }

            observedAt = lastObservedAt;
            if (cached is not null &&
                observedAt >= cached.LoadedAt &&
                observedAt < cached.ExpiresAt)
            {
                return Available(cached.Snapshot);
            }

            if (inFlightRefresh is null)
            {
                refreshCompletion =
                    new TaskCompletionSource<CommunityGoogleJwksCacheResult>(
                        TaskCreationOptions.RunContinuationsAsynchronously);
                inFlightRefresh = refreshCompletion.Task;
            }

            refresh = inFlightRefresh;
        }

        if (refreshCompletion is not null)
        {
            _ = CompleteRefreshAsync(refreshCompletion);
        }

        return await refresh.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task CompleteRefreshAsync(
        TaskCompletionSource<CommunityGoogleJwksCacheResult> completion)
    {
        CommunityGoogleJwksCacheResult result;
        try
        {
            result = await RefreshAsync().ConfigureAwait(false);
        }
        catch
        {
            result = Unavailable();
        }

        completion.TrySetResult(result);
        lock (sync)
        {
            if (ReferenceEquals(inFlightRefresh, completion.Task))
            {
                inFlightRefresh = null;
            }
        }
    }

    private async Task<CommunityGoogleJwksCacheResult> RefreshAsync()
    {
        CommunityGoogleJwksSourceResult sourceResult;
        try
        {
            sourceResult = await source.FetchAsync(CancellationToken.None)
                .ConfigureAwait(false);
            Validate(sourceResult);
        }
        catch
        {
            return Unavailable();
        }

        if (sourceResult.Status != CommunityGoogleJwksSourceStatus.Succeeded)
        {
            return Unavailable();
        }

        var document = new byte[sourceResult.DocumentLength];
        try
        {
            sourceResult.CopyDocumentTo(document);
            if (!CommunityGoogleJwksSnapshot.TryParse(document, out var snapshot) ||
                snapshot is null)
            {
                return Unavailable();
            }

            lock (sync)
            {
                var current = timeProvider.GetUtcNow().ToUniversalTime();
                if (current > lastObservedAt)
                {
                    lastObservedAt = current;
                }

                DateTimeOffset expiresAt;
                try
                {
                    expiresAt = lastObservedAt.Add(sourceResult.FreshFor);
                }
                catch (ArgumentOutOfRangeException)
                {
                    return Unavailable();
                }

                cached = new CacheEntry(snapshot, lastObservedAt, expiresAt);
            }

            return Available(snapshot);
        }
        finally
        {
            Array.Clear(document);
        }
    }

    private static void Validate(CommunityGoogleJwksSourceResult value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!Enum.IsDefined(value.Status))
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Unknown JWKS source status.");
        }

        var succeeded = value.Status == CommunityGoogleJwksSourceStatus.Succeeded;
        if (succeeded != (value.DocumentLength > 0) ||
            succeeded && (
                value.FreshFor < MinimumFreshness ||
                value.FreshFor > MaximumFreshness) ||
            !succeeded && value.FreshFor != TimeSpan.Zero)
        {
            throw new ArgumentException("JWKS source result is inconsistent.", nameof(value));
        }
    }

    private static CommunityGoogleJwksCacheResult Available(
        CommunityGoogleJwksSnapshot snapshot) =>
        new(CommunityGoogleJwksCacheStatus.Available, snapshot);

    private static CommunityGoogleJwksCacheResult Unavailable() =>
        new(CommunityGoogleJwksCacheStatus.Unavailable, null);

    private sealed record CacheEntry(
        CommunityGoogleJwksSnapshot Snapshot,
        DateTimeOffset LoadedAt,
        DateTimeOffset ExpiresAt);
}

/// <summary>JWKS verifier using only a fresh snapshot from the bounded cache.</summary>
internal sealed class CommunityGoogleCachedJwksIdTokenVerifier
    : ICommunityGoogleJwksIdTokenVerifier
{
    private readonly CommunityGoogleJwksSnapshotCache cache;

    internal CommunityGoogleCachedJwksIdTokenVerifier(
        CommunityGoogleJwksSnapshotCache cache)
    {
        ArgumentNullException.ThrowIfNull(cache);
        this.cache = cache;
    }

    public async ValueTask<CommunityGoogleIdTokenVerificationResult> VerifyAsync(
        CommunityGoogleIdTokenVerificationRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            CommunityGoogleTokenVerificationPolicy.Validate(request);
        }
        catch (ArgumentException)
        {
            return Rejected();
        }

        var lookup = await cache.GetAsync(cancellationToken).ConfigureAwait(false);
        if (lookup.Status != CommunityGoogleJwksCacheStatus.Available ||
            lookup.Snapshot is null)
        {
            return new CommunityGoogleIdTokenVerificationResult(
                CommunityGoogleIdTokenVerificationStatus.Unavailable,
                null);
        }

        return await new CommunityGoogleRs256IdTokenVerifier(lookup.Snapshot)
            .VerifyAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private static CommunityGoogleIdTokenVerificationResult Rejected() =>
        new(CommunityGoogleIdTokenVerificationStatus.Rejected, null);
}
