using System.Security.Cryptography;
using System.Text;

namespace KeyDeckStudio.Identity;

/// <summary>Pure bounded transitions for future session and refresh-token persistence.</summary>
public static class SessionLifecycleTransitions
{
    private const int MaximumSessionsPerAccount = 64;
    private const int MaximumFamilyRecords = 128;

    /// <summary>Revokes one session and its token family idempotently.</summary>
    /// <param name="session">The session to revoke.</param>
    /// <param name="loggedOutAt">The UTC logout time.</param>
    /// <returns>The updated session and family-revocation request.</returns>
    public static SessionLogoutResult Logout(UserSession session, DateTimeOffset loggedOutAt)
    {
        IdentityContractValidator.Validate(session);
        var updated = RevokeSession(session, loggedOutAt);
        var revocation = new TokenFamilyRevocation(
            IdentityContractValidator.CurrentVersion,
            session.TokenFamilyId,
            TokenFamilyRevocationReason.Logout,
            loggedOutAt);
        AuthorizationContractValidator.Validate(revocation);
        return new SessionLogoutResult(updated, revocation);
    }

    /// <summary>Invalidates every bounded session snapshot for an account.</summary>
    /// <param name="account">The active account.</param>
    /// <param name="securityState">The current security version.</param>
    /// <param name="sessions">All current account sessions.</param>
    /// <param name="loggedOutAt">The UTC logout-all time.</param>
    /// <returns>The incremented security state, sessions, and distinct family revocations.</returns>
    public static LogoutAllResult LogoutAll(
        UserAccount account,
        AccountSecurityState securityState,
        IReadOnlyList<UserSession> sessions,
        DateTimeOffset loggedOutAt)
    {
        IdentityContractValidator.Validate(account);
        AccountSessionContractValidator.Validate(securityState);
        ArgumentNullException.ThrowIfNull(sessions);
        if (account.Id != securityState.UserAccountId ||
            securityState.UpdatedAt < account.CreatedAt ||
            sessions.Count > MaximumSessionsPerAccount)
        {
            throw new ArgumentException("Logout-all input does not match the bounded account snapshot.", nameof(sessions));
        }

        if (loggedOutAt < securityState.UpdatedAt)
        {
            throw new ArgumentException("Logout-all time cannot precede the current security state.", nameof(loggedOutAt));
        }

        var updatedSessions = new List<UserSession>(sessions.Count);
        foreach (var session in sessions)
        {
            IdentityContractValidator.Validate(session);
            if (session.UserAccountId != account.Id)
            {
                throw new ArgumentException("Logout-all input contains another account's session.", nameof(sessions));
            }

            updatedSessions.Add(RevokeSession(session, loggedOutAt));
        }

        if (securityState.SecurityVersion == long.MaxValue)
        {
            throw new InvalidOperationException("Account security version cannot be incremented safely.");
        }

        var updatedSecurityState = securityState with
        {
            SecurityVersion = securityState.SecurityVersion + 1,
            UpdatedAt = loggedOutAt,
        };
        AccountSessionContractValidator.Validate(updatedSecurityState);

        var revocations = updatedSessions
            .Select(session => session.TokenFamilyId)
            .Distinct()
            .Select(familyId => new TokenFamilyRevocation(
                IdentityContractValidator.CurrentVersion,
                familyId,
                TokenFamilyRevocationReason.LogoutAll,
                loggedOutAt))
            .ToArray();
        foreach (var revocation in revocations)
        {
            AuthorizationContractValidator.Validate(revocation);
        }

        return new LogoutAllResult(updatedSecurityState, updatedSessions, revocations);
    }

