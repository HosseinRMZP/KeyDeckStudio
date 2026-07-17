using KeyDeckStudio.Infrastructure.Logging;

namespace KeyDeckStudio.IntegrationTests;

public sealed class SecretRedactionTests
{
    [Theory]
    [InlineData("password=hunter2")]
    [InlineData("api_key: abc123")]
    [InlineData("Authorization=Bearer-token")]
    [InlineData("Authorization: Bearer very-secret-token")]
    [InlineData("authorization=Basic base64-secret")]
    public void CommonSecretValuesAreRedacted(string input)
    {
        var redacted = SensitiveValueRedactor.Redact(input);

        Assert.Contains("[REDACTED]", redacted, StringComparison.Ordinal);
        Assert.DoesNotContain("hunter2", redacted, StringComparison.Ordinal);
        Assert.DoesNotContain("abc123", redacted, StringComparison.Ordinal);
        Assert.DoesNotContain("Bearer-token", redacted, StringComparison.Ordinal);
        Assert.DoesNotContain("very-secret-token", redacted, StringComparison.Ordinal);
        Assert.DoesNotContain("base64-secret", redacted, StringComparison.Ordinal);
    }
}
