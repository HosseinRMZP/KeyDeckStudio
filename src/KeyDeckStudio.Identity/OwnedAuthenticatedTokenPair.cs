namespace KeyDeckStudio.Identity;

internal interface IAuthenticatedAccessTokenSecret : IDisposable
{
    int Length { get; }

    void CopyTo(Span<byte> destination);
}

/// <summary>Owned short-lived access-token output bound to one proposed session.</summary>
internal interface IAuthenticatedAccessTokenLease : IAsyncDisposable
{
    Guid UserAccountId { get; }

    Guid SessionId { get; }

    DateTimeOffset ExpiresAt { get; }

    IAuthenticatedAccessTokenSecret Token { get; }
}

internal interface IAuthenticatedAccessTokenIssuer
{
    ValueTask<IAuthenticatedAccessTokenLease?> IssueAsync(
        UserAccount account,
        UserSession proposedSession,
        CancellationToken cancellationToken);
}

internal static class AuthenticatedAccessTokenLeasePolicy
{
    internal const int MinimumTokenBytes = 64;
    internal const int MaximumTokenBytes = 4096;

    internal static void Validate(
        IAuthenticatedAccessTokenLease lease,
        UserAccount account,
        UserSession session)
    {
        ArgumentNullException.ThrowIfNull(lease);
        ArgumentNullException.ThrowIfNull(lease.Token);
        if (lease.UserAccountId != account.Id ||
            lease.SessionId != session.Id ||
            lease.ExpiresAt.Offset != TimeSpan.Zero ||
            lease.ExpiresAt <= session.CreatedAt ||
            lease.ExpiresAt > session.ExpiresAt ||
            lease.Token.Length is < MinimumTokenBytes or > MaximumTokenBytes)
        {
            throw new ArgumentException(
                "Access-token lease does not match the proposed session.",
                nameof(lease));
        }
    }
}

/// <summary>Owns both credentials returned by one authenticated bootstrap.</summary>
internal sealed class OwnedAuthenticatedTokenPairResult : IAsyncDisposable
{
    private OwnedAuthenticatedSessionBootstrapResult? session;
    private IAuthenticatedAccessTokenLease? accessToken;

    internal OwnedAuthenticatedTokenPairResult(
        OwnedAuthenticatedSessionBootstrapResult session,
        IAuthenticatedAccessTokenLease? accessToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        var succeeded = session.Status is
            AuthenticatedSessionBootstrapWriteStatus.Created or
            AuthenticatedSessionBootstrapWriteStatus.AlreadyApplied;
        if (succeeded != (accessToken is not null))
        {
            throw new ArgumentException(
                "Only a successful session may own an access token.",
                nameof(accessToken));
        }

        this.session = session;
        this.accessToken = accessToken;
    }

    internal AuthenticatedSessionBootstrapWriteStatus Status =>
        session?.Status ?? AuthenticatedSessionBootstrapWriteStatus.Unavailable;

    internal Guid? SessionId => session?.SessionId;

    internal Guid? TokenFamilyId => session?.TokenFamilyId;

    internal int RefreshCredentialLength => session?.CredentialLength ?? 0;

    internal int AccessTokenLength => accessToken?.Token.Length ?? 0;

    internal void CopyRefreshCredentialTo(Span<byte> destination)
    {
        var current = session;
        ObjectDisposedException.ThrowIf(current is null, this);
        current.CopyRefreshCredentialTo(destination);
    }

    internal void CopyAccessTokenTo(Span<byte> destination)
    {
        var current = accessToken;
        ObjectDisposedException.ThrowIf(current is null, this);
        current.Token.CopyTo(destination);
    }

