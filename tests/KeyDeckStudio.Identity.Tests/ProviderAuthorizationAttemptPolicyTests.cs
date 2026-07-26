using System.Security.Cryptography;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Identity.Tests;

public sealed class ProviderAuthorizationAttemptPolicyTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid AttemptId =
        Guid.Parse("62669586-b3de-47f3-808f-44ea290645bb");
    private static readonly string StateHash = Hash(0x11);
    private static readonly string NonceHash = Hash(0x22);
    private static readonly string OtherHash = Hash(0x33);

    [Fact]
    public void ExactLiveAttemptConsumesOnceAndAdvancesRevision()
    {
        var state = ValidState();
        var request = Request(Now.AddMinutes(1));

        var result = ProviderAuthorizationAttemptPolicy.Consume(state, request);

        Assert.Equal(ProviderAuthorizationAttemptConsumeStatus.Consumed, result.Status);
        var consumed = Assert.IsType<ProviderAuthorizationAttemptState>(result.ConsumedState);
        Assert.Equal(request.ConsumedAt, consumed.ConsumedAt);
        Assert.Equal(state.Revision + 1, consumed.Revision);
        Assert.Equal(state.ProviderSecretLease, consumed.ProviderSecretLease);
    }

    [Fact]
    public void MissingOrMismatchedAttemptReturnsOnlyNotFound()
    {
        var state = ValidState();

        AssertNotFound(null, Request(Now.AddMinutes(1)));
        AssertNotFound(
            state,
            Request(Now.AddMinutes(1)) with { AttemptId = Guid.NewGuid() });
        AssertNotFound(
            state,
            Request(Now.AddMinutes(1)) with { StateHash = OtherHash });
    }

    [Fact]
    public void ConsumedAttemptRejectsReplayWithoutReturningState()
    {
        var first = ProviderAuthorizationAttemptPolicy.Consume(
            ValidState(),
            Request(Now.AddMinutes(1)));

        var replay = ProviderAuthorizationAttemptPolicy.Consume(
            first.ConsumedState,
            Request(Now.AddMinutes(2)));

        Assert.Equal(
            ProviderAuthorizationAttemptConsumeStatus.AlreadyConsumed,
            replay.Status);
        Assert.Null(replay.ConsumedState);
    }

    [Fact]
    public void ExpiryIsExclusive()
    {
        var state = ValidState();

        var result = ProviderAuthorizationAttemptPolicy.Consume(
            state,
            Request(state.ExpiresAt));

        Assert.Equal(ProviderAuthorizationAttemptConsumeStatus.Expired, result.Status);
        Assert.Null(result.ConsumedState);
    }

    [Fact]
    public void CallbackBeforeCreationAndRevisionOverflowFailClosed()
    {
        Assert.Throws<ArgumentException>(() =>
            ProviderAuthorizationAttemptPolicy.Consume(
                ValidState(),
                Request(Now.AddTicks(-1))));
        Assert.Throws<InvalidOperationException>(() =>
            ProviderAuthorizationAttemptPolicy.Consume(
                ValidState() with { Revision = long.MaxValue },
                Request(Now.AddMinutes(1))));
    }

    [Theory]
    [MemberData(nameof(InvalidStates))]
    public void MalformedPersistedStateIsRejected(
        ProviderAuthorizationAttemptState state)
    {
        Assert.ThrowsAny<ArgumentException>(() =>
            ProviderAuthorizationAttemptPolicy.Validate(state));
    }

    public static TheoryData<ProviderAuthorizationAttemptState> InvalidStates()
    {
        var valid = ValidState();
        return new TheoryData<ProviderAuthorizationAttemptState>
        {
            valid with { Version = 2 },
            valid with { Id = Guid.Empty },
            valid with { Provider = (ExternalAuthorizationProvider)1 },
            valid with { DesktopRedirectUri = new Uri("https://identity.example.test/callback") },
            valid with
            {
                DesktopPkceChallenge = valid.DesktopPkceChallenge with
                {
                    Value = valid.DesktopPkceChallenge.Value[..42],
                },
            },
            valid with { StateHash = StateHash[..42] },
            valid with { StateHash = StateHash[..42] + "B" },
            valid with { NonceHash = StateHash },
            valid with
            {
                ProviderSecretLease = valid.ProviderSecretLease with
                {
                    ReferenceId = Guid.Empty,
                },
            },
            valid with
            {
                ProviderSecretLease = valid.ProviderSecretLease with
                {
                    OwnerId = Guid.NewGuid(),
                },
            },
            valid with
            {
                ProviderSecretLease = valid.ProviderSecretLease with
                {
                    Purpose = (TransientSecretPurpose)1,
                },
            },
            valid with
            {
                ProviderSecretLease = valid.ProviderSecretLease with
                {
                    ExpiresAt = valid.ExpiresAt.AddTicks(-1),
                },
            },
            valid with { ExpiresAt = valid.CreatedAt },
            valid with { ExpiresAt = valid.CreatedAt.AddMinutes(10).AddTicks(1) },
            valid with { ConsumedAt = valid.ExpiresAt },
            valid with { Revision = 0 },
        };
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void InvalidConsumeRequestFailsBeforeStateLookup(int caseIndex)
    {
        var request = Request(Now.AddMinutes(1));
        request = caseIndex switch
        {
            0 => request with { Version = 2 },
            1 => request with { AttemptId = Guid.Empty },
            2 => request with { StateHash = StateHash[..42] },
            _ => request with { ConsumedAt = request.ConsumedAt.ToOffset(TimeSpan.FromHours(1)) },
        };

        Assert.ThrowsAny<ArgumentException>(() =>
            ProviderAuthorizationAttemptPolicy.Consume(null, request));
    }

    [Fact]
    public void DiagnosticsAndStorePortExposeNoPlaintextProofOrVerifier()
    {
        var state = ValidState();
        var request = Request(Now.AddMinutes(1));
        var propertyNames = new[]
        {
            typeof(ProviderAuthorizationAttemptState),
            typeof(ProviderAuthorizationAttemptConsumeRequest),
            typeof(TransientSecretLease),
        }.SelectMany(type => type.GetProperties())
            .Select(property => property.Name)
            .ToArray();

        Assert.DoesNotContain(StateHash, state.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(NonceHash, state.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(StateHash, request.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("State", propertyNames, StringComparer.Ordinal);
        Assert.DoesNotContain("Nonce", propertyNames, StringComparer.Ordinal);
        Assert.DoesNotContain("PkceVerifier", propertyNames, StringComparer.Ordinal);
        Assert.Single(typeof(IProviderAuthorizationAttemptConsumer).GetMethods());
    }

    private static void AssertNotFound(
        ProviderAuthorizationAttemptState? state,
        ProviderAuthorizationAttemptConsumeRequest request)
    {
        var result = ProviderAuthorizationAttemptPolicy.Consume(state, request);
        Assert.Equal(ProviderAuthorizationAttemptConsumeStatus.NotFound, result.Status);
        Assert.Null(result.ConsumedState);
    }

    private static ProviderAuthorizationAttemptState ValidState()
    {
        var expiresAt = Now.AddMinutes(5);
        return new ProviderAuthorizationAttemptState(
            IdentityContractValidator.CurrentVersion,
            AttemptId,
            ExternalAuthorizationProvider.Google,
            new Uri("http://127.0.0.1:49152/callback/random-path"),
            new PkceChallenge(
                IdentityContractValidator.CurrentVersion,
                PkceChallengeMethod.S256,
                "abcdefghijklmnopqrstuvwxyzABCDE_0123456789A"),
            StateHash,
            NonceHash,
            new TransientSecretLease(
                IdentityContractValidator.CurrentVersion,
                Guid.Parse("b04f50f8-1edf-4e96-86ee-3569bb67820f"),
                AttemptId,
                TransientSecretPurpose.ProviderPkceVerifier,
                Now,
                expiresAt),
            Now,
            expiresAt,
            null,
            1);
    }

    private static ProviderAuthorizationAttemptConsumeRequest Request(
        DateTimeOffset consumedAt) =>
        new(
            IdentityContractValidator.CurrentVersion,
            AttemptId,
            StateHash,
            consumedAt);

    private static string Hash(byte value)
    {
        var input = Enumerable.Repeat(value, 32).ToArray();
        try
        {
            return Convert.ToBase64String(SHA256.HashData(input))
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }
        finally
        {
            CryptographicOperations.ZeroMemory(input);
        }
    }
}
