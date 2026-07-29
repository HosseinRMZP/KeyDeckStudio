using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>Closed outcomes for admitting and issuing a future access token.</summary>
public enum CommunityAccessTokenIssuanceStatus
{
    /// <summary>A signed token was issued.</summary>
    Issued = 0,
    /// <summary>One supplied contract or generated fact was invalid.</summary>
    InvalidInput = 1,
    /// <summary>The account cannot authenticate.</summary>
    AccountUnavailable = 2,
    /// <summary>The session or security state does not belong to the account.</summary>
    OwnershipMismatch = 3,
    /// <summary>The session is revoked, expired, or not active yet.</summary>
    SessionUnavailable = 4,
    /// <summary>The signing key was unavailable.</summary>
    SigningUnavailable = 5,
}

/// <summary>Non-secret fixed values for future access-token issuance.</summary>
/// <param name="Issuer">The exact HTTPS issuer.</param>
/// <param name="Audience">The exact HTTPS audience.</param>
/// <param name="KeyId">The current bounded signing-key ID.</param>
public sealed record CommunityAccessTokenIssuanceOptions(
    Uri Issuer,
    Uri Audience,
    string KeyId);

internal static class CommunityAccessTokenIssuanceOptionsPolicy
{
    internal static void Validate(CommunityAccessTokenIssuanceOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var validationEnvelope = new AccessTokenEnvelope(
            IdentityContractValidator.CurrentVersion,
            options.Issuer,
            options.Audience,
            Guid.Parse("00000000-0000-0000-0000-000000000001"),
            Guid.Parse("00000000-0000-0000-0000-000000000002"),
            0,
            Guid.Parse("00000000-0000-0000-0000-000000000003"),
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch.AddMinutes(1),
            options.KeyId);
        AccessTokenEnvelopePolicy.Validate(validationEnvelope);
    }
}

/// <summary>Provides one UTC time without binding the coordinator to a system clock.</summary>
public interface ICommunityAccessTokenTimeSource
{
    /// <summary>Gets the current UTC time.</summary>
    DateTimeOffset GetUtcNow();
}

/// <summary>Provides one unpredictable opaque token ID.</summary>
public interface ICommunityAccessTokenIdSource
{
    /// <summary>Creates a new token ID.</summary>
    Guid CreateTokenId();
}

/// <summary>Redacted result of one issuance-admission attempt.</summary>
public sealed record CommunityAccessTokenIssuanceResult(
    CommunityAccessTokenIssuanceStatus Status,
    string? Token)
{
    /// <summary>Gets the exact expiry encoded into an issued token.</summary>
    public DateTimeOffset? ExpiresAt { get; init; }

    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CommunityAccessTokenIssuanceResult)} {{ Status = {Status}, " +
        $"Token = {(Token is null ? "[MISSING]" : "[REDACTED]")} }}";
}

/// <summary>
/// Unregistered coordinator that admits only one exact active account/session snapshot.
/// </summary>
public sealed class CommunityAccessTokenIssuanceCoordinator
{
    private readonly CommunityAccessTokenIssuanceOptions options;
    private readonly ICommunityAccessTokenTimeSource timeSource;
    private readonly ICommunityAccessTokenIdSource idSource;
    private readonly CommunityEs256SigningKeyHandle signingKey;

    /// <summary>Creates an unregistered coordinator over explicit narrow dependencies.</summary>
    public CommunityAccessTokenIssuanceCoordinator(
        CommunityAccessTokenIssuanceOptions options,
        ICommunityAccessTokenTimeSource timeSource,
        ICommunityAccessTokenIdSource idSource,
        CommunityEs256SigningKeyHandle signingKey)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeSource);
        ArgumentNullException.ThrowIfNull(idSource);
        ArgumentNullException.ThrowIfNull(signingKey);
        CommunityAccessTokenIssuanceOptionsPolicy.Validate(options);

        this.options = options;
        this.timeSource = timeSource;
        this.idSource = idSource;
        this.signingKey = signingKey;
    }

    /// <summary>Validates current persisted facts and issues one short-lived token.</summary>
    public CommunityAccessTokenIssuanceResult Issue(
        UserAccount account,
        UserSession session,
        AccountSecurityState securityState)
    {
        try
        {
            IdentityContractValidator.Validate(account);
            IdentityContractValidator.Validate(session);
            AccountSessionContractValidator.Validate(securityState);
        }
        catch (ArgumentException)
        {
            return Result(CommunityAccessTokenIssuanceStatus.InvalidInput);
        }

        if (account.Status != UserAccountStatus.Active)
        {
            return Result(CommunityAccessTokenIssuanceStatus.AccountUnavailable);
        }

        if (session.UserAccountId != account.Id ||
            securityState.UserAccountId != account.Id)
        {
            return Result(CommunityAccessTokenIssuanceStatus.OwnershipMismatch);
        }

        var observedAt = timeSource.GetUtcNow();
        if (observedAt.Offset != TimeSpan.Zero ||
            observedAt < DateTimeOffset.UnixEpoch.AddSeconds(30) ||
            observedAt > DateTimeOffset.MaxValue.Add(AccessTokenEnvelopePolicy.MaximumLifetime.Negate()))
        {
            return Result(CommunityAccessTokenIssuanceStatus.InvalidInput);
        }

        var issuedAt = TruncateToWholeSecond(observedAt);
        var sessionExpiry = TruncateToWholeSecond(session.ExpiresAt);
        if (session.CreatedAt < account.CreatedAt ||
            securityState.UpdatedAt < account.CreatedAt)
        {
            return Result(CommunityAccessTokenIssuanceStatus.InvalidInput);
        }

        if (account.CreatedAt > observedAt ||
            account.UpdatedAt > observedAt ||
            securityState.UpdatedAt > observedAt ||
            session.CreatedAt > observedAt ||
            session.RevokedAt is not null ||
            sessionExpiry <= issuedAt)
        {
            return Result(CommunityAccessTokenIssuanceStatus.SessionUnavailable);
        }

        var tokenId = idSource.CreateTokenId();
        if (tokenId == Guid.Empty)
        {
            return Result(CommunityAccessTokenIssuanceStatus.InvalidInput);
        }

        var envelope = new AccessTokenEnvelope(
            IdentityContractValidator.CurrentVersion,
            options.Issuer,
            options.Audience,
            account.Id,
            session.Id,
            securityState.SecurityVersion,
            tokenId,
            issuedAt,
            issuedAt.AddSeconds(-30),
            Min(issuedAt.Add(AccessTokenEnvelopePolicy.MaximumLifetime), sessionExpiry),
            options.KeyId);
        var issued = CommunityAccessTokenCodec.Issue(envelope, signingKey);
        return issued.IsIssued
            ? new CommunityAccessTokenIssuanceResult(
                CommunityAccessTokenIssuanceStatus.Issued,
                issued.Token)
            {
                ExpiresAt = envelope.ExpiresAt,
            }
            : Result(CommunityAccessTokenIssuanceStatus.SigningUnavailable);
    }

    private static DateTimeOffset TruncateToWholeSecond(DateTimeOffset value) =>
        DateTimeOffset.FromUnixTimeSeconds(value.ToUnixTimeSeconds());

    private static DateTimeOffset Min(DateTimeOffset first, DateTimeOffset second) =>
        first <= second ? first : second;

    private static CommunityAccessTokenIssuanceResult Result(
        CommunityAccessTokenIssuanceStatus status) =>
        new(status, null);
}
