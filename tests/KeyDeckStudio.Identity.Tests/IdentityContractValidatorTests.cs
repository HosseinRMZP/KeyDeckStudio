using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed class IdentityContractValidatorTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 7, 20, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ValidPhaseAContractsPassBoundaryValidation()
    {
        var accountId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();

        IdentityContractValidator.Validate(new UserAccount(1, accountId, UserAccountStatus.Active, CreatedAt, CreatedAt));
        IdentityContractValidator.Validate(new ExternalIdentity(1, Guid.NewGuid(), accountId, "google", "provider-subject", CreatedAt));
        IdentityContractValidator.Validate(new CreatorProfile(
            1,
            accountId,
            "creator_1",
            "Creator",
            null,
            "IR",
            "fa-IR",
            CreatorProfileVisibility.Private,
            [new CreatorSocialLink("Website", new Uri("https://example.test/profile"))],
            CreatedAt,
            CreatedAt));
        IdentityContractValidator.Validate(new UserSession(
            1,
            sessionId,
            accountId,
            familyId,
            CreatedAt,
            CreatedAt.AddDays(30),
            null));
        IdentityContractValidator.Validate(new RefreshTokenRecord(
            1,
            Guid.NewGuid(),
            sessionId,
            familyId,
            new string('a', 64),
            CreatedAt,
            CreatedAt.AddDays(30),
            null,
            null,
            null));
    }

    [Fact]
    public void UnsupportedVersionIsRejected()
    {
        var contract = new UserAccount(2, Guid.NewGuid(), UserAccountStatus.Active, CreatedAt, CreatedAt);

        Assert.Throws<ArgumentOutOfRangeException>(() => IdentityContractValidator.Validate(contract));
    }

    [Fact]
    public void CreatorProfileRejectsNonHttpsSocialLink()
    {
        var contract = new CreatorProfile(
            1,
            Guid.NewGuid(),
            "creator_1",
            "Creator",
            null,
            null,
            "fa-IR",
            CreatorProfileVisibility.Private,
            [new CreatorSocialLink("Unsafe", new Uri("http://example.test"))],
            CreatedAt,
            CreatedAt);

        Assert.Throws<ArgumentException>(() => IdentityContractValidator.Validate(contract));
    }

    [Fact]
    public void RefreshTokenDiagnosticTextRedactsHash()
    {
        const string hash = "12345678901234567890123456789012";
        var contract = new RefreshTokenRecord(
            1,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            hash,
            CreatedAt,
            CreatedAt.AddDays(1),
            null,
            null,
            null);

        Assert.DoesNotContain(hash, contract.ToString(), StringComparison.Ordinal);
        Assert.Contains("[REDACTED]", contract.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void IdentityContractsExposeNoPlaintextCredentialProperty()
    {
        var propertyNames = new[]
        {
            typeof(UserAccount),
            typeof(ExternalIdentity),
            typeof(CreatorProfile),
            typeof(UserSession),
            typeof(RefreshTokenRecord),
        }.SelectMany(type => type.GetProperties()).Select(property => property.Name).ToArray();

        Assert.DoesNotContain("Password", propertyNames);
        Assert.DoesNotContain("AccessToken", propertyNames);
        Assert.DoesNotContain("RefreshToken", propertyNames);
        Assert.Contains("TokenHash", propertyNames);
    }

    [Fact]
    public void AccountsRemainDisabled()
    {
        Assert.False(FutureFeatureDefaults.Values[FutureProductFeature.Accounts]);
    }
}
