using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Converts one bounded schema probe and already-resolved opaque references into
/// short-lived non-secret readiness evidence.
/// </summary>
public sealed class CommunityPostgreSqlRuntimeReadinessSource :
    ICommunityApiRuntimeReadinessSource
{
    private readonly IDbContextFactory<CommunityIdentityDbContext> contextFactory;
    private readonly TimeProvider timeProvider;
    private readonly TimeSpan probeTimeout;
    private readonly TimeSpan evidenceLifetime;
    private readonly ProtectedConfigurationReference? resolvedSigningKeyReference;
    private readonly ProtectedConfigurationReference? resolvedProviderRegistrationReference;

    /// <summary>Creates an unregistered source without resolving a protected value.</summary>
    public CommunityPostgreSqlRuntimeReadinessSource(
        IDbContextFactory<CommunityIdentityDbContext> contextFactory,
        TimeProvider timeProvider,
        TimeSpan probeTimeout,
        TimeSpan evidenceLifetime,
        ProtectedConfigurationReference? resolvedSigningKeyReference,
        ProtectedConfigurationReference? resolvedProviderRegistrationReference)
    {
        ArgumentNullException.ThrowIfNull(contextFactory);
        ArgumentNullException.ThrowIfNull(timeProvider);
        if (probeTimeout <= TimeSpan.Zero ||
            probeTimeout > CommunityIdentitySchemaReadinessProbe.MaximumTimeout)
        {
            throw new ArgumentOutOfRangeException(nameof(probeTimeout));
        }

        if (evidenceLifetime <= TimeSpan.Zero ||
            evidenceLifetime > CommunityApiRuntimeReadinessComposer.MaximumEvidenceLifetime)
        {
            throw new ArgumentOutOfRangeException(nameof(evidenceLifetime));
        }

        ValidateReferences(
            resolvedSigningKeyReference,
            resolvedProviderRegistrationReference);
        this.contextFactory = contextFactory;
        this.timeProvider = timeProvider;
        this.probeTimeout = probeTimeout;
        this.evidenceLifetime = evidenceLifetime;
        this.resolvedSigningKeyReference = resolvedSigningKeyReference;
        this.resolvedProviderRegistrationReference =
            resolvedProviderRegistrationReference;
    }

    /// <inheritdoc />
    public async ValueTask<CommunityApiRuntimeReadinessEvidence> ReadAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = await CommunityIdentitySchemaReadinessProbe.ReadAsync(
                contextFactory,
                probeTimeout,
                cancellationToken)
            .ConfigureAwait(false);
        var observedAtUtc = timeProvider.GetUtcNow().ToUniversalTime();
        return new CommunityApiRuntimeReadinessEvidence(
            IdentityContractValidator.CurrentVersion,
            observedAtUtc,
            observedAtUtc.Add(evidenceLifetime),
            schema.RepositoryReady,
            schema.MigrationsCurrent,
            resolvedSigningKeyReference,
            resolvedProviderRegistrationReference);
    }

    private static void ValidateReferences(
        ProtectedConfigurationReference? signing,
        ProtectedConfigurationReference? provider)
    {
        IdentityStartupGate.Validate(
            IdentityCapabilityConfiguration.Disabled with
            {
                SigningKeyReference = signing,
                ProviderRegistrationReference = provider,
            });
    }
}
