namespace KeyDeckStudio.Identity;

/// <summary>The atomic result of combined replay and abuse admission.</summary>
public enum IdentityAdmissionStatus
{
    /// <summary>Both protections were consumed and processing may continue.</summary>
    Admitted = 0,
    /// <summary>An equivalent request is already executing.</summary>
    ReplayInProgress = 1,
    /// <summary>An equivalent completed request was replayed.</summary>
    Replayed = 2,
    /// <summary>The request ID was reused for different content.</summary>
    FingerprintMismatch = 3,
    /// <summary>The request admission lifetime elapsed.</summary>
    Expired = 4,
    /// <summary>The independent operation budget was exhausted.</summary>
    RateLimited = 5,
}

internal enum IdentityPipelineStopReason
{
    None = 0,
    StartupConfigurationInvalid = 1,
    StartupBlocked = 2,
    InvalidRequest = 3,
    RequestExpired = 4,
    ReplayInProgress = 5,
    ReplayDetected = 6,
    ReplayFingerprintMismatch = 7,
    RateLimited = 8,
    AdmissionGuardInvalid = 9,
}

/// <summary>Validated inputs that must be admitted through one atomic boundary.</summary>
/// <param name="ReplayRegistration">The replay/idempotency registration.</param>
/// <param name="AbuseKey">The derived privacy-preserving client key.</param>
/// <param name="RateLimitRule">The operation's independent abuse budget.</param>
public sealed record IdentityAdmissionRequest(
    IdentityReplayRegistration ReplayRegistration,
    IdentityAbuseKey AbuseKey,
    IdentityRateLimitRule RateLimitRule);

/// <summary>An atomic admission result with optional safe throttling details.</summary>
/// <param name="Status">The combined admission status.</param>
/// <param name="RateLimitDecision">The denied rate decision only when throttled.</param>
/// <param name="Lease">The short-lived completion lease only when admitted.</param>
public sealed record IdentityAdmissionDecision(
    IdentityAdmissionStatus Status,
    IdentityRateLimitDecision? RateLimitDecision,
    IdentityAdmissionLease? Lease = null);

internal sealed record IdentityRequestPipelineResult(
    IdentityPublicResult PublicResult,
    IdentityPublicThrottleResult? PublicThrottle,
    IdentityAdmissionLease? AdmissionLease,
    IdentityPipelineStopReason StopReason)
{
    public override string ToString() =>
        $"{nameof(IdentityRequestPipelineResult)} {{ RequestId = {PublicResult.RequestId}, " +
        $"Outcome = {PublicResult.Outcome}, StopReason = {StopReason} }}";
}

/// <summary>Atomic boundary combining replay registration and rate-limit consumption.</summary>
public interface IIdentityAdmissionGuard
{
    /// <summary>Admits one request without partial state consumption.</summary>
    /// <param name="request">The validated admission inputs.</param>
    /// <param name="observedAt">The current UTC time.</param>
    /// <param name="cancellationToken">Cancellation observed before mutation.</param>
    /// <returns>The combined atomic decision.</returns>
    ValueTask<IdentityAdmissionDecision> AdmitAsync(
        IdentityAdmissionRequest request,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken);
}

internal sealed class IdentityRequestPipeline(IIdentityAdmissionGuard admissionGuard)
{
    private readonly IIdentityAdmissionGuard admissionGuard =
        admissionGuard ?? throw new ArgumentNullException(nameof(admissionGuard));

    public ValueTask<IdentityRequestPipelineResult> EvaluateAsync(
        IdentityCapabilityConfiguration configuration,
        AuthorizationStartApiRequest request,
        IdentityAbuseKey abuseKey,
        string fingerprintHash,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken) =>
        EvaluateCoreAsync(
            configuration,
            request?.Context,
            IdentityApiOperation.AuthorizationStart,
            abuseKey,
            fingerprintHash,
            observedAt,
            () => IdentityApiContractValidator.Validate(request!, observedAt),
            cancellationToken);

