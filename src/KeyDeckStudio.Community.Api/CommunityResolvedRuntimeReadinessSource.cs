using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Proves exact protected references resolve, clears their temporary values and
/// delegates schema evidence creation without retaining a secret.
/// </summary>
public sealed class CommunityResolvedRuntimeReadinessSource :
    ICommunityApiRuntimeReadinessSource
{
    private readonly IDbContextFactory<CommunityIdentityDbContext> contextFactory;
    private readonly IProtectedConfigurationReferenceResolver resolver;
    private readonly TimeProvider timeProvider;
    private readonly TimeSpan operationTimeout;
    private readonly TimeSpan evidenceLifetime;
    private readonly ProtectedConfigurationReference signingKeyReference;
    private readonly ProtectedConfigurationReference providerRegistrationReference;

    /// <summary>Creates an unregistered fail-closed readiness coordinator.</summary>
    public CommunityResolvedRuntimeReadinessSource(
        IDbContextFactory<CommunityIdentityDbContext> contextFactory,
        IProtectedConfigurationReferenceResolver resolver,
        TimeProvider timeProvider,
        TimeSpan operationTimeout,
        TimeSpan evidenceLifetime,
        ProtectedConfigurationReference signingKeyReference,
        ProtectedConfigurationReference providerRegistrationReference)
    {
        ArgumentNullException.ThrowIfNull(contextFactory);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(signingKeyReference);
        ArgumentNullException.ThrowIfNull(providerRegistrationReference);
        if (operationTimeout <= TimeSpan.Zero ||
            operationTimeout > CommunityApiRuntimeReadinessReader.MaximumReadTimeout)
        {
            throw new ArgumentOutOfRangeException(nameof(operationTimeout));
        }

        ValidateReferences(signingKeyReference, providerRegistrationReference);
        this.contextFactory = contextFactory;
        this.resolver = resolver;
        this.timeProvider = timeProvider;
        this.operationTimeout = operationTimeout;
        this.evidenceLifetime = evidenceLifetime;
        this.signingKeyReference = signingKeyReference;
        this.providerRegistrationReference = providerRegistrationReference;

        _ = new CommunityPostgreSqlRuntimeReadinessSource(
            contextFactory,
            timeProvider,
            operationTimeout,
            evidenceLifetime,
            signingKeyReference,
            providerRegistrationReference);
    }

    /// <inheritdoc />
    public async ValueTask<CommunityApiRuntimeReadinessEvidence> ReadAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var operationCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        operationCancellation.CancelAfter(operationTimeout);
        var token = operationCancellation.Token;
        var signingTask = ResolveAsync(signingKeyReference, token);
        var providerTask = ResolveAsync(providerRegistrationReference, token);
        var tasks = new[] { signingTask, providerTask };
        try
        {
            var secrets = await Task.WhenAll(tasks).ConfigureAwait(false);
            var signingSecret = secrets[0];
            var providerSecret = secrets[1];
            var source = new CommunityPostgreSqlRuntimeReadinessSource(
                contextFactory,
                timeProvider,
                operationTimeout,
                evidenceLifetime,
                signingSecret is not null &&
                    CommunityEs256SigningKeyPayloadValidator.IsValid(signingSecret)
                        ? signingKeyReference
                        : null,
                providerSecret is not null &&
                    CommunityGoogleProviderRegistrationPayloadValidator.IsValid(providerSecret)
                        ? providerRegistrationReference
                        : null);
            return await source.ReadAsync(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return CommunityApiRuntimeReadinessEvidence.Unavailable;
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

    private Task<ProtectedConfigurationSecret?> ResolveAsync(
        ProtectedConfigurationReference reference,
        CancellationToken cancellationToken) =>
        BoundedProtectedConfigurationReferenceResolver.ResolveAsync(
                resolver,
                reference,
                operationTimeout,
                cancellationToken)
            .AsTask();

    private static void ValidateReferences(
        ProtectedConfigurationReference signing,
        ProtectedConfigurationReference provider)
    {
        IdentityStartupGate.Validate(
            IdentityCapabilityConfiguration.Disabled with
            {
                SigningKeyReference = signing,
                ProviderRegistrationReference = provider,
            });
    }
}
