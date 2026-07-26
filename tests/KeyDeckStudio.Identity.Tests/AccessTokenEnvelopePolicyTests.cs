using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Identity.Tests;

public sealed class AccessTokenEnvelopePolicyTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ExactEnvelopeIsAcceptedAtBothInclusiveTimeBoundaries()
    {
        var envelope = ValidEnvelope();

        Assert.Equal(
            AccessTokenEnvelopeValidationStatus.Valid,
            AccessTokenEnvelopePolicy.Evaluate(envelope, Context(envelope.NotBefore)));
        Assert.Equal(
            AccessTokenEnvelopeValidationStatus.Valid,
            AccessTokenEnvelopePolicy.Evaluate(envelope, Context(envelope.ExpiresAt.AddTicks(-1))));
    }

    [Fact]
    public void ExpiryIsExclusiveAndNotBeforeIsEnforced()
    {
        var envelope = ValidEnvelope();

        Assert.Equal(
            AccessTokenEnvelopeValidationStatus.NotYetValid,
            AccessTokenEnvelopePolicy.Evaluate(envelope, Context(envelope.NotBefore.AddTicks(-1))));
        Assert.Equal(
            AccessTokenEnvelopeValidationStatus.Expired,
            AccessTokenEnvelopePolicy.Evaluate(envelope, Context(envelope.ExpiresAt)));
    }

    [Fact]
    public void ExactIssuerAudienceKeyAndSecurityVersionAreRequired()
    {
        var envelope = ValidEnvelope();

        Assert.Equal(
            AccessTokenEnvelopeValidationStatus.WrongIssuer,
            AccessTokenEnvelopePolicy.Evaluate(
                envelope,
                Context(Now) with { ExpectedIssuer = new Uri("https://other.example.test/") }));
        Assert.Equal(
            AccessTokenEnvelopeValidationStatus.WrongAudience,
            AccessTokenEnvelopePolicy.Evaluate(
                envelope,
                Context(Now) with { ExpectedAudience = new Uri("https://api.example.test/other") }));
        Assert.Equal(
            AccessTokenEnvelopeValidationStatus.WrongKey,
            AccessTokenEnvelopePolicy.Evaluate(
                envelope,
                Context(Now) with { AcceptedKeyId = "signing_key_02" }));
        Assert.Equal(
            AccessTokenEnvelopeValidationStatus.SecurityVersionMismatch,
            AccessTokenEnvelopePolicy.Evaluate(
                envelope,
                Context(Now) with { CurrentSecurityVersion = 8 }));
    }

    [Theory]
    [MemberData(nameof(InvalidEnvelopes))]
    public void MalformedEnvelopeFailsClosed(AccessTokenEnvelope envelope)
    {
        Assert.ThrowsAny<ArgumentException>(() => AccessTokenEnvelopePolicy.Validate(envelope));
        Assert.Equal(
            AccessTokenEnvelopeValidationStatus.InvalidEnvelope,
            AccessTokenEnvelopePolicy.Evaluate(envelope, Context(Now)));
    }

    public static TheoryData<AccessTokenEnvelope> InvalidEnvelopes()
    {
        var valid = ValidEnvelope();
        return new TheoryData<AccessTokenEnvelope>
        {
            valid with { Version = 2 },
            valid with { Issuer = new Uri("http://identity.example.test/") },
            valid with { Audience = new Uri("https://api.example.test/?scope=admin") },
            valid with { Subject = Guid.Empty },
            valid with { SessionId = Guid.Empty },
            valid with { TokenId = Guid.Empty },
            valid with { SecurityVersion = -1 },
            valid with { IssuedAt = valid.IssuedAt.ToOffset(TimeSpan.FromHours(1)) },
            valid with { NotBefore = valid.IssuedAt.AddTicks(1) },
            valid with { NotBefore = valid.IssuedAt.AddSeconds(-31) },
            valid with { ExpiresAt = valid.IssuedAt },
            valid with { ExpiresAt = valid.IssuedAt.AddMinutes(15).AddTicks(1) },
            valid with { KeyId = "short" },
            valid with { KeyId = "signing key 01" },
        };
    }

    [Fact]
    public void ContractDiagnosticsDoNotContainOpaqueIdentityValues()
    {
        var envelope = ValidEnvelope();
        var text = envelope.ToString();

        Assert.DoesNotContain(envelope.Subject.ToString(), text, StringComparison.Ordinal);
        Assert.DoesNotContain(envelope.SessionId.ToString(), text, StringComparison.Ordinal);
        Assert.DoesNotContain(envelope.TokenId.ToString(), text, StringComparison.Ordinal);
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
}