    public async ValueTask DisposeAsync()
    {
        var ownedAccess = Interlocked.Exchange(ref accessToken, null);
        var ownedSession = Interlocked.Exchange(ref session, null);
        try
        {
            if (ownedAccess is not null)
            {
                await ownedAccess.DisposeAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            if (ownedSession is not null)
            {
                await ownedSession.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    public override string ToString() =>
        $"{nameof(OwnedAuthenticatedTokenPairResult)} {{ Status = {Status}, " +
        $"SessionId = {(SessionId.HasValue ? "[REDACTED]" : "[MISSING]")}, " +
        $"TokenFamilyId = {(TokenFamilyId.HasValue ? "[REDACTED]" : "[MISSING]")}, " +
        $"RefreshCredential = {(RefreshCredentialLength > 0 ? "[REDACTED]" : "[MISSING]")}, " +
        $"AccessToken = {(AccessTokenLength > 0 ? "[REDACTED]" : "[MISSING]")} }}";
}

/// <summary>
/// Fake-only composition that issues an access token before atomically
/// persisting and transferring the matching session credentials.
/// </summary>
internal sealed class OwnedAuthenticatedTokenPairCoordinator
{
    private readonly IAuthenticatedSessionBootstrapLeaseFactory refreshFactory;
    private readonly IAuthenticatedAccessTokenIssuer accessTokenIssuer;
    private readonly IAuthenticatedSessionBootstrapWriter writer;

    internal OwnedAuthenticatedTokenPairCoordinator(
        IAuthenticatedSessionBootstrapLeaseFactory refreshFactory,
        IAuthenticatedAccessTokenIssuer accessTokenIssuer,
        IAuthenticatedSessionBootstrapWriter writer)
    {
        ArgumentNullException.ThrowIfNull(refreshFactory);
        ArgumentNullException.ThrowIfNull(accessTokenIssuer);
        ArgumentNullException.ThrowIfNull(writer);
        this.refreshFactory = refreshFactory;
        this.accessTokenIssuer = accessTokenIssuer;
        this.writer = writer;
    }

    internal async ValueTask<OwnedAuthenticatedTokenPairResult> CreateAsync(
        AuthenticatedSessionBootstrapRequest request,
        CancellationToken cancellationToken)
    {
        AuthenticatedSessionBootstrapPolicy.Validate(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (request.Account.Status != UserAccountStatus.Active)
        {
            return Failure(AuthenticatedSessionBootstrapWriteStatus.AccountUnavailable);
        }

        IAuthenticatedSessionBootstrapLease? refreshLease;
        try
        {
            refreshLease = await refreshFactory.CreateAsync(
                request.Account.Id,
                request.AuthenticatedAt,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return Failure(AuthenticatedSessionBootstrapWriteStatus.Unavailable);
        }

        if (refreshLease is null)
        {
            return Failure(AuthenticatedSessionBootstrapWriteStatus.Unavailable);
        }

        IAuthenticatedAccessTokenLease? accessLease = null;
        var ownershipTransferred = false;
        try
        {
            AuthenticatedSessionBootstrapCommand command;
            try
            {
                AuthenticatedSessionBootstrapLeasePolicy.Validate(refreshLease);
                command = AuthenticatedSessionBootstrapPolicy.CreateCommand(
                    request,
                    refreshLease.Material);
            }
            catch (ArgumentException)
            {
                return Failure(AuthenticatedSessionBootstrapWriteStatus.Unavailable);
            }

            try
            {
                accessLease = await accessTokenIssuer.IssueAsync(
                    request.Account,
                    command.ProposedSession,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (
                cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return Failure(AuthenticatedSessionBootstrapWriteStatus.Unavailable);
            }

            if (accessLease is null)
            {
                return Failure(AuthenticatedSessionBootstrapWriteStatus.Unavailable);
            }

            try
            {
                AuthenticatedAccessTokenLeasePolicy.Validate(
                    accessLease,
                    request.Account,
                    command.ProposedSession);
            }
            catch (ArgumentException)
            {
                return Failure(AuthenticatedSessionBootstrapWriteStatus.Unavailable);
            }

            AuthenticatedSessionBootstrapWriteStatus status;
            try
            {
                status = await writer.CreateAsync(
                    command,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (
                cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return Failure(AuthenticatedSessionBootstrapWriteStatus.Unavailable);
            }

            if (!Enum.IsDefined(status))
            {
                return Failure(AuthenticatedSessionBootstrapWriteStatus.Unavailable);
            }

            if (status is not (
                AuthenticatedSessionBootstrapWriteStatus.Created or
                AuthenticatedSessionBootstrapWriteStatus.AlreadyApplied))
            {
                return Failure(status);
            }

            refreshLease.Commit();
            var ownedSession = new OwnedAuthenticatedSessionBootstrapResult(
                status,
                command.ProposedSession.Id,
                command.ProposedSession.TokenFamilyId,
                refreshLease);
            var result = new OwnedAuthenticatedTokenPairResult(
                ownedSession,
                accessLease);
            ownershipTransferred = true;
            return result;
        }
        finally
        {
            if (!ownershipTransferred)
            {
                try
                {
                    if (accessLease is not null)
                    {
                        await accessLease.DisposeAsync().ConfigureAwait(false);
                    }
                }
                finally
                {
                    await refreshLease.DisposeAsync().ConfigureAwait(false);
                }
            }
        }
    }

    private static OwnedAuthenticatedTokenPairResult Failure(
        AuthenticatedSessionBootstrapWriteStatus status) =>
        new(
            new OwnedAuthenticatedSessionBootstrapResult(
                status,
                null,
                null,
                null),
            null);
}
