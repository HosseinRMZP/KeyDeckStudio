using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

internal sealed record CommunityGoogleAuthenticatedRuntimeReadinessEvidence(
    int Version,
    DateTimeOffset ObservedAtUtc,
    DateTimeOffset ExpiresAtUtc,
    bool RepositoryReady,
    bool MigrationsCurrent,
    ProtectedConfigurationReference? ProviderRegistrationReference,
    ProtectedConfigurationReference? ConnectionReference,
    ProtectedConfigurationReference? SigningKeyReference,
    ProtectedConfigurationReference? RefreshHashKeyReference)
{
    internal static CommunityGoogleAuthenticatedRuntimeReadinessEvidence
        Unavailable { get; } =
        new(
            IdentityContractValidator.CurrentVersion,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            RepositoryReady: false,
            MigrationsCurrent: false,
            ProviderRegistrationReference: null,
            ConnectionReference: null,
            SigningKeyReference: null,
            RefreshHashKeyReference: null);

    public override string ToString() =>
        $"{nameof(CommunityGoogleAuthenticatedRuntimeReadinessEvidence)} {{ " +
        $"RepositoryReady = {RepositoryReady}, " +
        $"MigrationsCurrent = {MigrationsCurrent}, " +
        $"References = [REDACTED], Lifetime = [BOUNDED] }}";
}

internal sealed class CommunityGoogleAuthenticatedRuntimeReadinessResult
{
    private CommunityGoogleAuthenticatedRuntimeReadinessResult(bool isReady)
    {
        IsReady = isReady;
    }

    internal static CommunityGoogleAuthenticatedRuntimeReadinessResult
        Ready { get; } = new(true);

    internal static CommunityGoogleAuthenticatedRuntimeReadinessResult
        Blocked { get; } = new(false);

    internal bool IsReady { get; }

    public override string ToString() =>
        $"{nameof(CommunityGoogleAuthenticatedRuntimeReadinessResult)} {{ " +
        $"IsReady = {IsReady}, Evidence = [REDACTED] }}";
}

/// <summary>
/// Purely binds short-lived repository and four-reference evidence to one
/// already-admitted activation plan.
/// </summary>
internal static class
    CommunityGoogleAuthenticatedRuntimeReadinessAdmission
{
    internal static readonly TimeSpan MaximumEvidenceLifetime =
        TimeSpan.FromMinutes(5);

    internal static CommunityGoogleAuthenticatedRuntimeReadinessResult Evaluate(
        CommunityGoogleAuthenticatedRuntimeActivationPlan plan,
        CommunityGoogleAuthenticatedRuntimeReadinessEvidence evidence,
        DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(evidence);

        var activation = plan.ActivationIntent;
        if (!plan.IsAdmissible ||
            activation is null ||
            evidence.Version != IdentityContractValidator.CurrentVersion ||
            nowUtc.Offset != TimeSpan.Zero ||
            evidence.ObservedAtUtc.Offset != TimeSpan.Zero ||
            evidence.ExpiresAtUtc.Offset != TimeSpan.Zero ||
            evidence.ObservedAtUtc > nowUtc ||
            evidence.ExpiresAtUtc <= nowUtc ||
            evidence.ExpiresAtUtc <= evidence.ObservedAtUtc ||
            evidence.ExpiresAtUtc - evidence.ObservedAtUtc >
                MaximumEvidenceLifetime ||
            !evidence.RepositoryReady ||
            !evidence.MigrationsCurrent ||
            evidence.ProviderRegistrationReference !=
                activation.ProviderRegistrationReference ||
            evidence.ConnectionReference != activation.ConnectionReference ||
            evidence.SigningKeyReference != activation.SigningKeyReference ||
            evidence.RefreshHashKeyReference !=
                activation.RefreshHashKeyReference)
        {
            return CommunityGoogleAuthenticatedRuntimeReadinessResult.Blocked;
        }

        return CommunityGoogleAuthenticatedRuntimeReadinessResult.Ready;
    }
}
