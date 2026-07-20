using System.Security.Cryptography;
using System.Text;

namespace KeyDeckStudio.Identity;

/// <summary>Pure state transitions used by future atomic persistence implementations.</summary>
public static class AuthorizationStateTransitions
{
    /// <summary>Attempts to consume a validated authorization-code record once.</summary>
    /// <param name="record">The stored record.</param>
    /// <param name="request">The validated redemption request.</param>
    /// <returns>The terminal result and updated record when successful.</returns>
    public static AuthorizationCodeConsumeResult TryConsume(
        AuthorizationCodeRecord record,
        AuthorizationCodeRedemption request)
    {
        AuthorizationContractValidator.Validate(record);
        AuthorizationContractValidator.Validate(request);

        if (!FixedTimeEquals(record.CodeHash, request.CodeHash))
        {
            return new AuthorizationCodeConsumeResult(AuthorizationCodeConsumeStatus.NotFound, null);
        }

        if (!AuthorizationContractValidator.RedirectUrisMatchExactly(record.RedirectUri, request.RedirectUri))
        {
            return new AuthorizationCodeConsumeResult(AuthorizationCodeConsumeStatus.RedirectMismatch, null);
        }

        if (!FixedTimeEquals(record.PkceChallenge.Value, request.DerivedPkceChallenge))
        {
            return new AuthorizationCodeConsumeResult(AuthorizationCodeConsumeStatus.PkceMismatch, null);
        }

        if (record.ConsumedAt is not null)
        {
            return new AuthorizationCodeConsumeResult(AuthorizationCodeConsumeStatus.AlreadyConsumed, null);
        }

        if (request.RedeemedAt < record.CreatedAt)
        {
            return new AuthorizationCodeConsumeResult(AuthorizationCodeConsumeStatus.NotFound, null);
        }

        if (request.RedeemedAt >= record.ExpiresAt)
        {
            return new AuthorizationCodeConsumeResult(AuthorizationCodeConsumeStatus.Expired, null);
        }

        return new AuthorizationCodeConsumeResult(
            AuthorizationCodeConsumeStatus.Consumed,
            record with { ConsumedAt = request.RedeemedAt });
    }

    /// <summary>Marks token reuse and requires family-wide revocation.</summary>
    /// <param name="record">The stored refresh-token record.</param>
    /// <param name="detectedAt">The UTC detection time.</param>
    /// <returns>The updated record and required revocation request.</returns>
    public static RefreshTokenReuseResult DetectRefreshTokenReuse(
        RefreshTokenRecord record,
        DateTimeOffset detectedAt)
    {
        IdentityContractValidator.Validate(record);
        var updatedRecord = record with
        {
            RevokedAt = record.RevokedAt ?? detectedAt,
            ReuseDetectedAt = record.ReuseDetectedAt ?? detectedAt,
        };
        IdentityContractValidator.Validate(updatedRecord);

        var revocation = new TokenFamilyRevocation(
            IdentityContractValidator.CurrentVersion,
            record.TokenFamilyId,
            TokenFamilyRevocationReason.ReuseDetected,
            detectedAt);
        AuthorizationContractValidator.Validate(revocation);

        return new RefreshTokenReuseResult(
            updatedRecord,
            revocation);
    }

    private static bool FixedTimeEquals(string left, string right)
    {
        var leftBytes = Encoding.ASCII.GetBytes(left);
        var rightBytes = Encoding.ASCII.GetBytes(right);
        return CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }
}
