using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Owns one unregistered host lifetime and permits its one startup attempt only
/// after exact four-reference readiness admission.
/// </summary>
internal sealed class CommunityGoogleReadinessGatedHostLifetime :
    IAsyncDisposable
{
    private readonly SemaphoreSlim startupGate = new(1, 1);
    private readonly CommunityGoogleAuthenticatedRuntimeActivationPlan plan;
    private readonly ICommunityGoogleAuthenticatedRuntimeReadinessEvidenceSource
        readinessSource;
    private readonly CommunityGoogleMinimalAuditWriter auditWriter;
    private readonly CommunityGoogleAuthenticatedRuntimeHostLifetime host;
    private readonly TimeProvider timeProvider;
    private int shutdownAuditClaimed;
    private int shutdownRequested;
    private int state;

    internal CommunityGoogleReadinessGatedHostLifetime(
        CommunityGoogleAuthenticatedRuntimeActivationPlan plan,
        ICommunityGoogleAuthenticatedRuntimeReadinessEvidenceSource
            readinessSource,
        CommunityGoogleMinimalAuditWriter auditWriter,
        CommunityGoogleAuthenticatedRuntimeHostLifetime host,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(readinessSource);
        ArgumentNullException.ThrowIfNull(auditWriter);
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(timeProvider);
        if (!plan.IsAdmissible)
        {
            throw new ArgumentException(
                "An admissible activation plan is required.",
                nameof(plan));
        }

        this.plan = plan;
        this.readinessSource = readinessSource;
        this.auditWriter = auditWriter;
        this.host = host;
        this.timeProvider = timeProvider;
    }

    internal bool IsShutdownRequested =>
        Volatile.Read(ref shutdownRequested) != 0;

    internal async ValueTask<
        CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult> StartAsync(
            CancellationToken cancellationToken)
    {
        if (IsShutdownRequested)
        {
            return CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult
                .Closed;
        }

        await startupGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (IsShutdownRequested || state == (int)GateState.Closed)
            {
                return CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult
                    .Closed;
            }

            if (state == (int)GateState.Started)
            {
                return CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult
                    .Started;
            }

            try
            {
                var evidence = await readinessSource.ReadAsync(
                        cancellationToken)
                    .ConfigureAwait(false);
                var observedAtUtc =
                    timeProvider.GetUtcNow().ToUniversalTime();
                var admission =
                    CommunityGoogleAuthenticatedRuntimeReadinessAdmission
                        .Evaluate(
                            plan,
                            evidence,
                            observedAtUtc);
                if (!admission.IsReady || IsShutdownRequested)
                {
                    state = (int)GateState.Closed;
                    await host.DisposeAsync().ConfigureAwait(false);
                    return
                        CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult
                            .Closed;
                }

                var audit = await auditWriter.WriteAsync(
                        new CommunityGoogleAuditEvent(
                            IdentityContractValidator.CurrentVersion,
                            CommunityGoogleAuditCategory.ReadinessAdmission,
                            CommunityGoogleAuditOutcome.Accepted,
                            observedAtUtc),
                        cancellationToken)
                    .ConfigureAwait(false);
                if (!audit.IsDelivered || IsShutdownRequested)
                {
                    state = (int)GateState.Closed;
                    await host.DisposeAsync().ConfigureAwait(false);
                    return
                        CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult
                            .Closed;
                }

                CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult
                    result;
                try
                {
                    result = await host.StartAsync(cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    await ObserveOutcomeAsync(
                            CommunityGoogleAuditCategory.RuntimeStartup,
                            CommunityGoogleAuditOutcome.Cancelled)
                        .ConfigureAwait(false);
                    throw;
                }
                catch
                {
                    await ObserveOutcomeAsync(
                            CommunityGoogleAuditCategory.RuntimeStartup,
                            CommunityGoogleAuditOutcome.Failed)
                        .ConfigureAwait(false);
                    throw;
                }

                if (!result.IsStarted)
                {
                    await ObserveOutcomeAsync(
                            CommunityGoogleAuditCategory.RuntimeStartup,
                            CommunityGoogleAuditOutcome.Rejected)
                        .ConfigureAwait(false);
                    state = (int)GateState.Closed;
                    return result;
                }

                var startupAudit = await auditWriter.WriteAsync(
                        new CommunityGoogleAuditEvent(
                            IdentityContractValidator.CurrentVersion,
                            CommunityGoogleAuditCategory.RuntimeStartup,
                            CommunityGoogleAuditOutcome.Accepted,
                            timeProvider.GetUtcNow().ToUniversalTime()),
                        cancellationToken)
                    .ConfigureAwait(false);
                if (!startupAudit.IsDelivered || IsShutdownRequested)
                {
                    state = (int)GateState.Closed;
                    await host.DisposeAsync().ConfigureAwait(false);
                    return
                        CommunityGoogleAuthenticatedRuntimeStartupLifetimeResult
                            .Closed;
                }

                state = (int)GateState.Started;
                return result;
            }
            catch
            {
                state = (int)GateState.Closed;
                await host.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }
        finally
        {
            startupGate.Release();
        }
    }

    internal async ValueTask<CommunityGoogleAuthorizationPreparationResult?>
        PrepareAsync(
            CommunityGoogleBoundAuthorizationPreparationRequest request,
            CancellationToken cancellationToken)
    {
        try
        {
            var result = await host.PrepareAsync(request, cancellationToken)
                .ConfigureAwait(false);
            await ObserveOutcomeAsync(
                    CommunityGoogleAuditCategory.AuthorizationPreparation,
                    result is null
                        ? CommunityGoogleAuditOutcome.Rejected
                        : CommunityGoogleAuditOutcome.Accepted)
                .ConfigureAwait(false);
            return result;
        }
        catch (OperationCanceledException)
        {
            await ObserveOutcomeAsync(
                    CommunityGoogleAuditCategory.AuthorizationPreparation,
                    CommunityGoogleAuditOutcome.Cancelled)
                .ConfigureAwait(false);
            throw;
        }
        catch
        {
            await ObserveOutcomeAsync(
                    CommunityGoogleAuditCategory.AuthorizationPreparation,
                    CommunityGoogleAuditOutcome.Failed)
                .ConfigureAwait(false);
            throw;
        }
    }

    internal async ValueTask<AuthenticatedSignInCompletionResult> CompleteAsync(
        CommunityGoogleCallbackRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await host.CompleteAsync(request, cancellationToken)
                .ConfigureAwait(false);
            await ObserveOutcomeAsync(
                    CommunityGoogleAuditCategory.CallbackCompletion,
                    result.Status ==
                        AuthenticatedSignInCompletionStatus.Completed
                        ? CommunityGoogleAuditOutcome.Accepted
                        : CommunityGoogleAuditOutcome.Rejected)
                .ConfigureAwait(false);
            return result;
        }
        catch (OperationCanceledException)
        {
            await ObserveOutcomeAsync(
                    CommunityGoogleAuditCategory.CallbackCompletion,
                    CommunityGoogleAuditOutcome.Cancelled)
                .ConfigureAwait(false);
            throw;
        }
        catch
        {
            await ObserveOutcomeAsync(
                    CommunityGoogleAuditCategory.CallbackCompletion,
                    CommunityGoogleAuditOutcome.Failed)
                .ConfigureAwait(false);
            throw;
        }
    }

    internal async ValueTask<CommunityGoogleAuthenticatedRuntimeHostStopResult>
        StopAsync(CancellationToken cancellationToken)
    {
        Interlocked.Exchange(ref shutdownRequested, 1);
        try
        {
            var result = await host.StopAsync(cancellationToken)
                .ConfigureAwait(false);
            await ObserveShutdownOutcomeOnceAsync(
                    result.IsStopped
                        ? CommunityGoogleAuditOutcome.Accepted
                        : CommunityGoogleAuditOutcome.TimedOut)
                .ConfigureAwait(false);
            return result;
        }
        catch (OperationCanceledException)
        {
            await ObserveShutdownOutcomeOnceAsync(
                    CommunityGoogleAuditOutcome.Cancelled)
                .ConfigureAwait(false);
            throw;
        }
        catch
        {
            await ObserveShutdownOutcomeOnceAsync(
                    CommunityGoogleAuditOutcome.Failed)
                .ConfigureAwait(false);
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        Interlocked.Exchange(ref shutdownRequested, 1);
        try
        {
            await host.DisposeAsync().ConfigureAwait(false);
            await ObserveShutdownOutcomeOnceAsync(
                    CommunityGoogleAuditOutcome.Accepted)
                .ConfigureAwait(false);
        }
        catch
        {
            await ObserveShutdownOutcomeOnceAsync(
                    CommunityGoogleAuditOutcome.Failed)
                .ConfigureAwait(false);
            throw;
        }
    }

    public override string ToString() =>
        $"{nameof(CommunityGoogleReadinessGatedHostLifetime)} {{ " +
        $"ShutdownRequested = {IsShutdownRequested}, " +
        $"Readiness = [REDACTED], Audit = [REDACTED], " +
        $"Runtime = [REDACTED] }}";

    private async ValueTask ObserveOutcomeAsync(
        CommunityGoogleAuditCategory category,
        CommunityGoogleAuditOutcome outcome)
    {
        _ = await auditWriter.WriteAsync(
                new CommunityGoogleAuditEvent(
                    IdentityContractValidator.CurrentVersion,
                    category,
                    outcome,
                    timeProvider.GetUtcNow().ToUniversalTime()),
                CancellationToken.None)
            .ConfigureAwait(false);
    }

    private async ValueTask ObserveShutdownOutcomeOnceAsync(
        CommunityGoogleAuditOutcome outcome)
    {
        if (Interlocked.CompareExchange(
                ref shutdownAuditClaimed,
                1,
                0) != 0)
        {
            return;
        }

        await ObserveOutcomeAsync(
                CommunityGoogleAuditCategory.RuntimeShutdown,
                outcome)
            .ConfigureAwait(false);
    }

    private enum GateState
    {
        Fresh = 0,
        Started = 1,
        Closed = 2,
    }
}
