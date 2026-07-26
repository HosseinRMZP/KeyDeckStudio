using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAuthorizationRequestBuilderTests
{
    private static readonly string State = Encode(0x11);
    private static readonly string Nonce = Encode(0x22);
    private static readonly string Challenge = Encode(0x33);

    [Fact]
    public void ExactAttemptBuildsOnlyCanonicalGoogleAuthorizationParameters()
    {
        var attempt = ValidAttempt();

        var result = CommunityGoogleAuthorizationRequestBuilder.Build(attempt);
        var uri = Assert.IsType<Uri>(result.AuthorizationUri);
        var parameters = uri.Query[1..].Split('&');

        Assert.True(result.IsValid);
        Assert.Equal(
            "https://accounts.google.com/o/oauth2/v2/auth",
            uri.GetLeftPart(UriPartial.Path));
        Assert.Equal(
            new[]
            {
                Pair("client_id", attempt.ClientId),
                Pair(
                    "redirect_uri",
                    "https://identity.keydeck.example/identity/google/callback"),
                Pair("response_type", "code"),
                Pair("scope", "openid email profile"),
                Pair("state", State),
                Pair("nonce", Nonce),
                Pair("code_challenge", Challenge),
                Pair("code_challenge_method", "S256"),
            },
            parameters);
    }

    [Theory]
    [MemberData(nameof(InvalidAttempts))]
    public void InvalidAttemptFailsWithoutAuthorizationUri(
        CommunityGoogleAuthorizationAttempt attempt)
    {
        var result = CommunityGoogleAuthorizationRequestBuilder.Build(attempt);

        Assert.False(result.IsValid);
        Assert.Null(result.AuthorizationUri);
    }

    public static TheoryData<CommunityGoogleAuthorizationAttempt> InvalidAttempts()
    {
        var valid = ValidAttempt();
        return new TheoryData<CommunityGoogleAuthorizationAttempt>
        {
            valid with { Version = 2 },
            valid with { PublicOrigin = new Uri("http://identity.keydeck.example/") },
            valid with { PublicOrigin = new Uri("https://identity.keydeck.example/path") },
            valid with { PublicOrigin = new Uri("https://127.0.0.1/") },
            valid with { ClientId = "not-google" },
            valid with { State = State[..42] },
            valid with { State = State[..42] + "B" },
            valid with { Nonce = Nonce[..42] + "=" },
            valid with { Nonce = State },
            valid with
            {
                PkceChallenge = new PkceChallenge(
                    IdentityContractValidator.CurrentVersion,
                    PkceChallengeMethod.S256,
                    Challenge[..42]),
            },
            valid with
            {
                PkceChallenge = new PkceChallenge(
                    IdentityContractValidator.CurrentVersion,
                    (PkceChallengeMethod)1,
                    Challenge),
            },
        };
    }

    [Fact]
    public void AttemptAndResultDiagnosticsRedactEveryCorrelationValue()
    {
        var attempt = ValidAttempt();
        var result = CommunityGoogleAuthorizationRequestBuilder.Build(attempt);
        var attemptText = attempt.ToString();
        var resultText = result.ToString();

        Assert.DoesNotContain(attempt.ClientId, attemptText, StringComparison.Ordinal);
        Assert.DoesNotContain(attempt.State, attemptText, StringComparison.Ordinal);
        Assert.DoesNotContain(attempt.Nonce, attemptText, StringComparison.Ordinal);
        Assert.DoesNotContain(attempt.PkceChallenge.Value, attemptText, StringComparison.Ordinal);
        Assert.DoesNotContain(
            result.AuthorizationUri!.AbsoluteUri,
            resultText,
            StringComparison.Ordinal);
    }

    private static CommunityGoogleAuthorizationAttempt ValidAttempt() =>
        new(
            IdentityContractValidator.CurrentVersion,
            new Uri("https://identity.keydeck.example/"),
            "1234567890-example.apps.googleusercontent.com",
            State,
            Nonce,
            new PkceChallenge(
                IdentityContractValidator.CurrentVersion,
                PkceChallengeMethod.S256,
                Challenge));

    private static string Encode(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private static string Pair(string name, string value) =>
        $"{Uri.EscapeDataString(name)}={Uri.EscapeDataString(value)}";
}