    public ValueTask<IdentityRequestPipelineResult> EvaluateAsync(
        IdentityCapabilityConfiguration configuration,
        ProviderCallbackCompletionApiRequest request,
        IdentityAbuseKey abuseKey,
        string fingerprintHash,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken) =>
        EvaluateCoreAsync(
            configuration,
            request?.Context,
            IdentityApiOperation.ProviderCallback,
            abuseKey,
            fingerprintHash,
            observedAt,
            () => IdentityApiContractValidator.Validate(request!, observedAt),
            cancellationToken);

    public ValueTask<IdentityRequestPipelineResult> EvaluateAsync(
        IdentityCapabilityConfiguration configuration,
        AuthorizationCodeRedeemApiRequest request,
        IdentityAbuseKey abuseKey,
        string fingerprintHash,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken) =>
        EvaluateCoreAsync(
            configuration,
            request?.Context,
            IdentityApiOperation.AuthorizationCodeRedemption,
            abuseKey,
            fingerprintHash,
            observedAt,
            () => IdentityApiContractValidator.Validate(request!, observedAt),
            cancellationToken);

    public ValueTask<IdentityRequestPipelineResult> EvaluateAsync(
        IdentityCapabilityConfiguration configuration,
        RefreshSessionApiRequest request,
        IdentityAbuseKey abuseKey,
        string fingerprintHash,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken) =>
        EvaluateCoreAsync(
            configuration,
            request?.Context,
            IdentityApiOperation.RefreshSession,
            abuseKey,
            fingerprintHash,
            observedAt,
            () => IdentityApiContractValidator.Validate(request!, observedAt),
            cancellationToken);

    public ValueTask<IdentityRequestPipelineResult> EvaluateAsync(
        IdentityCapabilityConfiguration configuration,
        LogoutApiRequest request,
        IdentityAbuseKey abuseKey,
        string fingerprintHash,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken) =>
        EvaluateCoreAsync(
            configuration,
            request?.Context,
            IdentityApiOperation.Logout,
            abuseKey,
            fingerprintHash,
            observedAt,
            () => IdentityApiContractValidator.Validate(request!, observedAt),
            cancellationToken);

    public ValueTask<IdentityRequestPipelineResult> EvaluateAsync(
        IdentityCapabilityConfiguration configuration,
        LogoutAllApiRequest request,
        IdentityAbuseKey abuseKey,
        string fingerprintHash,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken) =>
        EvaluateCoreAsync(
            configuration,
            request?.Context,
            IdentityApiOperation.LogoutAll,
            abuseKey,
            fingerprintHash,
            observedAt,
            () => IdentityApiContractValidator.Validate(request!, observedAt),
            cancellationToken);

