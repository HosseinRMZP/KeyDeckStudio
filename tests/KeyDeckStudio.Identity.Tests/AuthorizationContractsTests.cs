namespace KeyDeckStudio.Identity.Tests;

public sealed class AuthorizationContractsTests
{
    private const string Hash = "abcdefghijklmnopqrstuvwxyzABCDE_0123456789";
    private const string Challenge = "abcdefghijklmnopqrstuvwxyzABCDE_0123456789A";
    private static readonly DateTimeOffset CreatedAt = new(2026, 7, 20, 10, 0, 0, TimeSpan.Zero);
    private static readonly Uri RedirectUri = new("http://127.0.0.1:49152/callback/random-path");

    [Fact]
    public void ValidAuthorizationContractsPassBoundaryValidation()
    {
        var record = CreateRecord();
        var redemption = CreateRedemption(CreatedAt.AddMinutes(1));

        AuthorizationContractValidator.Validate(record);
        AuthorizationContractValidator.Validate(redemption);
    }

    [Fact]
    public void OnlyS256AndBase64UrlChallengeAreAccepted()
    {
        var unknownMethod = new PkceChallenge(1, (PkceChallengeMethod)99, Challenge);
        var paddedChallenge = new PkceChallenge(1, PkceChallengeMethod.S256, Challenge[..42] + "=");

        Assert.Throws<ArgumentOutOfRangeException>(() => AuthorizationContractValidator.Validate(unknownMethod));
        Assert.Throws<ArgumentException>(() => AuthorizationContractValidator.Validate(paddedChallenge));
    }

    [Fact]
    public void RedirectUriMustBeExactIpLoopbackValue()
    {
        var hostNameLoopback = CreateRecord() with { RedirectUri = new Uri("http://localhost:49152/callback/random-path") };
        var caseChangedPath = new Uri("http://127.0.0.1:49152/callback/RANDOM-path");

        Assert.Throws<ArgumentException>(() => AuthorizationContractValidator.Validate(hostNameLoopback));
        Assert.False(AuthorizationContractValidator.RedirectUrisMatchExactly(RedirectUri, caseChangedPath));
        Assert.True(AuthorizationContractValidator.RedirectUrisMatchExactly(RedirectUri, RedirectUri));
    }

    [Fact]
    public void RedirectUriRequiresExplicitNonPrivilegedPortAndBoundedPath()
    {
        var defaultPort = CreateRecord() with { RedirectUri = new Uri("http://127.0.0.1/callback/random-path") };
        var shortPath = CreateRecord() with { RedirectUri = new Uri("http://127.0.0.1:49152/callback") };

        Assert.Throws<ArgumentException>(() => AuthorizationContractValidator.Validate(defaultPort));
        Assert.Throws<ArgumentException>(() => AuthorizationContractValidator.Validate(shortPath));
    }

    [Fact]
    public void AuthorizationCodeLifetimeIsBounded()
    {
        var longLived = CreateRecord() with { ExpiresAt = CreatedAt.AddMinutes(11) };

        Assert.Throws<ArgumentException>(() => AuthorizationContractValidator.Validate(longLived));
    }

    [Theory]
    [InlineData(AuthorizationCodeConsumeStatus.RedirectMismatch)]
    [InlineData(AuthorizationCodeConsumeStatus.PkceMismatch)]
    [InlineData(AuthorizationCodeConsumeStatus.NotFound)]
    public void MismatchedRedemptionDoesNotConsumeCode(AuthorizationCodeConsumeStatus expected)
    {
        var request = expected switch
        {
            AuthorizationCodeConsumeStatus.RedirectMismatch => CreateRedemption(CreatedAt.AddMinutes(1)) with
            {
                RedirectUri = new Uri("http://127.0.0.1:49152/callback/other-path"),
            },
            AuthorizationCodeConsumeStatus.PkceMismatch => CreateRedemption(CreatedAt.AddMinutes(1)) with
            {
                DerivedPkceChallenge = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcde_0123456789A",
            },
            _ => CreateRedemption(CreatedAt.AddMinutes(1)) with
            {
                CodeHash = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcde_0123456789",
            },
        };

        var result = AuthorizationStateTransitions.TryConsume(CreateRecord(), request);

        Assert.Equal(expected, result.Status);
        Assert.Null(result.ConsumedRecord);
    }

