using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

internal interface ICommunityAccountSecurityStateReader
{
    ValueTask<AccountSecurityState?> GetAsync(
        Guid userAccountId,
        CancellationToken cancellationToken);
}

/// <summary>
/// Unregistered adapter from canonical ES256 issuance into clearable owned
/// access-token bytes.
/// </summary>
internal sealed class CommunityOwnedAccessTokenIssuer(
    CommunityAccessTokenIssuanceCoordinator coordinator,
    ICommunityAccountSecurityStateReader securityStateReader,
    DateTimeOffset expectedIssuedAt) : IAuthenticatedAccessTokenIssuer
{
    public async ValueTask<IAuthenticatedAccessTokenLease?> IssueAsync(
        UserAccount account,
        UserSession proposedSession,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(proposedSession);
        if (expectedIssuedAt.Offset != TimeSpan.Zero)
        {
            throw new InvalidOperationException(
                "Composed expected issuance time must be UTC.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        AccountSecurityState? securityState;
        try
        {
            securityState = await securityStateReader.GetAsync(
                account.Id,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }

        if (securityState is null)
        {
            return null;
        }

        CommunityAccessTokenIssuanceResult issued;
        try
        {
            issued = coordinator.Issue(account, proposedSession, securityState);
        }
        catch
        {
            return null;
        }

        if (issued.Status != CommunityAccessTokenIssuanceStatus.Issued ||
            issued.Token is null)
        {
            return null;
        }

        byte[] bytes;
        try
        {
            bytes = Encoding.UTF8.GetBytes(issued.Token);
        }
        catch
        {
            return null;
        }

        try
        {
            var issuedAt = DateTimeOffset.FromUnixTimeSeconds(
                expectedIssuedAt.ToUnixTimeSeconds());
            var sessionExpiry = DateTimeOffset.FromUnixTimeSeconds(
                proposedSession.ExpiresAt.ToUnixTimeSeconds());
            var expiresAt = issuedAt.Add(
                AccessTokenEnvelopePolicy.MaximumLifetime);
            if (sessionExpiry < expiresAt)
            {
                expiresAt = sessionExpiry;
            }

            var lease = new OwnedLease(
                account.Id,
                proposedSession.Id,
                expiresAt,
                bytes);
            AuthenticatedAccessTokenLeasePolicy.Validate(
                lease,
                account,
                proposedSession);
            return lease;
        }
        catch
        {
            return null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    private sealed class OwnedLease(
        Guid userAccountId,
        Guid sessionId,
        DateTimeOffset expiresAt,
        byte[] token) : IAuthenticatedAccessTokenLease
    {
        private readonly OwnedToken ownedToken = new(token);

        public Guid UserAccountId { get; } = userAccountId;
        public Guid SessionId { get; } = sessionId;
        public DateTimeOffset ExpiresAt { get; } = expiresAt;
        public IAuthenticatedAccessTokenSecret Token => ownedToken;

        public ValueTask DisposeAsync()
        {
            ownedToken.Dispose();
            return ValueTask.CompletedTask;
        }
    }

    private sealed class OwnedToken(byte[] source) :
        IAuthenticatedAccessTokenSecret
    {
        private byte[]? bytes = source.ToArray();

        public int Length => bytes?.Length ?? 0;

        public void CopyTo(Span<byte> destination)
        {
            var current = bytes;
            ObjectDisposedException.ThrowIf(current is null, this);
            if (destination.Length < current.Length)
            {
                throw new ArgumentException(
                    "Destination is too small.",
                    nameof(destination));
            }

            current.CopyTo(destination);
        }

        public void Dispose()
        {
            var current = Interlocked.Exchange(ref bytes, null);
            if (current is not null)
            {
                CryptographicOperations.ZeroMemory(current);
            }
        }
    }
}
