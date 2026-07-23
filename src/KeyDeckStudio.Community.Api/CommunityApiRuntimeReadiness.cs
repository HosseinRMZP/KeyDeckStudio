using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>Short-lived non-secret evidence observed directly from future runtime dependencies.</summary>
/// <param name="Version">The schema version.</param>
/// <param name="ObservedAtUtc">When the dependency checks completed.</param>
/// <param name="ExpiresAtUtc">When the complete evidence snapshot becomes stale.</param>
/// <param name="RepositoryReady">Whether the production repository check succeeded.</param>
/// <param name="MigrationsCurrent">Whether the production schema check succeeded.</param>
/// <param name="ResolvedSigningKeyReference">The exact configured signing reference that resolved.</param>
/// <param name="ResolvedProviderRegistrationReference">The exact configured provider reference that resolved.</param>
public sealed record CommunityApiRuntimeReadinessEvidence(
    int Version,
    DateTimeOffset ObservedAtUtc,
    DateTimeOffset ExpiresAtUtc,
    bool RepositoryReady,
    bool MigrationsCurrent,
    ProtectedConfigurationReference? ResolvedSigningKeyReference,
    ProtectedConfigurationReference? ResolvedProviderRegistrationReference)
{
    /// <summary>Gets the immutable default representing no runtime evidence.</summary>
    public static CommunityApiRuntimeReadinessEvidence Unavailable { get; } = new(
        IdentityContractValidator.CurrentVersion,
        DateTimeOffset.UnixEpoch,
        DateTimeOffset.UnixEpoch,
        RepositoryReady: false,
        MigrationsCurrent: false,
        ResolvedSigningKeyReference: null,
        ResolvedProviderRegistrationReference: null);

    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CommunityApiRuntimeReadinessEvidence)} {{ " +
        $"RepositoryReady = {RepositoryReady}, MigrationsCurrent = {MigrationsCurrent}, " +
        $"SigningKeyReference = {Presence(ResolvedSigningKeyReference)}, " +
        $"ProviderRegistrationReference = {Presence(ResolvedProviderRegistrationReference)} }}";

    private static string Presence(object? value) => value is null ? "[MISSING]" : "[PRESENT]";
}

/// <summary>The closed result of combining configured intent with runtime-owned evidence.</summary>
/// <param name="IsValid">Whether both inputs were valid and consistently bound.</param>
/// <param name="Configuration">The effective startup-gate configuration.</param>
public sealed record CommunityApiRuntimeReadinessComposition(
    bool IsValid,
    IdentityCapabilityConfiguration Configuration);

/// <summary>Builds effective startup readiness without resolving or carrying a secret.</summary>
public static class CommunityApiRuntimeReadinessComposer
{
    /// <summary>The longest accepted lifetime for one runtime evidence snapshot.</summary>
    public static readonly TimeSpan MaximumEvidenceLifetime = TimeSpan.FromMinutes(5);

    /// <summary>Combines strict deployment intent with exact, fresh runtime evidence.</summary>
    /// <param name="configuration">The strict configuration-loader result.</param>
    /// <param name="evidence">The untrusted non-secret runtime evidence.</param>
    /// <param name="nowUtc">The caller-owned UTC clock value.</param>
    /// <returns>A closed effective configuration.</returns>
    public static CommunityApiRuntimeReadinessComposition Compose(
        CommunityApiIdentityConfigurationLoadResult configuration,
        CommunityApiRuntimeReadinessEvidence evidence,
        DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(evidence);
        ValidateUtc(nowUtc, nameof(nowUtc));

        if (!configuration.IsValid)
        {
            return Invalid();
        }

        try
        {
            IdentityStartupGate.Validate(configuration.Configuration);
        }
        catch (ArgumentException)
        {
            return Invalid();
        }

        if (!TryValidateEvidence(evidence, nowUtc) ||
            !ReferenceCanBind(
                configuration.Configuration.SigningKeyReference,
                evidence.ResolvedSigningKeyReference) ||
            !ReferenceCanBind(
                configuration.Configuration.ProviderRegistrationReference,
                evidence.ResolvedProviderRegistrationReference))
        {
            return Invalid();
        }

        var effective = configuration.Configuration with
        {
            RepositoryReady = evidence.RepositoryReady,
            MigrationsCurrent = evidence.MigrationsCurrent,
            SigningKeyReference = evidence.ResolvedSigningKeyReference,
            ProviderRegistrationReference = evidence.ResolvedProviderRegistrationReference,
        };
        return new CommunityApiRuntimeReadinessComposition(true, effective);
    }

    private static bool TryValidateEvidence(
        CommunityApiRuntimeReadinessEvidence evidence,
        DateTimeOffset nowUtc)
    {
        if (evidence == CommunityApiRuntimeReadinessEvidence.Unavailable)
        {
            return true;
        }

        if (evidence.Version != IdentityContractValidator.CurrentVersion ||
            evidence.ObservedAtUtc.Offset != TimeSpan.Zero ||
            evidence.ExpiresAtUtc.Offset != TimeSpan.Zero ||
            evidence.ObservedAtUtc > nowUtc ||
            evidence.ExpiresAtUtc <= nowUtc ||
            evidence.ExpiresAtUtc <= evidence.ObservedAtUtc ||
            evidence.ExpiresAtUtc - evidence.ObservedAtUtc > MaximumEvidenceLifetime)
        {
            return false;
        }

        return true;
    }

    private static bool ReferenceCanBind(
        ProtectedConfigurationReference? configured,
        ProtectedConfigurationReference? resolved) =>
        resolved is null || configured == resolved;

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Clock value must use UTC.", parameterName);
        }
    }

    private static CommunityApiRuntimeReadinessComposition Invalid() =>
        new(false, IdentityCapabilityConfiguration.Disabled);
}
