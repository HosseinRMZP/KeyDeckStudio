using KeyDeckStudio.Identity;
using Microsoft.Extensions.Configuration;

namespace KeyDeckStudio.Community.Api;

internal sealed record CommunityGoogleBoundAuthorizationPreparationRequest(
    Uri DesktopRedirectUri,
    PkceChallenge DesktopPkceChallenge)
{
    public override string ToString() =>
        $"{nameof(CommunityGoogleBoundAuthorizationPreparationRequest)} {{ " +
        $"DesktopRedirectUri = [REDACTED], " +
        $"DesktopPkceChallenge = [REDACTED] }}";
}

internal sealed class CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult
{
    private CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult(
        bool isStarted)
    {
        IsStarted = isStarted;
    }

    internal static CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult
        Started { get; } = new(true);

    internal static CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult
        Closed { get; } = new(false);

    internal bool IsStarted { get; }

    public override string ToString() =>
        $"{nameof(CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult)} " +
        $"{{ IsStarted = {IsStarted}, Runtime = [REDACTED] }}";
}

/// <summary>
/// Owns at most one successful unregistered runtime startup composition.
/// </summary>
internal sealed class CommunityGoogleAuthenticatedRuntimeStartupLifetime :
    IAsyncDisposable
{
    private readonly SemaphoreSlim operationGate = new(1, 1);
    private StartupInputs? inputs;
    private CommunityGooglePreparationAuthenticatedCallbackComposition?
        composition;
    private PreparationBinding? preparationBinding;
    private int shutdownRequested;
    private int state;

    internal CommunityGoogleAuthenticatedRuntimeStartupLifetime(
        IConfiguration configuration,
        ICommunityGoogleAuthenticatedRuntimeHandlerFactory handlerFactory,
        ICommunityExternalIdentityRegistrationMaterialSource? materialSource,
        IProtectedConfigurationReferenceResolver? resolver,
        ICommunityAccessTokenTimeSource? timeSource,
        ICommunityAccessTokenIdSource? tokenIdSource,
        TimeProvider? timeProvider,
        ICommunityGoogleAuthorizationEntropySource? entropySource)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(handlerFactory);
        inputs = new(
            configuration,
            handlerFactory,
            materialSource,
            resolver,
            timeSource,
            tokenIdSource,
            timeProvider,
            entropySource);
    }

    internal bool IsStarted =>
        Volatile.Read(ref state) == (int)StartupState.Started;

    internal bool IsClosed =>
        Volatile.Read(ref state) == (int)StartupState.Closed;

    internal bool IsShutdownRequested =>
        Volatile.Read(ref shutdownRequested) != 0;

    internal void RequestShutdown() =>
        Interlocked.Exchange(ref shutdownRequested, 1);

    internal async ValueTask<
        CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult> StartAsync(
            CancellationToken cancellationToken)
    {
        if (IsShutdownRequested)
        {
            return CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult
                .Closed;
        }

        await operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (IsShutdownRequested)
            {
                return CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult
                    .Closed;
            }

            if (state == (int)StartupState.Started)
            {
                return CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult
                    .Started;
            }

            if (state == (int)StartupState.Closed)
            {
                return CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult
                    .Closed;
            }

            var current = inputs!;
            try
            {
                var result =
                    await CommunityGoogleAuthenticatedRuntimeStartupCoordinator
                        .CreateAsync(
                            current.Configuration,
                            current.HandlerFactory,
                            current.MaterialSource,
                            current.Resolver,
                            current.TimeSource,
                            current.TokenIdSource,
                            current.TimeProvider,
                            current.EntropySource,
                            cancellationToken)
                        .ConfigureAwait(false);
                inputs = null;
                if (!result.IsValid || result.Composition is null)
                {
                    state = (int)StartupState.Closed;
                    return
                        CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult
                            .Closed;
                }

                composition = result.Composition;
                preparationBinding = new(
                    result.PublicHttpsOrigin!,
                    result.ExpectedGoogleClientId!);
                state = (int)StartupState.Started;
                return CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult
                    .Started;
            }
            catch
            {
                inputs = null;
                state = (int)StartupState.Closed;
                throw;
            }
        }
        finally
        {
            operationGate.Release();
        }
    }

    internal async ValueTask<CommunityGoogleAuthorizationPreparationResult?>
        PrepareAsync(
            CommunityGoogleBoundAuthorizationPreparationRequest request,
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (IsShutdownRequested)
        {
            return null;
        }

        await operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (IsShutdownRequested)
            {
                return null;
            }

            var current = composition;
            var binding = preparationBinding;
            if (state != (int)StartupState.Started ||
                current is null ||
                binding is null)
            {
                return null;
            }

            return await current.PrepareAsync(
                new CommunityGoogleAuthorizationPreparationRequest(
                    binding.PublicHttpsOrigin,
                    binding.ExpectedGoogleClientId,
                    request.DesktopRedirectUri,
                    request.DesktopPkceChallenge),
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            operationGate.Release();
        }
    }

    internal async ValueTask<AuthenticatedSignInCompletionResult> CompleteAsync(
        CommunityGoogleCallbackRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (IsShutdownRequested)
        {
            return AuthenticatedSignInCompletionResult.Failed();
        }

        await operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (IsShutdownRequested)
            {
                return AuthenticatedSignInCompletionResult.Failed();
            }

            var current = composition;
            if (state != (int)StartupState.Started || current is null)
            {
                return AuthenticatedSignInCompletionResult.Failed();
            }

            return await current.CompleteAsync(
                request,
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            operationGate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        RequestShutdown();
        await operationGate.WaitAsync().ConfigureAwait(false);
        try
        {
            inputs = null;
            preparationBinding = null;
            state = (int)StartupState.Closed;
            var owned = Interlocked.Exchange(ref composition, null);
            if (owned is not null)
            {
                await owned.DisposeAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            operationGate.Release();
        }
    }

    public override string ToString() =>
        $"{nameof(CommunityGoogleAuthenticatedRuntimeStartupLifetime)} {{ " +
        $"Started = {IsStarted}, Closed = {IsClosed}, " +
        $"ShutdownRequested = {IsShutdownRequested}, " +
        $"Inputs = [REDACTED], Runtime = [REDACTED] }}";

    private enum StartupState
    {
        Fresh = 0,
        Started = 1,
        Closed = 2,
    }

    private sealed record StartupInputs(
        IConfiguration Configuration,
        ICommunityGoogleAuthenticatedRuntimeHandlerFactory HandlerFactory,
        ICommunityExternalIdentityRegistrationMaterialSource? MaterialSource,
        IProtectedConfigurationReferenceResolver? Resolver,
        ICommunityAccessTokenTimeSource? TimeSource,
        ICommunityAccessTokenIdSource? TokenIdSource,
        TimeProvider? TimeProvider,
        ICommunityGoogleAuthorizationEntropySource? EntropySource);

    private sealed record PreparationBinding(
        Uri PublicHttpsOrigin,
        string ExpectedGoogleClientId);
}
