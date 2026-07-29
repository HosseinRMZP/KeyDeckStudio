using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Owned unregistered in-memory Google callback flow for the disabled foundation.
/// </summary>
internal sealed class CommunityGoogleAuthorizationCallbackFlowComposition :
    ICommunityGoogleAuthorizationAttemptPreparationFlow,
    ICommunityOwnedGoogleCallbackCompletionFlow,
    ICommunityGoogleDecodedCallbackFlow,
    IDisposable
{
    private readonly CommunityInMemoryProviderAuthorizationAttemptStore attemptStore;
    private readonly CommunityGoogleAuthorizationCodeExchangeComposition exchange;
    private readonly CommunityGoogleAuthorizationCallbackCoordinator coordinator;
    private readonly CommunityGoogleAuthorizationAttemptPreparer attemptPreparer;
    private int disposed;

    private CommunityGoogleAuthorizationCallbackFlowComposition(
        CommunityInMemoryProviderAuthorizationAttemptStore attemptStore,
        CommunityGoogleAuthorizationCodeExchangeComposition exchange,
        TimeProvider timeProvider,
        ICommunityGoogleAuthorizationEntropySource entropySource)
    {
        this.attemptStore = attemptStore;
        this.exchange = exchange;
        coordinator = new CommunityGoogleAuthorizationCallbackCoordinator(
            attemptStore,
            attemptStore,
            exchange);
        attemptPreparer = new CommunityGoogleAuthorizationAttemptPreparer(
            attemptStore,
            timeProvider,
            entropySource);
    }

    internal static CommunityGoogleAuthorizationCallbackFlowComposition Create(
        HttpMessageHandler tokenEndpointHandler,
        HttpMessageHandler jwksHandler,
        IProtectedConfigurationReferenceResolver resolver,
        ProtectedConfigurationReference registrationReference,
        string expectedClientId,
        TimeSpan secretResolutionTimeout,
        TimeSpan tokenRequestTimeout,
        TimeSpan jwksRequestTimeout,
        TimeProvider timeProvider,
        bool disposeHandlers = false,
        ICommunityTransientSecretBufferFactory? bufferFactory = null,
        ICommunityGoogleAuthorizationEntropySource? entropySource = null)
    {
        var store = bufferFactory is null
            ? new CommunityInMemoryProviderAuthorizationAttemptStore()
            : new CommunityInMemoryProviderAuthorizationAttemptStore(bufferFactory);
        try
        {
            var exchange =
                new CommunityGoogleAuthorizationCodeExchangeComposition(
                    tokenEndpointHandler,
                    jwksHandler,
                    resolver,
                    registrationReference,
                    expectedClientId,
                    secretResolutionTimeout,
                    tokenRequestTimeout,
                    jwksRequestTimeout,
                    timeProvider,
                    disposeHandlers);
            return new CommunityGoogleAuthorizationCallbackFlowComposition(
                store,
                exchange,
                timeProvider,
                entropySource ?? CommunityGoogleAuthorizationEntropySource.Instance);
        }
        catch
        {
            store.Dispose();
            throw;
        }
    }

    internal static CommunityGoogleAuthorizationCallbackFlowComposition CreateDefault(
        IProtectedConfigurationReferenceResolver resolver,
        ProtectedConfigurationReference registrationReference,
        string expectedClientId,
        TimeSpan secretResolutionTimeout,
        TimeSpan tokenRequestTimeout,
        TimeSpan jwksRequestTimeout,
        TimeProvider? timeProvider = null,
        ICommunityGoogleAuthorizationEntropySource? entropySource = null)
    {
        var effectiveTimeProvider = timeProvider ?? TimeProvider.System;
        var store = new CommunityInMemoryProviderAuthorizationAttemptStore();
        try
        {
            var exchange =
                CommunityGoogleAuthorizationCodeExchangeComposition.CreateDefault(
                    resolver,
                    registrationReference,
                    expectedClientId,
                    secretResolutionTimeout,
                    tokenRequestTimeout,
                    jwksRequestTimeout,
                    effectiveTimeProvider);
            return new CommunityGoogleAuthorizationCallbackFlowComposition(
                store,
                exchange,
                effectiveTimeProvider,
                entropySource ?? CommunityGoogleAuthorizationEntropySource.Instance);
        }
        catch
        {
            store.Dispose();
            throw;
        }
    }

    internal CommunityGoogleAuthorizationPreparationResult? PrepareAttempt(
        CommunityGoogleAuthorizationPreparationRequest request)
    {
        ObjectDisposedException.ThrowIf(
            Volatile.Read(ref disposed) != 0,
            this);
        return attemptPreparer.Prepare(request);
    }

    ValueTask<CommunityGoogleAuthorizationPreparationResult?>
        ICommunityGoogleAuthorizationAttemptPreparationFlow.PrepareAsync(
            CommunityGoogleAuthorizationPreparationRequest request,
            CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(PrepareAttempt(request));
    }

    internal bool TryAddAttempt(
        ProviderAuthorizationAttemptState state,
        ReadOnlySpan<byte> providerPkceVerifier)
    {
        ObjectDisposedException.ThrowIf(
            Volatile.Read(ref disposed) != 0,
            this);
        return attemptStore.TryAdd(state, providerPkceVerifier);
    }

    internal bool TryAddAttempt(
        ProviderAuthorizationAttemptState state,
        ReadOnlySpan<byte> providerPkceVerifier,
        ProtectedConfigurationSecret callbackCorrelationReference)
    {
        ObjectDisposedException.ThrowIf(
            Volatile.Read(ref disposed) != 0,
            this);
        return attemptStore.TryAdd(
            state,
            providerPkceVerifier,
            callbackCorrelationReference);
    }

    internal ValueTask<CommunityGoogleCallbackCompletionResult> CompleteAsync(
        CommunityGoogleAuthorizationCallback callback,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(
            Volatile.Read(ref disposed) != 0,
            this);
        return coordinator.CompleteAsync(callback, observedAt, cancellationToken);
    }

    ValueTask<CommunityGoogleCallbackCompletionResult>
        ICommunityOwnedGoogleCallbackCompletionFlow.CompleteAsync(
            CommunityGoogleAuthorizationCallback callback,
            DateTimeOffset observedAt,
            CancellationToken cancellationToken) =>
        CompleteAsync(callback, observedAt, cancellationToken);

    internal async ValueTask<CommunityGoogleCallbackCompletionResult>
        CompleteDecodedQueryAsync(
            ProtectedConfigurationSecret callbackCorrelationReference,
            IReadOnlyList<KeyValuePair<string, string?>> parameters,
            DateTimeOffset observedAt,
            CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(
            Volatile.Read(ref disposed) != 0,
            this);
        ArgumentNullException.ThrowIfNull(callbackCorrelationReference);
        ArgumentNullException.ThrowIfNull(parameters);
        CommunityGoogleCallbackCorrelationResult correlation;
        try
        {
            correlation = await attemptStore.ResolveAsync(
                callbackCorrelationReference,
                observedAt,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return Failed();
        }

        if (correlation.Status != CommunityGoogleCallbackCorrelationStatus.Resolved ||
            correlation.AuthorizationAttemptId is null ||
            !CommunityGoogleAuthorizationCallbackQueryParser.TryParse(
                correlation.AuthorizationAttemptId.Value,
                parameters,
                out var callback) ||
            callback is null)
        {
            return Failed();
        }

        return await coordinator.CompleteAsync(
            callback,
            observedAt,
            cancellationToken).ConfigureAwait(false);
    }

    ValueTask<CommunityGoogleCallbackCompletionResult>
        ICommunityGoogleDecodedCallbackFlow.CompleteDecodedQueryAsync(
            ProtectedConfigurationSecret callbackCorrelationReference,
            IReadOnlyList<KeyValuePair<string, string?>> parameters,
            DateTimeOffset observedAt,
            CancellationToken cancellationToken) =>
        CompleteDecodedQueryAsync(
            callbackCorrelationReference,
            parameters,
            observedAt,
            cancellationToken);

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 0)
        {
            attemptStore.Dispose();
            exchange.Dispose();
        }
    }

    private static CommunityGoogleCallbackCompletionResult Failed() =>
        new(CommunityGoogleCallbackCompletionStatus.Failed, null);
}
