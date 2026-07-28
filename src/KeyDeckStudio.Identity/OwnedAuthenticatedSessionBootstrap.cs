namespace KeyDeckStudio.Identity;

/// <summary>Disposable in-memory ownership of one raw refresh credential.</summary>
internal interface IAuthenticatedSessionRefreshCredential : IDisposable
{
    int Length { get; }

    void CopyTo(Span<byte> destination);
}

/// <summary>
/// Staged ownership of raw refresh bytes and their corresponding pre-hashed
/// persistence material.
/// </summary>
internal interface IAuthenticatedSessionBootstrapLease : IAsyncDisposable
{
    AuthenticatedSessionBootstrapMaterial Material { get; }

    IAuthenticatedSessionRefreshCredential Credential { get; }

    /// <summary>
    /// Marks the material as accepted by the atomic writer. This operation must
    /// be idempotent and non-throwing.
    /// </summary>
    void Commit();
}

internal interface IAuthenticatedSessionBootstrapLeaseFactory
{
    ValueTask<IAuthenticatedSessionBootstrapLease?> CreateAsync(
        Guid userAccountId,
        DateTimeOffset authenticatedAt,
        CancellationToken cancellationToken);
}

internal static class AuthenticatedSessionBootstrapLeasePolicy
{
    internal const int MinimumCredentialBytes = 32;
    internal const int MaximumCredentialBytes = 256;

    internal static void Validate(IAuthenticatedSessionBootstrapLease lease)
    {
        ArgumentNullException.ThrowIfNull(lease);
        ArgumentNullException.ThrowIfNull(lease.Material);
        ArgumentNullException.ThrowIfNull(lease.Credential);
        if (lease.Credential.Length is < MinimumCredentialBytes or
            > MaximumCredentialBytes)
        {
            throw new ArgumentException(
                "Refresh credential has an invalid length.",
                nameof(lease));
        }
    }
}

/// <summary>
/// Owned result that permits copying refresh bytes only after an atomic
/// session bootstrap succeeds.
/// </summary>
internal sealed class OwnedAuthenticatedSessionBootstrapResult : IAsyncDisposable
{
    private IAuthenticatedSessionBootstrapLease? lease;

    internal OwnedAuthenticatedSessionBootstrapResult(
        AuthenticatedSessionBootstrapWriteStatus status,
        Guid? sessionId,
        Guid? tokenFamilyId,
        IAuthenticatedSessionBootstrapLease? lease)
    {
        var succeeded = status is
            AuthenticatedSessionBootstrapWriteStatus.Created or
            AuthenticatedSessionBootstrapWriteStatus.AlreadyApplied;
        if (succeeded != (sessionId.HasValue &&
            tokenFamilyId.HasValue &&
            lease is not null))
        {
            throw new ArgumentException(
                "Only a successful bootstrap may own refresh credentials.",
                nameof(lease));
        }

        Status = status;
        SessionId = sessionId;
        TokenFamilyId = tokenFamilyId;
        this.lease = lease;
    }

    internal AuthenticatedSessionBootstrapWriteStatus Status { get; }

    internal Guid? SessionId { get; }

    internal Guid? TokenFamilyId { get; }

    internal int CredentialLength => lease?.Credential.Length ?? 0;

    internal void CopyRefreshCredentialTo(Span<byte> destination)
    {
        var current = lease;
        ObjectDisposedException.ThrowIf(current is null, this);
        current.Credential.CopyTo(destination);
    }

    public async ValueTask DisposeAsync()
    {
        var owned = Interlocked.Exchange(ref lease, null);
        if (owned is not null)
        {
            await owned.DisposeAsync().ConfigureAwait(false);
        }
    }

    public override string ToString() =>
        $"{nameof(OwnedAuthenticatedSessionBootstrapResult)} {{ " +
        $"Status = {Status}, SessionId = " +
        $"{(SessionId.HasValue ? "[REDACTED]" : "[MISSING]")}, " +
        $"TokenFamilyId = {(TokenFamilyId.HasValue ? "[REDACTED]" : "[MISSING]")}, " +
        $"Credential = {(lease is null ? "[MISSING]" : "[REDACTED]")} }}";
}

/// <summary>
/// Unregistered coordinator that transfers refresh-credential ownership only
/// after the exact atomic session write succeeds.
/// </summary>
internal sealed class OwnedAuthenticatedSessionBootstrapCoordinator
{
    private readonly IAuthenticatedSessionBootstrapLeaseFactory leaseFactory;
    private readonly IAuthenticatedSessionBootstrapWriter writer;

    internal OwnedAuthenticatedSessionBootstrapCoordinator(
        IAuthenticatedSessionBootstrapLeaseFactory leaseFactory,
        IAuthenticatedSessionBootstrapWriter writer)
    {
        ArgumentNullException.ThrowIfNull(leaseFactory);
        ArgumentNullException.ThrowIfNull(writer);
        this.leaseFactory = leaseFactory;
        this.writer = writer;
    }

    internal async ValueTask<OwnedAuthenticatedSessionBootstrapResult> CreateAsync(
        AuthenticatedSessionBootstrapRequest request,
        CancellationToken cancellationToken)
    {
        AuthenticatedSessionBootstrapPolicy.Validate(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (request.Account.Status != UserAccountStatus.Active)
        {
            return Result(AuthenticatedSessionBootstrapWriteStatus.AccountUnavailable);
        }

        IAuthenticatedSessionBootstrapLease? lease;
        try
        {
            lease = await leaseFactory.CreateAsync(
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
            return Result(AuthenticatedSessionBootstrapWriteStatus.Unavailable);
        }

        if (lease is null)
        {
            return Result(AuthenticatedSessionBootstrapWriteStatus.Unavailable);
        }

        var ownershipTransferred = false;
        try
        {
            AuthenticatedSessionBootstrapCommand command;
            try
            {
                AuthenticatedSessionBootstrapLeasePolicy.Validate(lease);
                command = AuthenticatedSessionBootstrapPolicy.CreateCommand(
                    request,
                    lease.Material);
            }
            catch (ArgumentException)
            {
                return Result(AuthenticatedSessionBootstrapWriteStatus.Unavailable);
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
                return Result(AuthenticatedSessionBootstrapWriteStatus.Unavailable);
            }

            if (!Enum.IsDefined(status))
            {
                return Result(AuthenticatedSessionBootstrapWriteStatus.Unavailable);
            }

            if (status is not (
                AuthenticatedSessionBootstrapWriteStatus.Created or
                AuthenticatedSessionBootstrapWriteStatus.AlreadyApplied))
            {
                return Result(status);
            }

            lease.Commit();
            ownershipTransferred = true;
            return new OwnedAuthenticatedSessionBootstrapResult(
                status,
                command.ProposedSession.Id,
                command.ProposedSession.TokenFamilyId,
                lease);
        }
        finally
        {
            if (!ownershipTransferred)
            {
                await lease.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private static OwnedAuthenticatedSessionBootstrapResult Result(
        AuthenticatedSessionBootstrapWriteStatus status) =>
        new(status, null, null, null);
}
