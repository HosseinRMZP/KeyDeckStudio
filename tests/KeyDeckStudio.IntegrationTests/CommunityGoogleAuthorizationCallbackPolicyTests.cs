using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAuthorizationCallbackPolicyTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);
    private static readonly string State = Encode(0x11);
    private static readonly string StateHash = Hash(0x11);
    private static readonly string NonceHash = Hash(0x22);

    [Fact]
    public void SuccessAndClosedErrorsMapToGenericPublicOutcomes()
    {
        Assert.Equal(
            CommunityGoogleCallbackPublicStatus.Continue,
            CommunityGoogleAuthorizationCallbackPolicy.MapPublicStatus(Success()));
        Assert.Equal(
            CommunityGoogleCallbackPublicStatus.Cancelled,
            CommunityGoogleAuthorizationCallbackPolicy.MapPublicStatus(
                Error(CommunityGoogleAuthorizationError.AccessDenied)));
        Assert.Equal(
            CommunityGoogleCallbackPublicStatus.Failed,
            CommunityGoogleAuthorizationCallbackPolicy.MapPublicStatus(
                Error(CommunityGoogleAuthorizationError.ServerError)));
        Assert.Equal(
            CommunityGoogleCallbackPublicStatus.Failed,
            CommunityGoogleAuthorizationCallbackPolicy.MapPublicStatus(
                Error(CommunityGoogleAuthorizationError.TemporarilyUnavailable)));
    }

    [Theory]
    [MemberData(nameof(InvalidCallbacks))]
    public void MalformedCallbackIsRejected(
        CommunityGoogleAuthorizationCallback callback)
    {
        Assert.ThrowsAny<ArgumentException>(() =>
            CommunityGoogleAuthorizationCallbackPolicy.Validate(callback));
    }

    public static TheoryData<CommunityGoogleAuthorizationCallback> InvalidCallbacks()
    {
        var success = Success();
        return new TheoryData<CommunityGoogleAuthorizationCallback>
        {
            success with { Version = 2 },
            success with { AuthorizationAttemptId = Guid.Empty },
            success with { State = State[..42] },
            success with { State = State[..42] + "B" },
            success with { AuthorizationCode = null },
            success with { Error = CommunityGoogleAuthorizationError.AccessDenied },
            success with { AuthorizationCode = "" },
            success with { AuthorizationCode = "code with space" },
            success with { AuthorizationCode = new string('A', 2049) },
            Error(CommunityGoogleAuthorizationError.AccessDenied) with
            {
                Error = (CommunityGoogleAuthorizationError)3,
            },
        };
    }

    [Fact]
    public void CallbackDiagnosticsRedactCodeStateAndAttempt()
    {
        var callback = Success();
        var text = callback.ToString();

        Assert.DoesNotContain(callback.State, text, StringComparison.Ordinal);
        Assert.DoesNotContain(callback.AuthorizationCode!, text, StringComparison.Ordinal);
        Assert.DoesNotContain(
            callback.AuthorizationAttemptId.ToString(),
            text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void ConsumedGoogleAttemptAndBorrowedSecretsFormValidExchange()
    {
        using var code = Secret("provider-code");
        using var verifier = Secret("abcdefghijklmnopqrstuvwxyzABCDE_0123456789A");
        var request = new CommunityGoogleAuthorizationCodeExchangeRequest(
            IdentityContractValidator.CurrentVersion,
            ConsumedAttempt(),
            code,
            verifier);

        CommunityGoogleAuthorizationCallbackPolicy.Validate(request);

        Assert.DoesNotContain("provider-code", request.ToString(), StringComparison.Ordinal);
        Assert.False(code.IsDisposed);
        Assert.False(verifier.IsDisposed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void InvalidExchangeInputFailsClosed(int caseIndex)
    {
        using var code = Secret(caseIndex == 2 ? "bad code" : "provider-code");
        using var verifier = Secret(
            caseIndex == 3
                ? "invalid!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!"
                : "abcdefghijklmnopqrstuvwxyzABCDE_0123456789A");
        if (caseIndex == 4)
        {
            code.Dispose();
        }

        var attempt = ConsumedAttempt();
        if (caseIndex == 1)
        {
            attempt = attempt with { ConsumedAt = null, Revision = 1 };
        }

        var request = new CommunityGoogleAuthorizationCodeExchangeRequest(
            caseIndex == 0 ? 2 : IdentityContractValidator.CurrentVersion,
            attempt,
            code,
            verifier);

        Assert.ThrowsAny<ArgumentException>(() =>
            CommunityGoogleAuthorizationCallbackPolicy.Validate(request));
    }

    [Fact]
    public void ExchangeResultAllowsOnlyCanonicalVerifiedGoogleIdentity()
    {
        var verified = new CommunityGoogleAuthorizationCodeExchangeResult(
            CommunityGoogleCodeExchangeStatus.Verified,
            new ExternalIdentityKey(
                IdentityContractValidator.CurrentVersion,
                CommunityGoogleAuthorizationCallbackPolicy.CanonicalGoogleIssuer,
                "google-subject-123"));
        var rejected = new CommunityGoogleAuthorizationCodeExchangeResult(
            CommunityGoogleCodeExchangeStatus.Rejected,
            null);
        var unavailable = new CommunityGoogleAuthorizationCodeExchangeResult(
            CommunityGoogleCodeExchangeStatus.Unavailable,
            null);

        CommunityGoogleAuthorizationCallbackPolicy.Validate(verified);
        CommunityGoogleAuthorizationCallbackPolicy.Validate(rejected);
        CommunityGoogleAuthorizationCallbackPolicy.Validate(unavailable);

        Assert.DoesNotContain(
            verified.VerifiedIdentity!.Subject,
            verified.ToString(),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void InvalidExchangeResultFailsClosed(int caseIndex)
    {
        var identity = new ExternalIdentityKey(
            IdentityContractValidator.CurrentVersion,
            caseIndex == 2
                ? new Uri("https://other.example.test")
                : CommunityGoogleAuthorizationCallbackPolicy.CanonicalGoogleIssuer,
            "subject");
        var result = caseIndex switch
        {
            0 => new CommunityGoogleAuthorizationCodeExchangeResult(
                CommunityGoogleCodeExchangeStatus.Verified,
                null),
            1 => new CommunityGoogleAuthorizationCodeExchangeResult(
                CommunityGoogleCodeExchangeStatus.Rejected,
                identity),
            _ => new CommunityGoogleAuthorizationCodeExchangeResult(
                CommunityGoogleCodeExchangeStatus.Verified,
                identity),
        };

        Assert.ThrowsAny<ArgumentException>(() =>
            CommunityGoogleAuthorizationCallbackPolicy.Validate(result));
    }

    [Fact]
    public void ExchangePortCannotReturnProviderTokens()
    {
        var resultProperties = typeof(CommunityGoogleAuthorizationCodeExchangeResult)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();

        Assert.Single(typeof(ICommunityGoogleAuthorizationCodeExchange).GetMethods());
        Assert.DoesNotContain(
            resultProperties,
            name => name.Contains("Token", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(
            resultProperties,
            name => name.Contains("Code", StringComparison.OrdinalIgnoreCase));
    }

    private static CommunityGoogleAuthorizationCallback Success() =>
        new(
            IdentityContractValidator.CurrentVersion,
            Guid.Parse("62669586-b3de-47f3-808f-44ea290645bb"),
            State,
            "4/provider-authorization-code",
            null);

    private static CommunityGoogleAuthorizationCallback Error(
        CommunityGoogleAuthorizationError error) =>
        new(
            IdentityContractValidator.CurrentVersion,
            Guid.Parse("62669586-b3de-47f3-808f-44ea290645bb"),
            State,
            null,
            error);

    private static ProviderAuthorizationAttemptState ConsumedAttempt()
    {
        var id = Guid.Parse("62669586-b3de-47f3-808f-44ea290645bb");
        var expiresAt = Now.AddMinutes(5);
        return new ProviderAuthorizationAttemptState(
            IdentityContractValidator.CurrentVersion,
            id,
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
                id,
                TransientSecretPurpose.ProviderPkceVerifier,
                Now,
                expiresAt),
            Now,
            expiresAt,
            Now.AddMinutes(1),
            2);
    }

    private static ProtectedConfigurationSecret Secret(string value)
    {
        var bytes = Encoding.ASCII.GetBytes(value);
        try
        {
            return ProtectedConfigurationSecret.Create(bytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    private static string Encode(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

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
