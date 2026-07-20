using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed class IdentityApiContractsTests
{
    private const string Hash = "abcdefghijklmnopqrstuvwxyzABCDE_0123456789";
    private const string NonceHash = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcde_0123456789";
    private const string Challenge = "abcdefghijklmnopqrstuvwxyzABCDE_0123456789A";
    private const string ProviderSubject = "sensitive-provider-subject";
    private static readonly DateTimeOffset Now = new(2026, 7, 20, 16, 0, 0, TimeSpan.Zero);
    private static readonly Uri RedirectUri = new("http://127.0.0.1:49152/callback/random-path");

    [Fact]
    public void EveryTransportNeutralRequestPassesWhenBounded()
    {
        var context = CreateContext();
        var start = new AuthorizationStartApiRequest(
            context,
            RedirectUri,
            new PkceChallenge(1, PkceChallengeMethod.S256, Challenge),
            Hash,
            NonceHash);
        var callback = new ProviderCallbackCompletionApiRequest(
            context,
            Guid.NewGuid(),
            Hash,
            NonceHash,
            new ExternalIdentityKey(1, new Uri("https://accounts.example.test"), ProviderSubject));
        var redemption = new AuthorizationCodeRedeemApiRequest(
            context,
            new AuthorizationCodeRedemption(1, Hash, RedirectUri, Challenge, Now));
        var refresh = new RefreshSessionApiRequest(context, Guid.NewGuid(), Hash);
        var logout = new LogoutApiRequest(context, Guid.NewGuid());
        var logoutAll = new LogoutAllApiRequest(context, Guid.NewGuid());

        IdentityApiContractValidator.Validate(start, Now);
        IdentityApiContractValidator.Validate(callback, Now);
        IdentityApiContractValidator.Validate(redemption, Now);
        IdentityApiContractValidator.Validate(refresh, Now);
        IdentityApiContractValidator.Validate(logout, Now);
        IdentityApiContractValidator.Validate(logoutAll, Now);
    }

    [Fact]
    public void UnsupportedProtocolVersionFailsClosed()
    {
        var request = new LogoutApiRequest(CreateContext() with { Version = 2 }, Guid.NewGuid());

        Assert.Throws<ArgumentOutOfRangeException>(() => IdentityApiContractValidator.Validate(request, Now));
    }

    [Fact]
    public void StaleAndFutureDatedRequestsFailClosed()
    {
        var stale = new LogoutApiRequest(
            CreateContext() with { RequestedAt = Now.AddMinutes(-3), DeadlineAt = Now.AddMinutes(-1) },
            Guid.NewGuid());
        var future = new LogoutApiRequest(
            CreateContext() with { RequestedAt = Now.AddMinutes(1), DeadlineAt = Now.AddMinutes(2) },
            Guid.NewGuid());

        Assert.Throws<ArgumentException>(() => IdentityApiContractValidator.Validate(stale, Now));
        Assert.Throws<ArgumentException>(() => IdentityApiContractValidator.Validate(future, Now));
    }

    [Fact]
    public void OversizedOrMalformedProofFailsClosed()
    {
        var oversized = new RefreshSessionApiRequest(CreateContext(), Guid.NewGuid(), new string('A', 513));
        var malformed = new RefreshSessionApiRequest(CreateContext(), Guid.NewGuid(), new string('!', 32));

        Assert.Throws<ArgumentException>(() => IdentityApiContractValidator.Validate(oversized, Now));
        Assert.Throws<ArgumentException>(() => IdentityApiContractValidator.Validate(malformed, Now));
    }

    [Fact]
    public void StateAndNonceMustBeIndependent()
    {
        var request = new AuthorizationStartApiRequest(
            CreateContext(),
            RedirectUri,
            new PkceChallenge(1, PkceChallengeMethod.S256, Challenge),
            Hash,
            Hash);

        Assert.Throws<ArgumentException>(() => IdentityApiContractValidator.Validate(request, Now));
    }

    [Fact]
    public void MissingRequestOrCancellationIdFailsClosed()
    {
        var missingRequest = new LogoutApiRequest(CreateContext() with { RequestId = Guid.Empty }, Guid.NewGuid());
        var missingCancellation = new LogoutApiRequest(
            CreateContext() with { CancellationReferenceId = Guid.Empty },
            Guid.NewGuid());

        Assert.Throws<ArgumentException>(() => IdentityApiContractValidator.Validate(missingRequest, Now));
        Assert.Throws<ArgumentException>(() => IdentityApiContractValidator.Validate(missingCancellation, Now));
    }

    [Fact]
    public void RedemptionTimestampMustMatchRequestContext()
    {
        var request = new AuthorizationCodeRedeemApiRequest(
            CreateContext(),
            new AuthorizationCodeRedemption(1, Hash, RedirectUri, Challenge, Now.AddSeconds(-1)));

        Assert.Throws<ArgumentException>(() => IdentityApiContractValidator.Validate(request, Now));
    }

    [Fact]
    public void SensitiveRequestDiagnosticsAreRedacted()
    {
        var context = CreateContext();
        var start = new AuthorizationStartApiRequest(
            context,
            RedirectUri,
            new PkceChallenge(1, PkceChallengeMethod.S256, Challenge),
            Hash,
            NonceHash);
        var callback = new ProviderCallbackCompletionApiRequest(
            context,
            Guid.NewGuid(),
            Hash,
            NonceHash,
            new ExternalIdentityKey(1, new Uri("https://accounts.example.test"), ProviderSubject));
        var refresh = new RefreshSessionApiRequest(context, Guid.NewGuid(), Hash);

        Assert.DoesNotContain(Hash, start.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Challenge, start.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(ProviderSubject, callback.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Hash, refresh.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void PublicFailuresContainOnlyGenericInformation()
    {
        var context = CreateContext();
        var result = IdentityApiContractValidator.CreatePublicFailure(
            context,
            IdentityPublicErrorCode.AuthenticationFailed);
        var errorNames = Enum.GetNames<IdentityPublicErrorCode>();

        Assert.Equal(context.RequestId, result.RequestId);
        Assert.Equal(IdentityPublicOutcome.Rejected, result.Outcome);
        Assert.DoesNotContain(errorNames, name => name.Contains("Account", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(errorNames, name => name.Contains("Provider", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(errorNames, name => name.Contains("Token", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ApiContractsExposeNoPlaintextCredentialProperty()
    {
        var propertyNames = new[]
        {
            typeof(AuthorizationStartApiRequest),
            typeof(ProviderCallbackCompletionApiRequest),
            typeof(AuthorizationCodeRedeemApiRequest),
            typeof(RefreshSessionApiRequest),
            typeof(LogoutApiRequest),
            typeof(LogoutAllApiRequest),
        }.SelectMany(type => type.GetProperties()).Select(property => property.Name).ToArray();

        Assert.DoesNotContain("ProviderToken", propertyNames);
        Assert.DoesNotContain("AuthorizationCode", propertyNames);
        Assert.DoesNotContain("RefreshToken", propertyNames);
        Assert.DoesNotContain("ClientSecret", propertyNames);
        Assert.Contains("RefreshCredentialHash", propertyNames);
        Assert.False(FutureFeatureDefaults.Values[FutureProductFeature.Accounts]);
    }

    private static IdentityApiRequestContext CreateContext() =>
        new(1, Guid.NewGuid(), Now, Now.AddMinutes(1), Guid.NewGuid());
}
