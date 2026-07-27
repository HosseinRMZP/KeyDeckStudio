using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Owned unregistered in-memory Google callback flow for the disabled foundation.
/// </summary>
internal sealed class CommunityGoogleAuthorizationCallbackFlowComposition :
    IDisposable
{
    private readonly CommunityInMemoryProviderAuthorizationAttemptStore attemptStore;
    private readonly CommunityGoogleAuthorizationCodeExchangeComposition exchange;
    private readonly CommunityGoogleAuthorizationCallbackCoordinator coordinator;
    private int disposed;

    private CommunityGoogleAuthorizationCallbackFlowComposition(
        CommunityInMemoryProviderAuthorizationAttemptStore attemptStore,
        CommunityGoogleAuthorizationCodeExchangeComposition exchange)
    {
        this.attemptStore = attemptStore;
        this.exchange = exchange;
        coordinator = new CommunityGoogleAuthorizationCallbackCoordinator(
            attemptStore,
            attemptStore,
            exchange);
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
        ICommunityTransientSecretBufferFactory? bufferFactory = null)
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
                exchange);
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
        TimeProvider? timeProvider = null)
    {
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
                    timeProvider);
            return new CommunityGoogleAuthorizationCallbackFlowComposition(
                store,
                exchange);
        }
        catch
        {
            store.Dispose();
            throw;
        }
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