    [Fact]
    public async Task InMemoryFakeAllowsExactlyOneConcurrentConsume()
    {
        var store = new InMemoryAuthorizationCodeConsumer(CreateRecord());
        var attempts = Enumerable.Range(0, 32)
            .Select(_ => store.TryConsumeAsync(CreateRedemption(CreatedAt.AddMinutes(1)), CancellationToken.None).AsTask());

        var results = await Task.WhenAll(attempts);

        Assert.Single(results, result => result.Status == AuthorizationCodeConsumeStatus.Consumed);
        Assert.Equal(31, results.Count(result => result.Status == AuthorizationCodeConsumeStatus.AlreadyConsumed));
    }

    [Fact]
    public void ExpiredCodeCannotBeConsumed()
    {
        var result = AuthorizationStateTransitions.TryConsume(
            CreateRecord(),
            CreateRedemption(CreatedAt.AddMinutes(5)));

        Assert.Equal(AuthorizationCodeConsumeStatus.Expired, result.Status);
    }

    [Fact]
    public void RedemptionBeforeCreationFailsClosed()
    {
        var result = AuthorizationStateTransitions.TryConsume(
            CreateRecord(),
            CreateRedemption(CreatedAt.AddSeconds(-1)));

        Assert.Equal(AuthorizationCodeConsumeStatus.NotFound, result.Status);
        Assert.Null(result.ConsumedRecord);
    }

    [Fact]
    public async Task ReuseDetectionMarksTokenAndRequestsFamilyRevocation()
    {
        var token = new RefreshTokenRecord(
            1,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Hash,
            CreatedAt,
            CreatedAt.AddDays(30),
            null,
            null,
            null);
        var detectedAt = CreatedAt.AddDays(1);
        var result = AuthorizationStateTransitions.DetectRefreshTokenReuse(token, detectedAt);
        var revoker = new InMemoryTokenFamilyRevoker();

        await revoker.RevokeAsync(result.FamilyRevocation, CancellationToken.None);

        Assert.Equal(detectedAt, result.TokenRecord.ReuseDetectedAt);
        Assert.Equal(detectedAt, result.TokenRecord.RevokedAt);
        Assert.Equal(TokenFamilyRevocationReason.ReuseDetected, revoker.Requests.Single().Reason);
        Assert.Equal(token.TokenFamilyId, revoker.Requests.Single().TokenFamilyId);
    }

    [Fact]
    public void AuthorizationDiagnosticsRedactProofValues()
    {
        var recordText = CreateRecord().ToString();
        var requestText = CreateRedemption(CreatedAt.AddMinutes(1)).ToString();

        Assert.DoesNotContain(Hash, recordText, StringComparison.Ordinal);
        Assert.DoesNotContain(Challenge, requestText, StringComparison.Ordinal);
        Assert.Contains("[REDACTED]", recordText, StringComparison.Ordinal);
        Assert.Contains("[REDACTED]", requestText, StringComparison.Ordinal);
    }

    private static AuthorizationCodeRecord CreateRecord() =>
        new(
            1,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Hash,
            RedirectUri,
            Hash,
            Hash,
            new PkceChallenge(1, PkceChallengeMethod.S256, Challenge),
            CreatedAt,
            CreatedAt.AddMinutes(5),
            null);

    private static AuthorizationCodeRedemption CreateRedemption(DateTimeOffset redeemedAt) =>
        new(1, Hash, RedirectUri, Challenge, redeemedAt);

    private sealed class InMemoryAuthorizationCodeConsumer(AuthorizationCodeRecord record) : IAuthorizationCodeConsumer
    {
        private readonly Lock gate = new();
        private AuthorizationCodeRecord current = record;

        public ValueTask<AuthorizationCodeConsumeResult> TryConsumeAsync(
            AuthorizationCodeRedemption request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lock (gate)
            {
                var result = AuthorizationStateTransitions.TryConsume(current, request);
                if (result.ConsumedRecord is not null)
                {
                    current = result.ConsumedRecord;
                }

                return ValueTask.FromResult(result);
            }
        }
    }

    private sealed class InMemoryTokenFamilyRevoker : ITokenFamilyRevoker
    {
        private readonly List<TokenFamilyRevocation> requests = [];

        public IReadOnlyList<TokenFamilyRevocation> Requests => requests;

        public ValueTask RevokeAsync(TokenFamilyRevocation request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AuthorizationContractValidator.Validate(request);
            requests.Add(request);
            return ValueTask.CompletedTask;
        }
    }
}
