using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleRs256IdTokenVerifierTests
{
    private const string ClientId =
        "1234567890-rs256-verifier.apps.googleusercontent.com";
    private const string KeyId = "google-test-key-1";
    private const string RawNonce =
        "QUJDREVGR0hJSktMTU5PUFFSU1RVVldYWVo3ODkwMTI";
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("https://accounts.google.com")]
    [InlineData("accounts.google.com")]
    public async Task ValidSignedTokenReturnsOnlyCanonicalIdentity(string issuer)
    {
        using var rsa = RSA.Create(2048);
        var snapshot = Snapshot(rsa);
        using var token = Secret(Issue(rsa, Claims(issuer: issuer)));

        var result = await new CommunityGoogleRs256IdTokenVerifier(snapshot)
            .VerifyAsync(Request(token), CancellationToken.None);

        Assert.Equal(CommunityGoogleIdTokenVerificationStatus.Verified, result.Status);
        Assert.Equal(
            CommunityGoogleAuthorizationCallbackPolicy.CanonicalGoogleIssuer,
            result.VerifiedIdentity!.Issuer);
        Assert.Equal("google-subject-123", result.VerifiedIdentity.Subject);
    }

    [Fact]
    public async Task MultipleAudiencesRequireMatchingAuthorizedPresenter()
    {
        using var rsa = RSA.Create(2048);
        var snapshot = Snapshot(rsa);
        var claims = Claims();
        claims["aud"] = new[] { "other-client", ClientId };
        claims["azp"] = ClientId;
        using var token = Secret(Issue(rsa, claims));

        var result = await new CommunityGoogleRs256IdTokenVerifier(snapshot)
            .VerifyAsync(Request(token), CancellationToken.None);

        Assert.Equal(CommunityGoogleIdTokenVerificationStatus.Verified, result.Status);
    }

    [Theory]
    [InlineData(InvalidClaim.WrongIssuer)]
    [InlineData(InvalidClaim.WrongAudience)]
    [InlineData(InvalidClaim.MissingPresenter)]
    [InlineData(InvalidClaim.WrongPresenter)]
    [InlineData(InvalidClaim.Expired)]
    [InlineData(InvalidClaim.FutureIssuedAt)]
    [InlineData(InvalidClaim.ExcessiveLifetime)]
    [InlineData(InvalidClaim.WrongNonce)]
    [InlineData(InvalidClaim.MissingNonce)]
    [InlineData(InvalidClaim.MissingSubject)]
    [InlineData(InvalidClaim.InvalidSubject)]
    [InlineData(InvalidClaim.DuplicateAudience)]
    public async Task InvalidVerifiedClaimsFailClosed(InvalidClaim invalid)
    {
        using var rsa = RSA.Create(2048);
        var snapshot = Snapshot(rsa);
        var claims = InvalidClaims(invalid);
        using var token = Secret(Issue(rsa, claims));

        var result = await new CommunityGoogleRs256IdTokenVerifier(snapshot)
            .VerifyAsync(Request(token), CancellationToken.None);

        Assert.Equal(CommunityGoogleIdTokenVerificationStatus.Rejected, result.Status);
        Assert.Null(result.VerifiedIdentity);
    }

    [Theory]
    [InlineData("none", "JWT", KeyId)]
    [InlineData("RS256", "JOSE", KeyId)]
    [InlineData("RS256", "JWT", "missing-key")]
    public async Task UnapprovedJoseHeaderFailsClosed(
        string algorithm,
        string type,
        string keyId)
    {
        using var rsa = RSA.Create(2048);
        var snapshot = Snapshot(rsa);
        using var token = Secret(Issue(rsa, Claims(), algorithm, type, keyId));

        var result = await new CommunityGoogleRs256IdTokenVerifier(snapshot)
            .VerifyAsync(Request(token), CancellationToken.None);

        Assert.Equal(CommunityGoogleIdTokenVerificationStatus.Rejected, result.Status);
    }

    [Fact]
    public async Task SignatureFromDifferentKeyFailsClosed()
    {
        using var trusted = RSA.Create(2048);
        using var attacker = RSA.Create(2048);
        var snapshot = Snapshot(trusted);
        using var token = Secret(Issue(attacker, Claims()));

        var result = await new CommunityGoogleRs256IdTokenVerifier(snapshot)
            .VerifyAsync(Request(token), CancellationToken.None);

        Assert.Equal(CommunityGoogleIdTokenVerificationStatus.Rejected, result.Status);
    }

    [Fact]
    public async Task CallerCancellationPropagatesBeforeVerification()
    {
        using var rsa = RSA.Create(2048);
        var snapshot = Snapshot(rsa);
        using var token = Secret(Issue(rsa, Claims()));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await new CommunityGoogleRs256IdTokenVerifier(snapshot)
                .VerifyAsync(Request(token), cancellation.Token));
    }

    [Fact]
    public void ExactBoundedJwksParsesAndRedactsKeys()
    {
        using var rsa = RSA.Create(2048);
        var json = Jwks(rsa);

        var parsed = CommunityGoogleJwksSnapshot.TryParse(
            Encoding.UTF8.GetBytes(json),
            out var snapshot);

        Assert.True(parsed);
        Assert.Equal(1, snapshot!.Count);
        Assert.DoesNotContain(KeyId, snapshot.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(
            Encode(rsa.ExportParameters(false).Modulus!),
            snapshot.ToString(),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(JwksMutation.WrongKeyType)]
    [InlineData(JwksMutation.WrongUse)]
    [InlineData(JwksMutation.WrongAlgorithm)]
    [InlineData(JwksMutation.PaddedModulus)]
    [InlineData(JwksMutation.EmptyKeys)]
    [InlineData(JwksMutation.DuplicateKeyId)]
    [InlineData(JwksMutation.DuplicateKeysProperty)]
    [InlineData(JwksMutation.MalformedJson)]
    public void InvalidJwksFailsClosed(JwksMutation mutation)
    {
        using var rsa = RSA.Create(2048);
        var json = InvalidJwks(rsa, mutation);

        Assert.False(
            CommunityGoogleJwksSnapshot.TryParse(
                Encoding.UTF8.GetBytes(json),
                out var snapshot));
        Assert.Null(snapshot);
    }

    [Fact]
    public async Task DisposedTokenFailsClosedWithoutThrowing()
    {
        using var rsa = RSA.Create(2048);
        var snapshot = Snapshot(rsa);
        var token = Secret(Issue(rsa, Claims()));
        token.Dispose();

        var result = await new CommunityGoogleRs256IdTokenVerifier(snapshot)
            .VerifyAsync(Request(token), CancellationToken.None);

        Assert.Equal(CommunityGoogleIdTokenVerificationStatus.Rejected, result.Status);
    }

    private static Dictionary<string, object> Claims(string? issuer = null) =>
        new(StringComparer.Ordinal)
        {
            ["iss"] = issuer ?? "https://accounts.google.com",
            ["sub"] = "google-subject-123",
            ["aud"] = ClientId,
            ["iat"] = Now.AddMinutes(-1).ToUnixTimeSeconds(),
            ["exp"] = Now.AddMinutes(59).ToUnixTimeSeconds(),
            ["nonce"] = RawNonce,
            ["email"] = "ignored@example.test",
        };

    private static Dictionary<string, object> InvalidClaims(InvalidClaim invalid)
    {
        var claims = Claims();
        switch (invalid)
        {
            case InvalidClaim.WrongIssuer:
                claims["iss"] = "https://attacker.example";
                break;
            case InvalidClaim.WrongAudience:
                claims["aud"] = "other-client";
                break;
            case InvalidClaim.MissingPresenter:
                claims["aud"] = new[] { ClientId, "other-client" };
                break;
            case InvalidClaim.WrongPresenter:
                claims["aud"] = new[] { ClientId, "other-client" };
                claims["azp"] = "other-client";
                break;
            case InvalidClaim.Expired:
                claims["exp"] = Now.ToUnixTimeSeconds();
                break;
            case InvalidClaim.FutureIssuedAt:
                claims["iat"] = Now.AddMinutes(3).ToUnixTimeSeconds();
                claims["exp"] = Now.AddMinutes(30).ToUnixTimeSeconds();
                break;
            case InvalidClaim.ExcessiveLifetime:
                claims["iat"] = Now.AddMinutes(-1).ToUnixTimeSeconds();
                claims["exp"] = Now.AddHours(3).ToUnixTimeSeconds();
                break;
            case InvalidClaim.WrongNonce:
                claims["nonce"] =
                    "RkVERUJBRkVDQUZFQkFCRTAxMjM0NTY3ODkwQUJDREVG";
                break;
            case InvalidClaim.MissingNonce:
                claims.Remove("nonce");
                break;
            case InvalidClaim.MissingSubject:
                claims.Remove("sub");
                break;
            case InvalidClaim.InvalidSubject:
                claims["sub"] = "subject\ncontrol";
                break;
            case InvalidClaim.DuplicateAudience:
                claims["aud"] = new[] { ClientId, ClientId };
                claims["azp"] = ClientId;
                break;
        }

        return claims;
    }

    private static CommunityGoogleJwksSnapshot Snapshot(RSA rsa)
    {
        Assert.True(
            CommunityGoogleJwksSnapshot.TryParse(
                Encoding.UTF8.GetBytes(Jwks(rsa)),
                out var snapshot));
        return snapshot!;
    }

    private static string Jwks(RSA rsa)
    {
        var parameters = rsa.ExportParameters(false);
        return $$"""
        {"keys":[{
          "kty":"RSA",
          "use":"sig",
          "alg":"RS256",
          "kid":"{{KeyId}}",
          "n":"{{Encode(parameters.Modulus!)}}",
          "e":"{{Encode(parameters.Exponent!)}}",
          "x5c":["ignored-public-certificate"]
        }]}
        """;
    }

    private static string InvalidJwks(RSA rsa, JwksMutation mutation)
    {
        var valid = Jwks(rsa);
        return mutation switch
        {
            JwksMutation.WrongKeyType => valid.Replace(
                "\"kty\":\"RSA\"",
                "\"kty\":\"EC\"",
                StringComparison.Ordinal),
            JwksMutation.WrongUse => valid.Replace(
                "\"use\":\"sig\"",
                "\"use\":\"enc\"",
                StringComparison.Ordinal),
            JwksMutation.WrongAlgorithm => valid.Replace(
                "\"alg\":\"RS256\"",
                "\"alg\":\"RS512\"",
                StringComparison.Ordinal),
            JwksMutation.PaddedModulus => valid.Replace(
                Encode(rsa.ExportParameters(false).Modulus!),
                Encode(rsa.ExportParameters(false).Modulus!) + "=",
                StringComparison.Ordinal),
            JwksMutation.EmptyKeys => """{"keys":[]}""",
            JwksMutation.DuplicateKeyId => $$"""{"keys":[{{JwksKey(rsa)}},{{JwksKey(rsa)}}]}""",
            JwksMutation.DuplicateKeysProperty =>
                $$"""{"keys":[{{JwksKey(rsa)}}],"keys":[{{JwksKey(rsa)}}]}""",
            _ => """{"keys":[""",
        };
    }

    private static string JwksKey(RSA rsa)
    {
        var parameters = rsa.ExportParameters(false);
        return $$"""
        {"kty":"RSA","use":"sig","alg":"RS256","kid":"{{KeyId}}",
         "n":"{{Encode(parameters.Modulus!)}}","e":"{{Encode(parameters.Exponent!)}}"}
        """;
    }

    private static string Issue(
        RSA signingKey,
        Dictionary<string, object> claims,
        string algorithm = "RS256",
        string type = "JWT",
        string keyId = KeyId)
    {
        var header = JsonSerializer.SerializeToUtf8Bytes(
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["alg"] = algorithm,
                ["kid"] = keyId,
                ["typ"] = type,
            });
        var payload = JsonSerializer.SerializeToUtf8Bytes(claims);
        var signingInput = $"{Encode(header)}.{Encode(payload)}";
        var signature = signingKey.SignData(
            Encoding.ASCII.GetBytes(signingInput),
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        return $"{signingInput}.{Encode(signature)}";
    }

    private static CommunityGoogleIdTokenVerificationRequest Request(
        ProtectedConfigurationSecret token) =>
        new(
            IdentityContractValidator.CurrentVersion,
            token,
            ClientId,
            HashNonce(RawNonce),
            Now);

    private static string HashNonce(string nonce) =>
        Encode(SHA256.HashData(Encoding.ASCII.GetBytes(nonce)));

    private static string Encode(ReadOnlySpan<byte> value) =>
        Convert.ToBase64String(value)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private static ProtectedConfigurationSecret Secret(string value) =>
        ProtectedConfigurationSecret.Create(Encoding.ASCII.GetBytes(value));

    public enum InvalidClaim
    {
        WrongIssuer,
        WrongAudience,
        MissingPresenter,
        WrongPresenter,
        Expired,
        FutureIssuedAt,
        ExcessiveLifetime,
        WrongNonce,
        MissingNonce,
        MissingSubject,
        InvalidSubject,
        DuplicateAudience,
    }

    public enum JwksMutation
    {
        WrongKeyType,
        WrongUse,
        WrongAlgorithm,
        PaddedModulus,
        EmptyKeys,
        DuplicateKeyId,
        DuplicateKeysProperty,
        MalformedJson,
    }
}
