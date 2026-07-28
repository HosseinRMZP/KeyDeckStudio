namespace KeyDeckStudio.Identity;

/// <summary>
/// Owns one exact account snapshot produced only after complete provider or
/// credential authentication.
/// </summary>
internal interface IAuthenticatedAccountLease : IAsyncDisposable
{
    UserAccount Account { get; }

    DateTimeOffset AuthenticatedAt { get; }
}

/// <summary>Narrow provider-neutral port for owned session-token creation.</summary>
internal interface IAuthenticatedTokenPairService
{
    ValueTask<OwnedAuthenticatedTokenPairResult> CreateAsync(
        AuthenticatedSessionBootstrapRequest request,
        CancellationToken cancellationToken);
}

internal enum AuthenticatedSignInCompletionStatus
{
    Completed = 0,
    Failed = 1,
}

/// <summary>Generic owned completion result with no internal failure detail.</summary>
internal sealed class AuthenticatedSignInCompletionResult : IAsyncDisposable
{
    private OwnedAuthenticatedTokenPairResult? tokenPair;

    private AuthenticatedSignInCompletionResult(
        AuthenticatedSignInCompletionStatus status,
        OwnedAuthenticatedTokenPairResult? tokenPair)
    {
        if ((status == AuthenticatedSignInCompletionStatus.Completed) !=
            (tokenPair is not null))
        {
            throw new ArgumentException(
                "Only a completed sign-in may own a token pair.",
                nameof(tokenPair));
        }

        Status = status;
        this.tokenPair = tokenPair;
    }

    internal AuthenticatedSignInCompletionStatus Status { get; }

    internal int RefreshCredentialLength =>
        tokenPair?.RefreshCredentialLength ?? 0;

    internal int AccessTokenLength => tokenPair?.AccessTokenLength ?? 0;

    internal static AuthenticatedSignInCompletionResult Completed(
        OwnedAuthenticatedTokenPairResult tokenPair) =>
        new(AuthenticatedSignInCompletionStatus.Completed, tokenPair);

    internal static AuthenticatedSignInCompletionResult Failed() =>
        new(AuthenticatedSignInCompletionStatus.Failed, null);

    internal void CopyRefreshCredentialTo(Span<byte> destination)
    {
        var current = tokenPair;
        ObjectDisposedException.ThrowIf(current is null, this);
        current.CopyRefreshCredentialTo(destination);
    }

    internal void CopyAccessTokenTo(Span<byte> destination)
    {
        var current = tokenPair;
        ObjectDisposedException.ThrowIf(current is null, this);
        current.CopyAccessTokenTo(destination);
    }

    public async ValueTask DisposeAsync()
    {
        var owned = Interlocked.Exchange(ref tokenPair, null);
        if (owned is not null)
        {
            await owned.DisposeAsync().ConfigureAwait(false);
        }
    }

    public override string ToString() =>
        $"{nameof(AuthenticatedSignInCompletionResult)} {{ Status = {Status}, " +
        $"RefreshCredential = {(RefreshCredentialLength > 0 ? "[REDACTED]" : "[MISSING]")}, " +
        $"AccessToken = {(AccessTokenLength > 0 ? "[REDACTED]" : "[MISSING]")} }}";
}

/// <summary>
/// Completes either provider or credential sign-in through the same owned
/// account-to-session boundary.
/// </summary>
internal sealed class AuthenticatedSignInCompletionCoordinator
{
    private readonly IAuthenticatedTokenPairService tokenService;

    internal AuthenticatedSignInCompletionCoordinator(
        IAuthenticatedTokenPairService tokenService)
    {
        ArgumentNullException.ThrowIfNull(tokenService);
        this.tokenService = tokenService;
    }

    internal async ValueTask<AuthenticatedSignInCompletionResult> CompleteAsync(
        IAuthenticatedAccountLease ownedAccount,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ownedAccount);
        OwnedAuthenticatedTokenPairResult? tokenPair = null;
        var failed = false;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var request = new AuthenticatedSessionBootstrapRequest(
                IdentityContractValidator.CurrentVersion,
                ownedAccount.Account,
                ownedAccount.AuthenticatedAt);
            AuthenticatedSessionBootstrapPolicy.Validate(request);
            if (request.Account.Status != UserAccountStatus.Active)
            {
                failed = true;
            }
            else
            {
                try
                {
                    tokenPair = await tokenService.CreateAsync(
                        request,
                        cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (
                    cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch
                {
                    failed = true;
                }
            }
        }
        catch (OperationCanceledException) when (
            cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (ArgumentException)
        {
            failed = true;
        }
        catch
        {
            failed = true;
        }
        finally
        {
            try
            {
                await ownedAccount.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
                failed = true;
            }
        }

        if (failed ||
            tokenPair is null ||
            !IsComplete(tokenPair))
        {
            if (tokenPair is not null)
            {
                try
                {
                    await tokenPair.DisposeAsync().ConfigureAwait(false);
                }
                catch
                {
                    // The generic result remains closed after best-effort cleanup.
                }
            }

            return AuthenticatedSignInCompletionResult.Failed();
        }

        return AuthenticatedSignInCompletionResult.Completed(tokenPair);
    }

    private static bool IsComplete(OwnedAuthenticatedTokenPairResult tokenPair) =>
        (tokenPair.Status is
            AuthenticatedSessionBootstrapWriteStatus.Created or
            AuthenticatedSessionBootstrapWriteStatus.AlreadyApplied) &&
        tokenPair.SessionId is { } sessionId &&
        sessionId != Guid.Empty &&
        tokenPair.TokenFamilyId is { } familyId &&
        familyId != Guid.Empty &&
        tokenPair.RefreshCredentialLength is >=
            AuthenticatedSessionBootstrapLeasePolicy.MinimumCredentialBytes and
            <= AuthenticatedSessionBootstrapLeasePolicy.MaximumCredentialBytes &&
        tokenPair.AccessTokenLength is >=
            AuthenticatedAccessTokenLeasePolicy.MinimumTokenBytes and
            <= AuthenticatedAccessTokenLeasePolicy.MaximumTokenBytes;
}
