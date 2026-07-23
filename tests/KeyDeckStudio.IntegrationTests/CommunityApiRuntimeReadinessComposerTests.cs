using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityApiRuntimeReadinessComposerTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 24, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void UnavailableEvidenceStripsConfiguredReferencesAndStaysBlocked()
    {
        var configured = ValidConfiguration();

        var result = CommunityApiRuntimeReadinessComposer.Compose(
            configured,
            CommunityApiRuntimeReadinessEvidence.Unavailable,
            Now);
        var readiness = IdentityStartupGate.Evaluate(result.Configuration);

        Assert.True(result.IsValid);
        Assert.False(result.Configuration.RepositoryReady);
        Assert.False(result.Configuration.MigrationsCurrent);
        Assert.Null(result.Configuration.SigningKeyReference);
        Assert.Null(result.Configuration.ProviderRegistrationReference);
        Assert.False(readiness.IsReady);
    }

    [Fact]
    public void FreshExactEvidenceCanSatisfyPureStartupGate()
    {
        var configured = ValidConfiguration();
        var evidence = FreshEvidence(
            configured.Configuration.SigningKeyReference,
            configured.Configuration.ProviderRegistrationReference);

        var result = CommunityApiRuntimeReadinessComposer.Compose(configured, evidence, Now);

        Assert.True(result.IsValid);
        Assert.True(IdentityStartupGate.Evaluate(result.Configuration).IsReady);
    }

    [Fact]
    public void InvalidConfigurationAlwaysReturnsCompleteDisabledDefault()
    {
        var loaded = new CommunityApiIdentityConfigurationLoadResult(
            false,
            ValidConfiguration().Configuration);

        var result = CommunityApiRuntimeReadinessComposer.Compose(
            loaded,
            FreshEvidence(
                loaded.Configuration.SigningKeyReference,
                loaded.Configuration.ProviderRegistrationReference),
            Now);

        Assert.False(result.IsValid);
        Assert.Equal(IdentityCapabilityConfiguration.Disabled, result.Configuration);
    }

    [Fact]
    public void MissingResolutionEvidenceKeepsExactPrerequisitesBlocked()
    {
        var result = CommunityApiRuntimeReadinessComposer.Compose(
            ValidConfiguration(),
            FreshEvidence(signingReference: null, providerReference: null),
            Now);
        var readiness = IdentityStartupGate.Evaluate(result.Configuration);

        Assert.True(result.IsValid);
        Assert.Contains(
            IdentityStartupBlockedReason.SigningKeyReferenceMissing,
            readiness.BlockedReasons);
        Assert.Contains(
            IdentityStartupBlockedReason.ProviderRegistrationReferenceMissing,
            readiness.BlockedReasons);
    }

    [Theory]
    [MemberData(nameof(InvalidTemporalEvidence))]
    public void InvalidOrStaleEvidenceFailsClosed(CommunityApiRuntimeReadinessEvidence evidence)
    {
        var result = CommunityApiRuntimeReadinessComposer.Compose(
            ValidConfiguration(),
            evidence,
            Now);

        Assert.False(result.IsValid);
        Assert.Equal(IdentityCapabilityConfiguration.Disabled, result.Configuration);
    }

    public static TheoryData<CommunityApiRuntimeReadinessEvidence> InvalidTemporalEvidence()
    {
        var configured = ValidConfiguration().Configuration;
        return new TheoryData<CommunityApiRuntimeReadinessEvidence>
        {
            FreshEvidence(
                configured.SigningKeyReference,
                configured.ProviderRegistrationReference) with
            {
                Version = 2,
            },
            FreshEvidence(
                configured.SigningKeyReference,
                configured.ProviderRegistrationReference) with
            {
                ObservedAtUtc = Now.AddSeconds(1),
            },
            FreshEvidence(
                configured.SigningKeyReference,
                configured.ProviderRegistrationReference) with
            {
                ExpiresAtUtc = Now,
            },
            FreshEvidence(
                configured.SigningKeyReference,
                configured.ProviderRegistrationReference) with
            {
                ExpiresAtUtc = Now.Add(
                    CommunityApiRuntimeReadinessComposer.MaximumEvidenceLifetime +
                    TimeSpan.FromTicks(1)),
            },
            FreshEvidence(
                configured.SigningKeyReference,
                configured.ProviderRegistrationReference) with
            {
                ObservedAtUtc = Now.ToOffset(TimeSpan.FromHours(3, 30)),
                ExpiresAtUtc = Now.AddMinutes(1).ToOffset(TimeSpan.FromHours(3, 30)),
            },
        };
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MismatchedResolvedReferenceFailsClosed(bool mismatchSigningReference)
    {
        var configured = ValidConfiguration();
        var signing = configured.Configuration.SigningKeyReference;
        var provider = configured.Configuration.ProviderRegistrationReference;
        var mismatched = new ProtectedConfigurationReference(
            1,
            ProtectedConfigurationReferenceKind.ManagedSecretStore,
            "different/reference");
        var evidence = mismatchSigningReference
            ? FreshEvidence(mismatched, provider)
            : FreshEvidence(signing, mismatched);

        var result = CommunityApiRuntimeReadinessComposer.Compose(configured, evidence, Now);

        Assert.False(result.IsValid);
        Assert.Equal(IdentityCapabilityConfiguration.Disabled, result.Configuration);
    }

    [Fact]
    public void EvidenceDiagnosticTextDoesNotExposeReferenceIdentifiers()
    {
        var configured = ValidConfiguration();
        var evidence = FreshEvidence(
            configured.Configuration.SigningKeyReference,
            configured.Configuration.ProviderRegistrationReference);

        var diagnostic = evidence.ToString();

        Assert.DoesNotContain("identity/signing/current", diagnostic, StringComparison.Ordinal);
        Assert.DoesNotContain("KEYDECK_GOOGLE_REGISTRATION", diagnostic, StringComparison.Ordinal);
        Assert.Contains("SigningKeyReference = [PRESENT]", diagnostic, StringComparison.Ordinal);
    }

    [Fact]
    public void NonUtcClockIsRejectedBeforeComposition()
    {
        Assert.Throws<ArgumentException>(() =>
            CommunityApiRuntimeReadinessComposer.Compose(
                ValidConfiguration(),
                CommunityApiRuntimeReadinessEvidence.Unavailable,
                Now.ToOffset(TimeSpan.FromHours(3, 30))));
    }

    private static CommunityApiIdentityConfigurationLoadResult ValidConfiguration()
    {
        var signing = new ProtectedConfigurationReference(
            1,
            ProtectedConfigurationReferenceKind.ManagedSecretStore,
            "identity/signing/current");
        var provider = new ProtectedConfigurationReference(
            1,
            ProtectedConfigurationReferenceKind.DeploymentEnvironment,
            "KEYDECK_GOOGLE_REGISTRATION");
        return new CommunityApiIdentityConfigurationLoadResult(
            true,
            new IdentityCapabilityConfiguration(
                1,
                AccountsEnabled: true,
                RepositoryReady: false,
                TokenIssuanceEnabled: true,
                signing,
                ExternalProviderEnabled: true,
                provider,
                AuthorizationCallbacksEnabled: true,
                new Uri("https://accounts.keydeck.example/"),
                MigrationsCurrent: false));
    }

    private static CommunityApiRuntimeReadinessEvidence FreshEvidence(
        ProtectedConfigurationReference? signingReference,
        ProtectedConfigurationReference? providerReference) =>
        new(
            1,
            Now,
            Now.AddMinutes(1),
            RepositoryReady: true,
            MigrationsCurrent: true,
            signingReference,
            providerReference);
}
