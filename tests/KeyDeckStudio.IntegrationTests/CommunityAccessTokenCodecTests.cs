using System.Security.Cryptography;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityAccessTokenCodecTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CanonicalTokenRoundTripsOnlyAfterValidEs256Signature()
    {
        using var key = ValidHandle();
        var envelope = ValidEnvelope();

        var issued = CommunityAccessTokenCodec.Issue(envelope, key);
        var validated = CommunityAccessTokenCodec.Validate(
            Assert.IsType<string>(issued.Token),
            key,
            Context(Now));

        Assert.True(issued.IsIssued);
        Assert.Equal(CommunityAccessTokenIssueFailure.None, issued.Failure);
        Assert.Equal(3, issued.Token!.Split('.').Length);
        Assert.Equal(CommunityAccessTokenValidationStatus.Valid, validated.Status);
        Assert.Equal(envelope, validated.Envelope);
        Assert.DoesNotContain(issued.Token, issued.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(envelope.Subject.ToString(), validated.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ForgedPayloadAndDifferentKeyFailSignatureValidation()
    {
        using var key = ValidHandle();
        using var otherKey = ValidHandle();
        var token = Assert.IsType<string>(
            CommunityAccessTokenCodec.Issue(ValidEnvelope(), key).Token);
        var parts = token.Split('.');
        var replacement = parts[1][0] == 'A' ? 'B' : 'A';
        parts[1] = replacement + parts[1][1..];
        var forged = string.Join('.', parts);

        Assert.Equal(
            CommunityAccessTokenValidationStatus.InvalidSignature,
            CommunityAccessTokenCodec.Validate(forged, key, Context(Now)).Status);
        Assert.Equal(
            CommunityAccessTokenValidationStatus.InvalidSignature,
            CommunityAccessTokenCodec.Validate(token, otherKey, Context(Now)).Status);
    }

    [Fact]
    public void ExpiryAudienceKeyAndSecurityVersionAreEvaluatedExactly()
    {
        using var key = ValidHandle();
        var envelope = ValidEnvelope();
        var token = Assert.IsType<string>(
            CommunityAccessTokenCodec.Issue(envelope, key).Token);

        Assert.Equal(
            CommunityAccessTokenValidationStatus.Expired,
            CommunityAccessTokenCodec.Validate(token, key, Context(envelope.ExpiresAt)).Status);
        Assert.Equal(
            CommunityAccessTokenValidationStatus.WrongAudience,
            CommunityAccessTokenCodec.Validate(
                token,
                key,
                Context(Now) with { ExpectedAudience = new Uri("https://api.example.test/other") }).Status);
        Assert.Equal(
            CommunityAccessTokenValidationStatus.WrongKey,
            CommunityAccessTokenCodec.Validate(
                token,
                key,
                Context(Now) with { AcceptedKeyId = "signing_key_02" }).Status);
        Assert.Equal(
            CommunityAccessTokenValidationStatus.SecurityVersionMismatch,
            CommunityAccessTokenCodec.Validate(
                token,
                key,
                Context(Now) with { CurrentSecurityVersion = 8 }).Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("one")]
    [InlineData("one.two")]
    [InlineData("one.two.three.four")]
    [InlineData("=.e30.AA")]
    [InlineData("e30=.e30.AA")]
    public void MalformedCompactTokensFailClosed(string token)
    {
        using var key = ValidHandle();

        var result = CommunityAccessTokenCodec.Validate(token, key, Context(Now));

        Assert.Equal(CommunityAccessTokenValidationStatus.Malformed, result.Status);
        Assert.Null(result.Envelope);
    }

    [Fact]
    public void InvalidEnvelopeAndDisposedSignerDoNotIssueTokens()
    {
        using var key = ValidHandle();
        var invalid = CommunityAccessTokenCodec.Issue(
            ValidEnvelope() with { ExpiresAt = Now.AddHours(1) },
            key);
        key.Dispose();
        var unavailable = CommunityAccessTokenCodec.Issue(ValidEnvelope(), key);

        Assert.False(invalid.IsIssued);
        Assert.Equal(CommunityAccessTokenIssueFailure.InvalidEnvelope, invalid.Failure);
        Assert.Null(invalid.Token);
        Assert.False(unavailable.IsIssued);
        Assert.Equal(CommunityAccessTokenIssueFailure.SigningUnavailable, unavailable.Failure);
        Assert.Null(unavailable.Token);
    }

    [Fact]
    public void OversizedTokenAndInvalidValidationContextFailClosed()
    {
        using var key = ValidHandle();
        var oversized = new string('A', CommunityAccessTokenCodec.MaximumCompactTokenCharacters + 1);
        var token = Assert.IsType<string>(
            CommunityAccessTokenCodec.Issue(ValidEnvelope(), key).Token);

        Assert.Equal(
            CommunityAccessTokenValidationStatus.Malformed,
            CommunityAccessTokenCodec.Validate(oversized, key, Context(Now)).Status);
        Assert.Equal(
            CommunityAccessTokenValidationStatus.InvalidEnvelope,
            CommunityAccessTokenCodec.Validate(
                token,
                key,
                Context(Now) with { CurrentSecurityVersion = -1 }).Status);
    }

    private static AccessTokenEnvelope ValidEnvelope() =>
        new(
            IdentityContractValidator.CurrentVersion,
            new Uri("https://identity.example.test/"),
            new Uri("https://api.example.test/"),
            Guid.Parse("62669586-b3de-47f3-808f-44ea290645bb"),
            Guid.Parse("b04f50f8-1edf-4e96-86ee-3569bb67820f"),
            7,
            Guid.Parse("209e59bc-7f14-4762-b1e2-3af7118d2a30"),
            Now,
            Now.AddSeconds(-30),
            Now.AddMinutes(15),
            "signing_key_01");

    private static AccessTokenValidationContext Context(DateTimeOffset evaluatedAt) =>
        new(
            IdentityContractValidator.CurrentVersion,
            new Uri("https://identity.example.test/"),
            new Uri("https://api.example.test/"),
            "signing_key_01",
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
}