    /// <summary>Rotates one refresh-token record without generating credentials.</summary>
    /// <param name="current">The current stored record.</param>
    /// <param name="successor">A pre-created hashed successor record.</param>
    /// <param name="rotatedAt">The UTC rotation time.</param>
    /// <returns>The deterministic rotation outcome.</returns>
    public static RefreshTokenRotationResult RotateRefreshToken(
        RefreshTokenRecord current,
        RefreshTokenRecord successor,
        DateTimeOffset rotatedAt)
    {
        IdentityContractValidator.Validate(current);
        IdentityContractValidator.Validate(successor);
        ValidateUtc(rotatedAt, nameof(rotatedAt));

        if (current.SessionId != successor.SessionId || current.TokenFamilyId != successor.TokenFamilyId)
        {
            return new RefreshTokenRotationResult(RefreshTokenRotationStatus.FamilyMismatch, current, null);
        }

        if (current.RotatedToTokenId is not null)
        {
            return new RefreshTokenRotationResult(RefreshTokenRotationStatus.AlreadyRotated, current, null);
        }

        if (current.RevokedAt is not null || current.ReuseDetectedAt is not null)
        {
            return new RefreshTokenRotationResult(RefreshTokenRotationStatus.Revoked, current, null);
        }

        if (rotatedAt < current.CreatedAt || rotatedAt >= current.ExpiresAt)
        {
            return new RefreshTokenRotationResult(RefreshTokenRotationStatus.Expired, current, null);
        }

        if (successor.Id == current.Id ||
            FixedTimeEquals(successor.TokenHash, current.TokenHash) ||
            successor.CreatedAt != rotatedAt ||
            successor.RotatedToTokenId is not null ||
            successor.RevokedAt is not null ||
            successor.ReuseDetectedAt is not null)
        {
            return new RefreshTokenRotationResult(RefreshTokenRotationStatus.InvalidSuccessor, current, null);
        }

        return new RefreshTokenRotationResult(
            RefreshTokenRotationStatus.Rotated,
            current with { RotatedToTokenId = successor.Id },
            successor);
    }

    /// <summary>Applies a validated revocation to every matching session and token record.</summary>
    /// <param name="sessions">The bounded session snapshot.</param>
    /// <param name="tokens">The bounded token snapshot.</param>
    /// <param name="revocation">The family-wide revocation.</param>
    /// <returns>The updated snapshots.</returns>
    public static TokenFamilyRevocationResult RevokeFamily(
        IReadOnlyList<UserSession> sessions,
        IReadOnlyList<RefreshTokenRecord> tokens,
        TokenFamilyRevocation revocation)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(tokens);
        AuthorizationContractValidator.Validate(revocation);
        if (sessions.Count > MaximumSessionsPerAccount || tokens.Count > MaximumFamilyRecords)
        {
            throw new ArgumentException("Family-revocation input exceeds the bounded policy limit.");
        }

        var updatedSessions = sessions.Select(session =>
        {
            IdentityContractValidator.Validate(session);
            return session.TokenFamilyId == revocation.TokenFamilyId
                ? RevokeSession(session, revocation.OccurredAt)
                : session;
        }).ToArray();

        var updatedTokens = tokens.Select(token =>
        {
            IdentityContractValidator.Validate(token);
            if (token.TokenFamilyId != revocation.TokenFamilyId)
            {
                return token;
            }

            if (revocation.OccurredAt < token.CreatedAt)
            {
                throw new ArgumentException("Family revocation cannot precede token creation.", nameof(revocation));
            }

            var updated = token with { RevokedAt = token.RevokedAt ?? revocation.OccurredAt };
            IdentityContractValidator.Validate(updated);
            return updated;
        }).ToArray();

        return new TokenFamilyRevocationResult(updatedSessions, updatedTokens);
    }

    private static UserSession RevokeSession(UserSession session, DateTimeOffset revokedAt)
    {
        ValidateUtc(revokedAt, nameof(revokedAt));
        if (revokedAt < session.CreatedAt)
        {
            throw new ArgumentException("Revocation cannot precede session creation.", nameof(revokedAt));
        }

        var updated = session with { RevokedAt = session.RevokedAt ?? revokedAt };
        IdentityContractValidator.Validate(updated);
        return updated;
    }

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be represented in UTC.", parameterName);
        }
    }

    private static bool FixedTimeEquals(string left, string right)
    {
        var leftBytes = Encoding.ASCII.GetBytes(left);
        var rightBytes = Encoding.ASCII.GetBytes(right);
        return CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }
}
