using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed class IdentityStartupGateTests
{
    private static readonly ProtectedConfigurationReference SigningReference =
        new(1, ProtectedConfigurationReferenceKind.ManagedSecretStore, "identity/signing/current");
    private static readonly ProtectedConfigurationReference ProviderReference =
        new(1, ProtectedConfigurationReferenceKind.DeploymentEnvironment, "GOOGLE_REGISTRATION_REF");

    [Fact]
    public void DisabledConfigurationBlocksEveryPrerequisite()
    {
        var configuration = IdentityCapabilityConfiguration.Disabled;

        var result = IdentityStartupGate.Evaluate(configuration);

        Assert.False(result.IsReady);
        Assert.Equal(Enum.GetValues<IdentityStartupBlockedReason>().Length, result.BlockedReasons.Count);
        Assert.False(FutureFeatureDefaults.Values[FutureProductFeature.Accounts]);
    }

    [Fact]
    public void EnablingAccountsDoesNotEnableAnotherCapability()
    {
        var configuration = IdentityCapabilityConfiguration.Disabled with { AccountsEnabled = true };

        var result = IdentityStartupGate.Evaluate(configuration);

        Assert.False(result.IsReady);
        Assert.DoesNotContain(IdentityStartupBlockedReason.AccountsFeatureDisabled, result.BlockedReasons);
        Assert.Contains(IdentityStartupBlockedReason.RepositoryNotReady, result.BlockedReasons);
        Assert.Contains(IdentityStartupBlockedReason.TokenIssuanceDisabled, result.BlockedReasons);
        Assert.Contains(IdentityStartupBlockedReason.ExternalProviderDisabled, result.BlockedReasons);
        Assert.Contains(IdentityStartupBlockedReason.AuthorizationCallbacksDisabled, result.BlockedReasons);
    }

    [Fact]
    public void CompleteSyntheticConfigurationCanPassPureReadinessEvaluation()
    {
        var configuration = CreateCompleteConfiguration();

        var result = IdentityStartupGate.Evaluate(configuration);

        Assert.True(result.IsReady);
        Assert.Empty(result.BlockedReasons);
        Assert.False(FutureFeatureDefaults.Values[FutureProductFeature.Accounts]);
    }

    [Theory]
    [InlineData(IdentityStartupBlockedReason.RepositoryNotReady)]
    [InlineData(IdentityStartupBlockedReason.TokenIssuanceDisabled)]
    [InlineData(IdentityStartupBlockedReason.ExternalProviderDisabled)]
    [InlineData(IdentityStartupBlockedReason.AuthorizationCallbacksDisabled)]
    [InlineData(IdentityStartupBlockedReason.MigrationsNotCurrent)]
    public void OneMissingBooleanPrerequisiteBlocksStartup(IdentityStartupBlockedReason expected)
    {
        var configuration = expected switch
        {
            IdentityStartupBlockedReason.RepositoryNotReady => CreateCompleteConfiguration() with { RepositoryReady = false },
            IdentityStartupBlockedReason.TokenIssuanceDisabled => CreateCompleteConfiguration() with { TokenIssuanceEnabled = false },
            IdentityStartupBlockedReason.ExternalProviderDisabled => CreateCompleteConfiguration() with { ExternalProviderEnabled = false },
            IdentityStartupBlockedReason.AuthorizationCallbacksDisabled => CreateCompleteConfiguration() with { AuthorizationCallbacksEnabled = false },
            _ => CreateCompleteConfiguration() with { MigrationsCurrent = false },
        };

        var result = IdentityStartupGate.Evaluate(configuration);

        Assert.False(result.IsReady);
        Assert.Contains(expected, result.BlockedReasons);
    }

    [Fact]
    public void InvalidOrLoopbackPublicOriginIsRejected()
    {
        var insecure = CreateCompleteConfiguration() with { PublicHttpsOrigin = new Uri("http://community.example.test") };
        var loopback = CreateCompleteConfiguration() with { PublicHttpsOrigin = new Uri("https://127.0.0.1") };

        Assert.Throws<ArgumentException>(() => IdentityStartupGate.Evaluate(insecure));
        Assert.Throws<ArgumentException>(() => IdentityStartupGate.Evaluate(loopback));
    }

    [Fact]
    public void ConfigurationDiagnosticsRedactReferencesAndOrigin()
    {
        var configuration = CreateCompleteConfiguration();
        var text = configuration.ToString();

        Assert.DoesNotContain(SigningReference.ReferenceId, text, StringComparison.Ordinal);
        Assert.DoesNotContain(ProviderReference.ReferenceId, text, StringComparison.Ordinal);
        Assert.DoesNotContain(configuration.PublicHttpsOrigin!.OriginalString, text, StringComparison.Ordinal);
        Assert.Contains("[PRESENT]", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ConfigurationContractHasNoPlaintextSecretProperty()
    {
        var propertyNames = typeof(IdentityCapabilityConfiguration)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();

        Assert.DoesNotContain("SigningKey", propertyNames);
        Assert.DoesNotContain("ClientSecret", propertyNames);
        Assert.DoesNotContain("Password", propertyNames);
        Assert.Contains("SigningKeyReference", propertyNames);
    }

    private static IdentityCapabilityConfiguration CreateCompleteConfiguration() =>
        new(
            1,
            AccountsEnabled: true,
            RepositoryReady: true,
            TokenIssuanceEnabled: true,
            SigningKeyReference: SigningReference,
            ExternalProviderEnabled: true,
            ProviderRegistrationReference: ProviderReference,
            AuthorizationCallbacksEnabled: true,
            PublicHttpsOrigin: new Uri("https://community.example.test"),
            MigrationsCurrent: true);
}
