using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

internal sealed record CommunityGoogleConnectionSchemaProbeResult(
    bool RepositoryReady,
    bool MigrationsCurrent);

/// <summary>
/// Validates one resolved connection payload and reads its exact schema without
/// mutating it.
/// </summary>
internal interface ICommunityGoogleConnectionSchemaReadinessProbe
{
    ValueTask<CommunityGoogleConnectionSchemaProbeResult> ReadAsync(
        ProtectedConfigurationSecret connectionSecret,
        CommunityIdentityPersistenceIntentConfiguration persistenceIntent,
        CancellationToken cancellationToken);
}

internal interface ICommunityGoogleAuthenticatedRuntimeReadinessEvidenceSource
{
    ValueTask<CommunityGoogleAuthenticatedRuntimeReadinessEvidence> ReadAsync(
        CancellationToken cancellationToken);
}

/// <summary>
/// Resolves the exact four plan references under one bound and emits only
/// short-lived non-secret readiness evidence.
/// </summary>
internal sealed class CommunityGoogleAuthenticatedRuntimeReadinessSource :
    ICommunityGoogleAuthenticatedRuntimeReadinessEvidenceSource
{
    private readonly CommunityGoogleAuthenticatedRuntimeActivationPlan plan;
    private readonly IProtectedConfigurationReferenceResolver resolver;
    private readonly ICommunityGoogleConnectionSchemaReadinessProbe schemaProbe;
    private readonly TimeProvider timeProvider;
    private readonly TimeSpan operationTimeout;
    private readonly TimeSpan evidenceLifetime;

    internal CommunityGoogleAuthenticatedRuntimeReadinessSource(
        CommunityGoogleAuthenticatedRuntimeActivationPlan plan,
        IProtectedConfigurationReferenceResolver resolver,
        ICommunityGoogleConnectionSchemaReadinessProbe schemaProbe,
        TimeProvider timeProvider,
        TimeSpan operationTimeout,
        TimeSpan evidenceLifetime)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(schemaProbe);
        ArgumentNullException.ThrowIfNull(timeProvider);
        if (!plan.IsAdmissible ||
            plan.ActivationIntent is null ||
            plan.PersistenceIntent is null)
        {
            throw new ArgumentException(
                "An admissible activation plan is required.",
                nameof(plan));
        }

        if (operationTimeout <= TimeSpan.Zero ||
            operationTimeout >
                BoundedProtectedConfigurationReferenceResolver.MaximumTimeout)
        {
            throw new ArgumentOutOfRangeException(nameof(operationTimeout));
        }

        if (evidenceLifetime <= TimeSpan.Zero ||
            evidenceLifetime >
                CommunityGoogleAuthenticatedRuntimeReadinessAdmission
                    .MaximumEvidenceLifetime)
        {
            throw new ArgumentOutOfRangeException(nameof(evidenceLifetime));
        }

        this.plan = plan;
        this.resolver = resolver;
        this.schemaProbe = schemaProbe;
        this.timeProvider = timeProvider;
        this.operationTimeout = operationTimeout;
        this.evidenceLifetime = evidenceLifetime;
    }

    public async ValueTask<
        CommunityGoogleAuthenticatedRuntimeReadinessEvidence> ReadAsync(
            CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var operationCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        operationCancellation.CancelAfter(operationTimeout);
        var activation = plan.ActivationIntent!;
        var token = operationCancellation.Token;
        var tasks = new[]
        {
            ResolveAsync(activation.ProviderRegistrationReference!, token),
            ResolveAsync(activation.ConnectionReference!, token),
            ResolveAsync(activation.SigningKeyReference!, token),
            ResolveAsync(activation.RefreshHashKeyReference!, token),
        };

        try
        {
            var secrets = await Task.WhenAll(tasks).ConfigureAwait(false);
            var provider = secrets[0];
            var connection = secrets[1];
            var signing = secrets[2];
            var refresh = secrets[3];
            if (provider is null ||
                connection is null ||
                signing is null ||
                refresh is null ||
                !CommunityGoogleProviderRegistrationPayloadValidator.IsValid(
                    provider) ||
                !CommunityEs256SigningKeyPayloadValidator.IsValid(signing) ||
                !IsValidRefreshKey(refresh))
            {
                return CommunityGoogleAuthenticatedRuntimeReadinessEvidence
                    .Unavailable;
            }

            var schema = await schemaProbe.ReadAsync(
                    connection,
                    plan.PersistenceIntent!,
                    token)
                .ConfigureAwait(false);
            var observedAtUtc =
                timeProvider.GetUtcNow().ToUniversalTime();
            return new(
                IdentityContractValidator.CurrentVersion,
                observedAtUtc,
                observedAtUtc.Add(evidenceLifetime),
                schema.RepositoryReady,
                schema.MigrationsCurrent,
                activation.ProviderRegistrationReference,
                activation.ConnectionReference,
                activation.SigningKeyReference,
                activation.RefreshHashKeyReference);
        }
        catch (OperationCanceledException) when (
            !cancellationToken.IsCancellationRequested)
        {
            return CommunityGoogleAuthenticatedRuntimeReadinessEvidence
                .Unavailable;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return CommunityGoogleAuthenticatedRuntimeReadinessEvidence
                .Unavailable;
        }
        finally
        {
            foreach (var task in tasks)
            {
                if (task.IsCompletedSuccessfully)
                {
                    task.Result?.Dispose();
                }
            }
        }
    }

    public override string ToString() =>
        $"{nameof(CommunityGoogleAuthenticatedRuntimeReadinessSource)} {{ " +
        $"References = [REDACTED], Bounds = [BOUNDED], " +
        $"Resolver = [REDACTED], Probe = [REDACTED] }}";

    private Task<ProtectedConfigurationSecret?> ResolveAsync(
        ProtectedConfigurationReference reference,
        CancellationToken cancellationToken) =>
        BoundedProtectedConfigurationReferenceResolver.ResolveAsync(
                resolver,
                reference,
                operationTimeout,
                cancellationToken)
            .AsTask();

    private static bool IsValidRefreshKey(
        ProtectedConfigurationSecret secret)
    {
        var result = CommunityRefreshTokenHashKeyHandle.Create(secret);
        result.Handle?.Dispose();
        return result.IsValid;
    }
}
