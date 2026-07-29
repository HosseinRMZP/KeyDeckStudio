using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

internal interface ICommunityOwnedGoogleCallbackCompletionFlow :
    ICommunityGoogleDecodedCallbackFlow,
    IDisposable
{
    ValueTask<CommunityGoogleCallbackCompletionResult> CompleteAsync(
        CommunityGoogleAuthorizationCallback callback,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken);
}

/// <summary>
/// Owns the unregistered Google callback-to-authenticated-sign-in boundary.
/// </summary>
internal sealed class CommunityGoogleAuthenticatedSignInComposition :
    ICommunityOwnedGooglePreparationAuthenticatedSignInFlow
{
    private readonly SemaphoreSlim operationGate = new(1, 1);
    private ICommunityOwnedGoogleCallbackCompletionFlow? callbackFlow;
    private ICommunityOwnedExternalIdentitySignInCompletion? signInCompletion;
    private CommunityExternalIdentitySignInCoordinator? externalSignIn;

    internal CommunityGoogleAuthenticatedSignInComposition(
        ICommunityOwnedGoogleCallbackCompletionFlow callbackFlow,
        IIdentityWorkflowRepository repository,
        ICommunityExternalIdentityRegistrationMaterialSource materialSource,
        ICommunityOwnedExternalIdentitySignInCompletion signInCompletion)
    {
        ArgumentNullException.ThrowIfNull(callbackFlow);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(materialSource);
        ArgumentNullException.ThrowIfNull(signInCompletion);
        this.callbackFlow = callbackFlow;
        this.signInCompletion = signInCompletion;
        externalSignIn = new(
            repository,
            materialSource,
            signInCompletion);
    }

    internal bool IsDisposed => Volatile.Read(ref externalSignIn) is null;

    internal async ValueTask<AuthenticatedSignInCompletionResult> CompleteAsync(
        CommunityGoogleAuthorizationCallback callback,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken)
    {
        await operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var flow = callbackFlow ??
                throw new ObjectDisposedException(
                    nameof(CommunityGoogleAuthenticatedSignInComposition));
            var signIn = externalSignIn ??
                throw new ObjectDisposedException(
                    nameof(CommunityGoogleAuthenticatedSignInComposition));
            CommunityGoogleCallbackCompletionResult callbackResult;
            try
            {
                callbackResult = await flow.CompleteAsync(
                    callback,
                    observedAt,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (
                cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return AuthenticatedSignInCompletionResult.Failed();
            }

            if (!IsVerified(callbackResult))
            {
                return AuthenticatedSignInCompletionResult.Failed();
            }

            return await CompleteVerifiedAsync(
                signIn,
                callbackResult,
                observedAt,
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            operationGate.Release();
        }
    }

    internal async ValueTask<AuthenticatedSignInCompletionResult>
        CompleteDecodedQueryAsync(
            ProtectedConfigurationSecret callbackCorrelationReference,
            IReadOnlyList<KeyValuePair<string, string?>> parameters,
            DateTimeOffset observedAt,
            CancellationToken cancellationToken)
    {
        await operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var flow = callbackFlow ??
                throw new ObjectDisposedException(
                    nameof(CommunityGoogleAuthenticatedSignInComposition));
            var signIn = externalSignIn ??
                throw new ObjectDisposedException(
                    nameof(CommunityGoogleAuthenticatedSignInComposition));
            CommunityGoogleCallbackCompletionResult callbackResult;
            try
            {
                callbackResult = await flow.CompleteDecodedQueryAsync(
                    callbackCorrelationReference,
                    parameters,
                    observedAt,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (
                cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return AuthenticatedSignInCompletionResult.Failed();
            }

            if (!IsVerified(callbackResult))
            {
                return AuthenticatedSignInCompletionResult.Failed();
            }

            return await CompleteVerifiedAsync(
                signIn,
                callbackResult,
                observedAt,
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            operationGate.Release();
        }
    }

    async ValueTask<CommunityGoogleAuthorizationPreparationResult?>
        ICommunityGoogleAuthorizationAttemptPreparationFlow.PrepareAsync(
            CommunityGoogleAuthorizationPreparationRequest request,
            CancellationToken cancellationToken)
    {
        await operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var preparation = callbackFlow as
                ICommunityGoogleAuthorizationAttemptPreparationFlow;
            if (preparation is null)
            {
                return null;
            }

            return await preparation.PrepareAsync(
                request,
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            operationGate.Release();
        }
    }

    ValueTask<AuthenticatedSignInCompletionResult>
        ICommunityGoogleDecodedAuthenticatedSignInFlow.CompleteDecodedQueryAsync(
            ProtectedConfigurationSecret callbackCorrelationReference,
            IReadOnlyList<KeyValuePair<string, string?>> parameters,
            DateTimeOffset observedAt,
            CancellationToken cancellationToken) =>
        CompleteDecodedQueryAsync(
            callbackCorrelationReference,
            parameters,
            observedAt,
            cancellationToken);

    public async ValueTask DisposeAsync()
    {
        await operationGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (Interlocked.Exchange(ref externalSignIn, null) is null)
            {
                return;
            }

            var flow = Interlocked.Exchange(ref callbackFlow, null);
            var signIn = Interlocked.Exchange(ref signInCompletion, null);
            try
            {
                flow?.Dispose();
            }
            finally
            {
                if (signIn is not null)
                {
                    await signIn.DisposeAsync().ConfigureAwait(false);
                }
            }
        }
        finally
        {
            operationGate.Release();
        }
    }

    public override string ToString() =>
        $"{nameof(CommunityGoogleAuthenticatedSignInComposition)} {{ " +
        $"CallbackFlow = [REDACTED], Repository = [REDACTED], " +
        $"SignIn = [REDACTED], Disposed = {IsDisposed} }}";

    private static bool IsVerified(
        CommunityGoogleCallbackCompletionResult result)
    {
        if (result.Status != CommunityGoogleCallbackCompletionStatus.Verified ||
            result.VerifiedIdentity is null)
        {
            return false;
        }

        try
        {
            AccountSessionContractValidator.Validate(result.VerifiedIdentity);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static ValueTask<AuthenticatedSignInCompletionResult>
        CompleteVerifiedAsync(
            CommunityExternalIdentitySignInCoordinator signIn,
            CommunityGoogleCallbackCompletionResult callbackResult,
            DateTimeOffset observedAt,
            CancellationToken cancellationToken) =>
        signIn.CompleteAsync(
            callbackResult.VerifiedIdentity!,
            observedAt,
            cancellationToken);
}