    private async ValueTask<IdentityRequestPipelineResult> EvaluateCoreAsync(
        IdentityCapabilityConfiguration configuration,
        IdentityApiRequestContext? context,
        IdentityApiOperation operation,
        IdentityAbuseKey abuseKey,
        string fingerprintHash,
        DateTimeOffset observedAt,
        Action validateRequest,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IdentityStartupReadiness readiness;
        try
        {
            readiness = IdentityStartupGate.Evaluate(configuration);
        }
        catch (ArgumentException)
        {
            return Reject(context, IdentityPipelineStopReason.StartupConfigurationInvalid, IdentityPublicErrorCode.TemporarilyUnavailable);
        }

        if (!readiness.IsReady)
        {
            return Reject(context, IdentityPipelineStopReason.StartupBlocked, IdentityPublicErrorCode.TemporarilyUnavailable);
        }

        IdentityAdmissionRequest admission;
        try
        {
            validateRequest();
            IdentityRateLimitPolicy.Validate(abuseKey);
            if (abuseKey.Operation != operation)
            {
                throw new ArgumentException("Abuse key operation does not match the request.", nameof(abuseKey));
            }

            var replay = new IdentityReplayRegistration(
                IdentityContractValidator.CurrentVersion,
                context!.RequestId,
                operation,
                fingerprintHash,
                context.RequestedAt,
                context.DeadlineAt);
            var validation = IdentityReplayPolicy.Register(replay, null, observedAt);
            if (validation.Status == IdentityReplayRegistrationStatus.Expired)
            {
                return Reject(context, IdentityPipelineStopReason.RequestExpired, IdentityPublicErrorCode.RequestExpired);
            }

            admission = new IdentityAdmissionRequest(replay, abuseKey, IdentityRateLimitDefaults.Get(operation));
        }
        catch (ArgumentException)
        {
            return Reject(context, IdentityPipelineStopReason.InvalidRequest, IdentityPublicErrorCode.InvalidRequest);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var decision = await admissionGuard
            .AdmitAsync(admission, observedAt, cancellationToken)
            .ConfigureAwait(false);

        if (decision is null ||
            !Enum.IsDefined(decision.Status) ||
            (decision.Status != IdentityAdmissionStatus.RateLimited && decision.RateLimitDecision is not null) ||
            (decision.Status == IdentityAdmissionStatus.Admitted) != (decision.Lease is not null))
        {
            return Reject(context, IdentityPipelineStopReason.AdmissionGuardInvalid, IdentityPublicErrorCode.TemporarilyUnavailable);
        }

        if (decision.Status == IdentityAdmissionStatus.RateLimited)
        {
            try
            {
                return Throttled(context!, decision);
            }
            catch (ArgumentException)
            {
                return Reject(context, IdentityPipelineStopReason.AdmissionGuardInvalid, IdentityPublicErrorCode.TemporarilyUnavailable);
            }
        }

        return decision.Status switch
        {
            IdentityAdmissionStatus.Admitted => Accept(context!, decision.Lease!),
            IdentityAdmissionStatus.ReplayInProgress =>
                Reject(context, IdentityPipelineStopReason.ReplayInProgress, IdentityPublicErrorCode.RequestRejected),
            IdentityAdmissionStatus.Replayed =>
                Reject(context, IdentityPipelineStopReason.ReplayDetected, IdentityPublicErrorCode.RequestRejected),
            IdentityAdmissionStatus.FingerprintMismatch =>
                Reject(context, IdentityPipelineStopReason.ReplayFingerprintMismatch, IdentityPublicErrorCode.RequestRejected),
            IdentityAdmissionStatus.Expired =>
                Reject(context, IdentityPipelineStopReason.RequestExpired, IdentityPublicErrorCode.RequestExpired),
            _ => throw new InvalidOperationException("Admission guard returned an unknown status."),
        };
    }

    private static IdentityRequestPipelineResult Accept(
        IdentityApiRequestContext context,
        IdentityAdmissionLease lease) =>
        new(
            new IdentityPublicResult(
                IdentityContractValidator.CurrentVersion,
                context.RequestId,
                IdentityPublicOutcome.Accepted,
                null),
            null,
            lease,
            IdentityPipelineStopReason.None);

    private static IdentityRequestPipelineResult Reject(
        IdentityApiRequestContext? context,
        IdentityPipelineStopReason reason,
        IdentityPublicErrorCode errorCode) =>
        new(
            new IdentityPublicResult(
                IdentityContractValidator.CurrentVersion,
                context?.RequestId ?? Guid.Empty,
                IdentityPublicOutcome.Rejected,
                errorCode),
            null,
            null,
            reason);

    private static IdentityRequestPipelineResult Throttled(
        IdentityApiRequestContext context,
        IdentityAdmissionDecision admission)
    {
        if (admission.RateLimitDecision is null)
        {
            throw new InvalidOperationException("Rate-limited admission must include a decision.");
        }

        var throttle = IdentityRateLimitPolicy.CreatePublicResult(context, admission.RateLimitDecision);
        return new(
            new IdentityPublicResult(
                IdentityContractValidator.CurrentVersion,
                context.RequestId,
                IdentityPublicOutcome.Rejected,
                throttle.ErrorCode),
            throttle,
            null,
            IdentityPipelineStopReason.RateLimited);
    }
}
