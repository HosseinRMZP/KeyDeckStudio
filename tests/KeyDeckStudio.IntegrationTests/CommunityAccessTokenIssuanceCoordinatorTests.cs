using System.Security.Cryptography;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityAccessTokenIssuanceCoordinatorTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AccountId =
        Guid.Parse("62669586-b3de-47f3-808f-44ea290645bb");
    private static readonly Guid SessionId =
        Guid.Parse("b04f50f8-1edf-4e96-86ee-3569bb67820f");
    private static readonly Guid TokenId =
        Guid.Parse("209e59bc-7f14-4762-b1e2-3af7118d2a30");

    [Fact]
    public void ActiveOwnedSessionIssuesExactValidatedClaims()
    {
        using var key = ValidHandle();
        var coordinator = Coordinator(key);

        var result = coordinator.Issue(Account(), Session(), SecurityState());
        var token = Assert.IsType<string>(result.Token);
        var validated = CommunityAccessTokenCodec.Validate(token, key, Context(Now));

        Assert.Equal(CommunityAccessTokenIssuanceStatus.Issued, result.Status);
        Assert.Equal(CommunityAccessTokenValidationStatus.Valid, validated.Status);
        Assert.Equal(AccountId, validated.Envelope!.Subject);
        Assert.Equal(SessionId, validated.Envelope.SessionId);
        Assert.Equal(TokenId, validated.Envelope.TokenId);
        Assert.Equal(7, validated.Envelope.SecurityVersion);
        Assert.Equal(Now, validated.Envelope.IssuedAt);
        Assert.Equal(Now.AddSeconds(-30), validated.Envelope.NotBefore);
        Assert.Equal(Now.AddMinutes(15), validated.Envelope.ExpiresAt);
        Assert.Equal(validated.Envelope.ExpiresAt, result.ExpiresAt);
        Assert.DoesNotContain(token, result.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void TokenExpiryNeverExceedsSessionExpiry()
    {
        using var key = ValidHandle();
        var session = Session() with { ExpiresAt = Now.AddMinutes(3).AddMilliseconds(900) };

        var result = Coordinator(key).Issue(Account(), session, SecurityState());
        var validated = CommunityAccessTokenCodec.Validate(
            Assert.IsType<string>(result.Token),
            key,
            Context(Now));

        Assert.Equal(Now.AddMinutes(3), validated.Envelope!.ExpiresAt);
        Assert.Equal(validated.Envelope.ExpiresAt, result.ExpiresAt);
    }

    [Theory]
    [InlineData(UserAccountStatus.Suspended)]
    [InlineData(UserAccountStatus.DeletionPending)]
    [InlineData(UserAccountStatus.Deleted)]
    public void UnavailableAccountCannotReceiveToken(UserAccountStatus status)
    {
        using var key = ValidHandle();

        var result = Coordinator(key).Issue(
            Account() with { Status = status },
            Session(),
            SecurityState());

        Assert.Equal(CommunityAccessTokenIssuanceStatus.AccountUnavailable, result.Status);
        Assert.Null(result.Token);
        Assert.Null(result.ExpiresAt);
    }

    [Fact]
    public void ForeignSessionOrSecurityStateFailsOwnership()
    {
        using var key = ValidHandle();
        var coordinator = Coordinator(key);

        Assert.Equal(
            CommunityAccessTokenIssuanceStatus.OwnershipMismatch,
            coordinator.Issue(
                Account(),
                Session() with { UserAccountId = Guid.NewGuid() },
                SecurityState()).Status);
        Assert.Equal(
            CommunityAccessTokenIssuanceStatus.OwnershipMismatch,
            coordinator.Issue(
                Account(),
                Session(),
                SecurityState() with { UserAccountId = Guid.NewGuid() }).Status);
    }

    [Fact]
    public void RevokedExpiredAndFutureSessionsFailClosed()
    {
        using var key = ValidHandle();
        var coordinator = Coordinator(key);

        AssertUnavailable(coordinator, Session() with { RevokedAt = Now.AddMinutes(-1) });
        AssertUnavailable(coordinator, Session() with { ExpiresAt = Now });
        AssertUnavailable(
            coordinator,
            Session() with
            {
                CreatedAt = Now.AddMinutes(1),
                ExpiresAt = Now.AddMinutes(20),
            });
    }

    [Fact]
    public void FutureAccountOrSecuritySnapshotFailsClosed()
    {
        using var key = ValidHandle();
        var coordinator = Coordinator(key);

        Assert.Equal(
            CommunityAccessTokenIssuanceStatus.SessionUnavailable,
            coordinator.Issue(
                Account() with { UpdatedAt = Now.AddMinutes(1) },
                Session(),
                SecurityState()).Status);
        Assert.Equal(
            CommunityAccessTokenIssuanceStatus.SessionUnavailable,
            coordinator.Issue(
                Account(),
                Session(),
                SecurityState() with { UpdatedAt = Now.AddMinutes(1) }).Status);
    }

    [Fact]
    public void InvalidContractsClockAndGeneratedIdFailClosed()
    {
        using var key = ValidHandle();

        Assert.Equal(
            CommunityAccessTokenIssuanceStatus.InvalidInput,
            Coordinator(key).Issue(
                Account() with { Version = 2 },
                Session(),
                SecurityState()).Status);
        Assert.Equal(
            CommunityAccessTokenIssuanceStatus.InvalidInput,
            Coordinator(key, Now.ToOffset(TimeSpan.FromHours(1))).Issue(
                Account(),
                Session(),
                SecurityState()).Status);
        Assert.Equal(
            CommunityAccessTokenIssuanceStatus.InvalidInput,
            Coordinator(key, Now, Guid.Empty).Issue(
                Account(),
                Session(),
                SecurityState()).Status);
    }

    [Fact]
    public void DisposedSignerFailsWithoutReturningToken()
    {
        using var key = ValidHandle();
        var coordinator = Coordinator(key);
        key.Dispose();

        var result = coordinator.Issue(Account(), Session(), SecurityState());

        Assert.Equal(CommunityAccessTokenIssuanceStatus.SigningUnavailable, result.Status);
        Assert.Null(result.Token);
    }

    [Fact]
    public void InvalidOptionsAreRejectedAtComposition()
    {
        using var key = ValidHandle();

        Assert.ThrowsAny<ArgumentException>(() =>
            new CommunityAccessTokenIssuanceCoordinator(
                Options() with { Issuer = new Uri("http://identity.example.test/") },
                new FixedTimeSource(Now),
                new FixedIdSource(TokenId),
                key));
        Assert.ThrowsAny<ArgumentException>(() =>
            new CommunityAccessTokenIssuanceCoordinator(
                Options() with { KeyId = "short" },
                new FixedTimeSource(Now),
                new FixedIdSource(TokenId),
                key));
    }

    private static void AssertUnavailable(
        CommunityAccessTokenIssuanceCoordinator coordinator,
        UserSession session)
    {
        var result = coordinator.Issue(Account(), session, SecurityState());
        Assert.Equal(CommunityAccessTokenIssuanceStatus.SessionUnavailable, result.Status);
        Assert.Null(result.Token);
    }

    private static CommunityAccessTokenIssuanceCoordinator Coordinator(
        CommunityEs256SigningKeyHandle key,
        DateTimeOffset? now = null,
        Guid? tokenId = null) =>
        new(
            Options(),
            new FixedTimeSource(now ?? Now),
            new FixedIdSource(tokenId ?? TokenId),
            key);

    private static CommunityAccessTokenIssuanceOptions Options() =>
        new(
            new Uri("https://identity.example.test/"),
            new Uri("https://api.example.test/"),
            "signing_key_01");

    private static UserAccount Account() =>
        new(
            IdentityContractValidator.CurrentVersion,
            AccountId,
            UserAccountStatus.Active,
            Now.AddDays(-1),
            Now.AddMinutes(-1));

    private static UserSession Session() =>
        new(
            IdentityContractValidator.CurrentVersion,
            SessionId,
            AccountId,
            Guid.Parse("e82edff0-2540-4a72-a20c-c01faf041b9a"),
            Now.AddHours(-1),
            Now.AddHours(1),
            null);

    private static AccountSecurityState SecurityState() =>
        new(
            IdentityContractValidator.CurrentVersion,
            AccountId,
            7,
            Now.AddMinutes(-1));

    private static AccessTokenValidationContext Context(DateTimeOffset evaluatedAt) =>
        new(
            IdentityContractValidator.CurrentVersion,
            Options().Issuer,
            Options().Audience,
            Options().KeyId,
            7,
            evaluatedAt);

    private static CommunityEs256SigningKeyHandle ValidHandle()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var payload = key.ExportPkcs8PrivateKey();
        try
        {
            using var secret = ProtectedConfigurationSecret.Create(payload);
            return Assert.IsType<CommunityEs256SigningKeyHandle>(
                CommunityEs256SigningKeyHandle.Create(secret).Handle);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(payload);
        }
    }

    private sealed class FixedTimeSource(DateTimeOffset value)
        : ICommunityAccessTokenTimeSource
    {
        public DateTimeOffset GetUtcNow() => value;
    }

    private sealed class FixedIdSource(Guid value)
        : ICommunityAccessTokenIdSource
    {
        public Guid CreateTokenId() => value;
    }
}
