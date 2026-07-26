using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Community.Api;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityProtectedPayloadValidatorTests
{
    [Fact]
    public void ExactP256Pkcs8PrivateKeyIsAccepted()
    {
        using var secret = SigningSecret(ECCurve.NamedCurves.nistP256);

        Assert.True(CommunityEs256SigningKeyPayloadValidator.IsValid(secret));
    }

    [Fact]
    public void OtherCurveAndTrailingBytesAreRejected()
    {
        using var otherCurve = SigningSecret(ECCurve.NamedCurves.nistP384);
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var valid = key.ExportPkcs8PrivateKey();
        var trailing = new byte[valid.Length + 1];
        valid.CopyTo(trailing, 0);
        using var trailingSecret = ProtectedConfigurationSecret.Create(trailing);
        CryptographicOperations.ZeroMemory(valid);
        CryptographicOperations.ZeroMemory(trailing);

        Assert.False(CommunityEs256SigningKeyPayloadValidator.IsValid(otherCurve));
        Assert.False(CommunityEs256SigningKeyPayloadValidator.IsValid(trailingSecret));
    }

    [Fact]
    public void MalformedOrDisposedSigningPayloadIsRejected()
    {
        using var malformed = Secret("not-pkcs8");
        var disposed = Secret("disposed");
        disposed.Dispose();

        Assert.False(CommunityEs256SigningKeyPayloadValidator.IsValid(malformed));
        Assert.False(CommunityEs256SigningKeyPayloadValidator.IsValid(disposed));
    }

    [Fact]
    public void ExactGoogleEnvelopeIsAcceptedWithoutExposingValues()
    {
        using var secret = GoogleSecret();

        Assert.True(
            CommunityGoogleProviderRegistrationPayloadValidator.IsValid(secret));
        Assert.DoesNotContain(
            "client",
            secret.ToString(),
            StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("""{"version":1,"provider":"Google","clientId":"1234567890-example.apps.googleusercontent.com","clientSecret":"GOCSPX-valid-secret","extra":true}""")]
    [InlineData("""{"version":1,"version":1,"provider":"Google","clientId":"1234567890-example.apps.googleusercontent.com","clientSecret":"GOCSPX-valid-secret"}""")]
    [InlineData("""{"version":2,"provider":"Google","clientId":"1234567890-example.apps.googleusercontent.com","clientSecret":"GOCSPX-valid-secret"}""")]
    [InlineData("""{"version":1,"provider":"Other","clientId":"1234567890-example.apps.googleusercontent.com","clientSecret":"GOCSPX-valid-secret"}""")]
    [InlineData("""{"version":1,"provider":"Google","clientId":"invalid.example.com","clientSecret":"GOCSPX-valid-secret"}""")]
    [InlineData("""{"version":1,"provider":"Google","clientId":"1234567890-example.apps.googleusercontent.com","clientSecret":"short"}""")]
    [InlineData("""{"version":1,"provider":"Google","clientId":"1234567890-example.apps.googleusercontent.com","clientSecret":"escaped\u002Dsecret"}""")]
    public void UnreviewedGoogleEnvelopeIsRejected(string payload)
    {
        using var secret = Secret(payload);

        Assert.False(
            CommunityGoogleProviderRegistrationPayloadValidator.IsValid(secret));
    }

    [Fact]
    public void DisposedGooglePayloadIsRejected()
    {
        var secret = GoogleSecret();
        secret.Dispose();

        Assert.False(
            CommunityGoogleProviderRegistrationPayloadValidator.IsValid(secret));
    }

    private static ProtectedConfigurationSecret SigningSecret(ECCurve curve)
    {
        using var key = ECDsa.Create(curve);
        var payload = key.ExportPkcs8PrivateKey();
        try
        {
            return ProtectedConfigurationSecret.Create(payload);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(payload);
        }
    }

    private static ProtectedConfigurationSecret GoogleSecret() =>
        Secret(
            """
            {"version":1,"provider":"Google","clientId":"1234567890-example.apps.googleusercontent.com","clientSecret":"GOCSPX-valid-secret"}
            """);

    private static ProtectedConfigurationSecret Secret(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        try
        {
            return ProtectedConfigurationSecret.Create(bytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }
}
