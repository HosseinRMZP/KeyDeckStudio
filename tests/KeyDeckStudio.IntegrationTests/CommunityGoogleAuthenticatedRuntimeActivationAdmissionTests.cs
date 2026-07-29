using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAuthenticatedRuntimeActivationAdmissionTests
{
    private static readonly ProtectedConfigurationReference ProviderReference =
        Reference("community/google/admission/registration");
    private static readonly ProtectedConfigurationReference ConnectionReference =
        Reference("community/google/admission/postgresql");
    private static readonly ProtectedConfigurationReference SigningReference =
        Reference("community/google/admission/signing");
    private static readonly ProtectedConfigurationReference RefreshReference =
        Reference("community/google/admission/refresh-hash");

    [Fact]
    public void ExactAlignedConfigurationProducesInternalPlan()
    {
        var capability = Capability();
        var persistence = Persistence();
        var activation = Activation();

        var plan =
            CommunityGoogleAuthenticatedRuntimeActivationAdmission.Evaluate(
                capability,
                persistence,
                activation);

        Assert.True(plan.IsAdmissible);
        Assert.Same(capability.PublicHttpsOrigin, plan.PublicHttpsOrigin);
        Assert.Equal(
            activation.ExpectedGoogleClientId,
            plan.ExpectedGoogleClientId);
        Assert.Equal(
            activation.AccessTokenIssuer,
            plan.AccessTokenOptions!.Issuer);
        Assert.Equal(
            activation.AccessTokenAudience,
            plan.AccessTokenOptions.Audience);
        Assert.Equal(
            activation.AccessTokenSigningKeyId,
            plan.AccessTokenOptions.KeyId);
        Assert.Same(persistence, plan.PersistenceIntent);
        Assert.Same(activation, plan.ActivationIntent);
    }

    [Theory]
    [InlineData("accounts")]
    [InlineData("tokens")]
    [InlineData("provider")]
    [InlineData("callbacks")]
    public void EveryCapabilityFlagIsRequired(string disabled)
    {
        var capability = disabled switch
        {
            "accounts" => Capability() with { AccountsEnabled = false },
            "tokens" => Capability() with { TokenIssuanceEnabled = false },
            "provider" => Capability() with { ExternalProviderEnabled = false },
            _ => Capability() with { AuthorizationCallbacksEnabled = false },
        };

        AssertDisabled(capability, Persistence(), Activation());
    }

    [Fact]
    public void RuntimeReadinessClaimsAreNotConfigurationAdmission()
    {
        var capability = Capability() with
        {
            RepositoryReady = false,
            MigrationsCurrent = false,
        };

        var plan =
            CommunityGoogleAuthenticatedRuntimeActivationAdmission.Evaluate(
                capability,
                Persistence(),
                Activation());

        Assert.True(plan.IsAdmissible);
    }

    [Theory]
    [InlineData("provider")]
    [InlineData("signing")]
    [InlineData("connection")]
    public void EverySharedReferenceMustMatchExactly(string mismatch)
    {
        var activation = mismatch switch
        {
            "provider" => Activation() with
            {
                ProviderRegistrationReference =
                    Reference("community/google/admission/other-provider"),
            },
            "signing" => Activation() with
            {
                SigningKeyReference =
                    Reference("community/google/admission/other-signing"),
            },
            _ => Activation() with
            {
                ConnectionReference =
                    Reference("community/google/admission/other-connection"),
            },
        };

        AssertDisabled(Capability(), Persistence(), activation);
    }

    [Fact]
    public void DisabledOrMalformedActivationIntentFailsClosed()
    {
        AssertDisabled(
            Capability(),
            Persistence(),
            CommunityGoogleAuthenticatedRuntimeActivationIntent.Disabled);
        AssertDisabled(
            Capability(),
            Persistence(),
            Activation() with { KeyResolutionTimeout = TimeSpan.Zero });
        AssertDisabled(
            Capability(),
            Persistence(),
            Activation() with { ExpectedGoogleClientId = "invalid" });
        AssertDisabled(
            Capability(),
            Persistence(),
            Activation() with
            {
                AccessTokenAudience =
                    new Uri("http://api.example.test/"),
            });
        AssertDisabled(
            Capability(),
            Persistence(),
            Activation() with
            {
                RefreshHashKeyReference =
                    new ProtectedConfigurationReference(
                        IdentityContractValidator.CurrentVersion,
                        ProtectedConfigurationReferenceKind.ManagedSecretStore,
                        "x"),
            });
    }

    [Fact]
    public void UnconfiguredOrMalformedPersistenceFailsClosed()
    {
        AssertDisabled(
            Capability(),
            CommunityIdentityPersistenceIntentConfiguration.Disabled,
            Activation());
        AssertDisabled(
            Capability(),
            Persistence() with { MaximumPoolSize = 0 },
            Activation());
    }

    [Theory]
    [InlineData("http://identity.example.test/")]
    [InlineData("https://127.0.0.1/")]
    [InlineData("https://identity.example.test/path")]
    public void InvalidPublicOriginFailsClosed(string origin)
    {
        AssertDisabled(
            Capability() with { PublicHttpsOrigin = new Uri(origin) },
            Persistence(),
            Activation());
    }

    [Fact]
    public void MissingCapabilityReferencesFailClosed()
    {
        AssertDisabled(
            Capability() with { ProviderRegistrationReference = null },
            Persistence(),
            Activation());
        AssertDisabled(
            Capability() with { SigningKeyReference = null },
            Persistence(),
            Activation());
    }

    [Fact]
    public void DiagnosticsRedactAllAlignedConfiguration()
    {
        var plan =
            CommunityGoogleAuthenticatedRuntimeActivationAdmission.Evaluate(
                Capability(),
                Persistence(),
                Activation());

        var text = plan.ToString();

        Assert.Contains("PublicHttpsOrigin = [REDACTED]", text);
        Assert.Contains("BuilderValues = [REDACTED]", text);
        Assert.Contains("Persistence = [PRESENT]", text);
        Assert.Contains("ActivationIntent = [PRESENT]", text);
        Assert.DoesNotContain("identity.example.test", text);
        Assert.DoesNotContain("community/google/admission", text);
    }

    private static IdentityCapabilityConfiguration Capability() =>
        new(
            IdentityContractValidator.CurrentVersion,
            AccountsEnabled: true,
            RepositoryReady: false,
            TokenIssuanceEnabled: true,
            SigningReference,
            ExternalProviderEnabled: true,
            ProviderReference,
            AuthorizationCallbacksEnabled: true,
            new Uri("https://identity.example.test/"),
            MigrationsCurrent: false);

    private static CommunityIdentityPersistenceIntentConfiguration
        Persistence() =>
        new(
            CommunityIdentityPersistenceIntentConfigurationLoader.CurrentVersion,
            CommunityIdentityPersistenceProvider.PostgreSql,
            ConnectionReference,
            CommandTimeoutSeconds: 5,
            MaximumPoolSize: 20);

    private static CommunityGoogleAuthenticatedRuntimeActivationIntent
        Activation() =>
        new(
            CommunityGoogleAuthenticatedRuntimeActivationIntentLoader
                .CurrentVersion,
            "1234567890-runtime.apps.googleusercontent.com",
            new Uri("https://identity.example.test/"),
            new Uri("https://api.example.test/"),
            "signing_key_01",
            ProviderReference,
            ConnectionReference,
            SigningReference,
            RefreshReference,
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1));

    private static ProtectedConfigurationReference Reference(string id) =>
        new(
            IdentityContractValidator.CurrentVersion,
            ProtectedConfigurationReferenceKind.ManagedSecretStore,
            id);

    private static void AssertDisabled(
        IdentityCapabilityConfiguration capability,
        CommunityIdentityPersistenceIntentConfiguration persistence,
        CommunityGoogleAuthenticatedRuntimeActivationIntent activation)
    {
        var plan =
            CommunityGoogleAuthenticatedRuntimeActivationAdmission.Evaluate(
                capability,
                persistence,
                activation);

        Assert.Same(
            CommunityGoogleAuthenticatedRuntimeActivationPlan.Disabled,
            plan);
        Assert.False(plan.IsAdmissible);
        Assert.Null(plan.PublicHttpsOrigin);
        Assert.Null(plan.ExpectedGoogleClientId);
        Assert.Null(plan.AccessTokenOptions);
        Assert.Null(plan.PersistenceIntent);
        Assert.Null(plan.ActivationIntent);
    }
}
