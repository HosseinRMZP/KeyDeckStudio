namespace KeyDeckStudio.Identity.Tests;

public sealed class AccountSessionPoliciesTests
{
    private const string TokenHash1 = "abcdefghijklmnopqrstuvwxyzABCDE_0123456789";
    private const string TokenHash2 = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcde_0123456789";
    private static readonly DateTimeOffset Now = new(2026, 7, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly ExternalIdentityKey IdentityKey =
        new(1, new Uri("https://accounts.example.test"), "stable-subject-1");

    [Fact]
    public void LinkPolicyUsesIssuerAndSubjectWithoutEmailMergeInput()
    {
        var account = CreateAccount();
        var request = CreateLinkRequest(account.Id, Now.AddMinutes(-1));

        var decision = AccountLinkingPolicies.EvaluateLink(account, request, null);
        var propertyNames = typeof(ExternalIdentityKey).GetProperties().Select(property => property.Name);

        Assert.Equal(AccountLinkDecision.Allowed, decision);
        Assert.DoesNotContain("Email", propertyNames);
    }

    [Fact]
    public void LinkPolicyDistinguishesExistingOwnerAndConflict()
    {
        var account = CreateAccount();
        var request = CreateLinkRequest(account.Id, Now.AddMinutes(-1));
        var ownLink = CreateLink(account.Id);
        var foreignLink = ownLink with { UserAccountId = Guid.NewGuid() };

        Assert.Equal(AccountLinkDecision.AlreadyLinked, AccountLinkingPolicies.EvaluateLink(account, request, ownLink));
        Assert.Equal(
            AccountLinkDecision.LinkedToDifferentAccount,
            AccountLinkingPolicies.EvaluateLink(account, request, foreignLink));
    }

    [Fact]
    public void SensitiveLinkOperationsRequireRecentAuthentication()
    {
        var account = CreateAccount();
        var staleLink = CreateLinkRequest(account.Id, Now.AddMinutes(-11));
        var identityLink = CreateLink(account.Id);
        var staleUnlink = new AccountUnlinkRequest(1, account.Id, identityLink.Id, Now.AddMinutes(-11), Now);

        Assert.Equal(
            AccountLinkDecision.RecentAuthenticationRequired,
            AccountLinkingPolicies.EvaluateLink(account, staleLink, null));
        Assert.Equal(
            AccountUnlinkDecision.RecentAuthenticationRequired,
            AccountLinkingPolicies.EvaluateUnlink(account, staleUnlink, [identityLink]));
    }

    [Fact]
    public void UnlinkPolicyPreservesFinalUsableIdentity()
    {
        var account = CreateAccount();
        var first = CreateLink(account.Id);
        var request = new AccountUnlinkRequest(1, account.Id, first.Id, Now.AddMinutes(-1), Now);
        var second = CreateLink(account.Id) with
        {
            Id = Guid.NewGuid(),
            IdentityKey = new ExternalIdentityKey(1, new Uri("https://login.example.test"), "stable-subject-2"),
        };

        Assert.Equal(
            AccountUnlinkDecision.WouldRemoveFinalIdentity,
            AccountLinkingPolicies.EvaluateUnlink(account, request, [first]));
        Assert.Equal(
            AccountUnlinkDecision.Allowed,
            AccountLinkingPolicies.EvaluateUnlink(account, request, [first, second]));
    }

    [Fact]
    public void SuspendedAccountCannotLinkOrUnlink()
    {
        var account = CreateAccount() with { Status = UserAccountStatus.Suspended };
        var link = CreateLink(account.Id);
        var linkRequest = CreateLinkRequest(account.Id, Now.AddMinutes(-1));
        var unlinkRequest = new AccountUnlinkRequest(1, account.Id, link.Id, Now.AddMinutes(-1), Now);

        Assert.Equal(AccountLinkDecision.AccountUnavailable, AccountLinkingPolicies.EvaluateLink(account, linkRequest, null));
        Assert.Equal(
            AccountUnlinkDecision.AccountUnavailable,
            AccountLinkingPolicies.EvaluateUnlink(account, unlinkRequest, [link]));
    }

    [Fact]
    public void LogoutRevokesSessionAndRequestsFamilyRevocation()
    {
        var session = CreateSession(Guid.NewGuid(), Guid.NewGuid());

        var result = SessionLifecycleTransitions.Logout(session, Now);

        Assert.Equal(Now, result.Session.RevokedAt);
        Assert.Equal(session.TokenFamilyId, result.FamilyRevocation.TokenFamilyId);
        Assert.Equal(TokenFamilyRevocationReason.Logout, result.FamilyRevocation.Reason);
    }

    [Fact]
    public void LogoutAllIncrementsSecurityVersionAndDeduplicatesFamilies()
    {
        var account = CreateAccount();
        var family = Guid.NewGuid();
        var sessions = new[]
        {
            CreateSession(account.Id, family),
            CreateSession(account.Id, family) with { Id = Guid.NewGuid() },
            CreateSession(account.Id, Guid.NewGuid()) with { Id = Guid.NewGuid() },
        };
        var securityState = new AccountSecurityState(1, account.Id, 7, Now.AddHours(-1));

        var result = SessionLifecycleTransitions.LogoutAll(account, securityState, sessions, Now);

        Assert.Equal(8, result.SecurityState.SecurityVersion);
        Assert.All(result.Sessions, session => Assert.Equal(Now, session.RevokedAt));
        Assert.Equal(2, result.FamilyRevocations.Count);
        Assert.All(result.FamilyRevocations, request => Assert.Equal(TokenFamilyRevocationReason.LogoutAll, request.Reason));
    }

    [Fact]
    public void RefreshRotationLinksFreshSuccessor()
    {
        var current = CreateToken(Guid.NewGuid(), Guid.NewGuid(), TokenHash1, Now.AddHours(-1));
        var successor = CreateToken(current.SessionId, current.TokenFamilyId, TokenHash2, Now);

        var result = SessionLifecycleTransitions.RotateRefreshToken(current, successor, Now);

        Assert.Equal(RefreshTokenRotationStatus.Rotated, result.Status);
        Assert.Equal(successor.Id, result.CurrentToken.RotatedToTokenId);
        Assert.Equal(successor, result.SuccessorToken);
    }

    [Theory]
    [InlineData(RefreshTokenRotationStatus.AlreadyRotated)]
    [InlineData(RefreshTokenRotationStatus.Revoked)]
    [InlineData(RefreshTokenRotationStatus.Expired)]
    [InlineData(RefreshTokenRotationStatus.FamilyMismatch)]
    [InlineData(RefreshTokenRotationStatus.InvalidSuccessor)]
    public void RefreshRotationFailsClosed(RefreshTokenRotationStatus expected)
    {
        var current = CreateToken(Guid.NewGuid(), Guid.NewGuid(), TokenHash1, Now.AddHours(-1));
        var successor = CreateToken(current.SessionId, current.TokenFamilyId, TokenHash2, Now);

        (current, successor) = expected switch
        {
            RefreshTokenRotationStatus.AlreadyRotated => (current with { RotatedToTokenId = Guid.NewGuid() }, successor),
            RefreshTokenRotationStatus.Revoked => (current with { RevokedAt = Now.AddMinutes(-1) }, successor),
            RefreshTokenRotationStatus.Expired =>
                (current with { ExpiresAt = Now }, successor),
            RefreshTokenRotationStatus.FamilyMismatch =>
                (current, successor with { TokenFamilyId = Guid.NewGuid() }),
            _ => (current, successor with { TokenHash = TokenHash1 }),
        };

        var result = SessionLifecycleTransitions.RotateRefreshToken(current, successor, Now);

        Assert.Equal(expected, result.Status);
        Assert.Null(result.SuccessorToken);
    }

    [Fact]
    public void FamilyRevocationOnlyChangesMatchingFamilyAndIsIdempotent()
    {
        var accountId = Guid.NewGuid();
        var family = Guid.NewGuid();
        var otherFamily = Guid.NewGuid();
        var session = CreateSession(accountId, family);
        var otherSession = CreateSession(accountId, otherFamily);
        var token = CreateToken(session.Id, family, TokenHash1, Now.AddHours(-1));
        var otherToken = CreateToken(otherSession.Id, otherFamily, TokenHash2, Now.AddHours(-1));
        var revocation = new TokenFamilyRevocation(1, family, TokenFamilyRevocationReason.SecurityEvent, Now);

        var first = SessionLifecycleTransitions.RevokeFamily([session, otherSession], [token, otherToken], revocation);
        var second = SessionLifecycleTransitions.RevokeFamily(first.Sessions, first.Tokens, revocation);

        Assert.Equal(Now, second.Sessions[0].RevokedAt);
        Assert.Null(second.Sessions[1].RevokedAt);
        Assert.Equal(Now, second.Tokens[0].RevokedAt);
        Assert.Null(second.Tokens[1].RevokedAt);
    }

    private static UserAccount CreateAccount() =>
        new(1, Guid.NewGuid(), UserAccountStatus.Active, Now.AddDays(-1), Now.AddHours(-1));

    private static AccountLinkRequest CreateLinkRequest(Guid accountId, DateTimeOffset authenticatedAt) =>
        new(1, accountId, IdentityKey, authenticatedAt, Now);

    private static AccountIdentityLink CreateLink(Guid accountId) =>
        new(1, Guid.NewGuid(), accountId, IdentityKey, Now.AddHours(-1));

    private static UserSession CreateSession(Guid accountId, Guid familyId) =>
        new(1, Guid.NewGuid(), accountId, familyId, Now.AddHours(-1), Now.AddDays(30), null);

    private static RefreshTokenRecord CreateToken(
        Guid sessionId,
        Guid familyId,
        string hash,
        DateTimeOffset createdAt) =>
        new(1, Guid.NewGuid(), sessionId, familyId, hash, createdAt, createdAt.AddDays(30), null, null, null);
}
