namespace KeyDeckStudio.Identity;

/// <summary>Allowlisted outcomes for a private-media moderation appeal.</summary>
public enum PrivateProcessedMediaModerationAppealOutcome
{
    /// <summary>No valid appeal outcome.</summary>
    None = 0,
    /// <summary>The original Rejected decision remains supported.</summary>
    Upheld = 1,
    /// <summary>The appeal evidence supports overturning the original decision.</summary>
    Overturned = 2,
    /// <summary>Additional bounded owner information is required.</summary>
    NeedsMoreInformation = 3,
}

/// <summary>Allowlisted reasons for a private-media appeal resolution.</summary>
public enum PrivateProcessedMediaModerationAppealResolutionReason
{
    /// <summary>No valid resolution reason.</summary>
    None = 0,
    /// <summary>The original policy decision remains supported.</summary>
    OriginalDecisionSupported = 1,
    /// <summary>New ownership or license evidence was accepted.</summary>
    OwnershipOrLicenseEvidenceAccepted = 2,
    /// <summary>New policy context was accepted.</summary>
    NewPolicyContextAccepted = 3,
    /// <summary>Additional ownership evidence is required.</summary>
    OwnershipEvidenceRequired = 4,
    /// <summary>Additional license evidence is required.</summary>
    LicenseEvidenceRequired = 5,
}

/// <summary>An immutable server-owned resolution for one exact Pending appeal.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="ResolutionId">The opaque server-generated resolution ID.</param>
/// <param name="AppealId">The exact Pending appeal ID.</param>
/// <param name="AppealRequestId">The exact appeal idempotency request ID.</param>
/// <param name="OriginalDecisionId">The exact original Rejected decision ID.</param>
/// <param name="AssetId">The exact private asset ID.</param>
/// <param name="DraftRevision">The exact appealed draft revision.</param>
/// <param name="AppealReceivedAt">The exact appeal receipt time.</param>
/// <param name="OriginalDecisionDecidedAt">The exact original decision time.</param>
/// <param name="ReviewerKind">The independent human reviewer type.</param>
/// <param name="ReviewerId">The opaque independent human reviewer ID.</param>
/// <param name="ReviewerAuthorizationRevision">The exact reviewer authorization revision.</param>
/// <param name="Outcome">The allowlisted appeal outcome.</param>
/// <param name="Reason">The bounded reason compatible with the outcome.</param>
/// <param name="ResolvedAt">The UTC server resolution time.</param>
public sealed record PrivateProcessedMediaModerationAppealResolution(
    int Version,
    Guid ResolutionId,
    Guid AppealId,
    Guid AppealRequestId,
    Guid OriginalDecisionId,
    Guid AssetId,
    long DraftRevision,
    DateTimeOffset AppealReceivedAt,
    DateTimeOffset OriginalDecisionDecidedAt,
    PrivateProcessedMediaReviewerKind ReviewerKind,
    Guid ReviewerId,
    long ReviewerAuthorizationRevision,
    PrivateProcessedMediaModerationAppealOutcome Outcome,
    PrivateProcessedMediaModerationAppealResolutionReason Reason,
    DateTimeOffset ResolvedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateProcessedMediaModerationAppealResolution)} {{ Resolution = [REDACTED], Appeal = [REDACTED], Decision = [REDACTED], Asset = [REDACTED], Reviewer = [REDACTED], Revision = {DraftRevision}, Outcome = {Outcome}, Reason = {Reason} }}";
}

/// <summary>A Pending appeal state and its optional immutable resolution.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="AppealState">The exact validated Pending appeal state.</param>
/// <param name="Resolution">The immutable appeal resolution, or null.</param>
public sealed record PrivateProcessedMediaModerationAppealResolutionState(
    int Version,
    PrivateProcessedMediaModerationAppealState AppealState,
    PrivateProcessedMediaModerationAppealResolution? Resolution)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateProcessedMediaModerationAppealResolutionState)} {{ Appeal = [REDACTED], Resolution = [REDACTED] }}";
}

internal enum PrivateProcessedMediaModerationAppealResolutionTransitionStatus
{
    Applied = 0,
    Replayed = 1,
    ReplayConflict = 2,
    AppealMissing = 3,
    ReviewerNotEligible = 4,
    ReviewerConflict = 5,
    TargetMismatch = 6,
    InvalidState = 7,
}

internal sealed record PrivateProcessedMediaModerationAppealResolutionTransitionResult(
    PrivateProcessedMediaModerationAppealResolutionTransitionStatus Status,
    PrivateProcessedMediaModerationAppealResolutionState? State);

internal static class PrivateProcessedMediaModerationAppealResolutionTransition
{
    public static PrivateProcessedMediaModerationAppealResolutionTransitionResult Resolve(
        PrivateProcessedMediaModerationAppealResolutionState state,
        PrivateProcessedMediaReviewerContext context,
        PrivateProcessedMediaModerationAppealResolution proposedResolution)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(proposedResolution);
        PrivateProcessedMediaModerationAppealResolutionContractValidator.Validate(state);
        PrivateProcessedMediaModerationDecisionContractValidator.Validate(context);
        PrivateProcessedMediaModerationAppealResolutionContractValidator.Validate(proposedResolution);

        var appeal = state.AppealState.Appeal;
        if (appeal is null)
        {
            return Result(PrivateProcessedMediaModerationAppealResolutionTransitionStatus.AppealMissing);
        }

        if (!context.IsTrusted || context.ReviewerKind != PrivateProcessedMediaReviewerKind.HumanModerator)
        {
            return Result(PrivateProcessedMediaModerationAppealResolutionTransitionStatus.ReviewerNotEligible);
        }

        var originalDecision = state.AppealState.DecisionState.Decision!;
        if (context.ReviewerId == originalDecision.ReviewerId)
        {
            return Result(PrivateProcessedMediaModerationAppealResolutionTransitionStatus.ReviewerConflict);
        }

        if (!PrivateProcessedMediaModerationAppealResolutionContractValidator.Matches(
                proposedResolution,
                context,
                appeal,
                originalDecision))
        {
            return Result(PrivateProcessedMediaModerationAppealResolutionTransitionStatus.TargetMismatch);
        }

        if (proposedResolution.ResolvedAt <= appeal.ReceivedAt)
        {
            return Result(PrivateProcessedMediaModerationAppealResolutionTransitionStatus.InvalidState);
        }

        if (state.Resolution is not null)
        {
            return state.Resolution == proposedResolution
                ? Result(PrivateProcessedMediaModerationAppealResolutionTransitionStatus.Replayed, state)
                : Result(PrivateProcessedMediaModerationAppealResolutionTransitionStatus.ReplayConflict);
        }

        var updated = state with { Resolution = proposedResolution };
        PrivateProcessedMediaModerationAppealResolutionContractValidator.Validate(updated);
        return Result(PrivateProcessedMediaModerationAppealResolutionTransitionStatus.Applied, updated);
    }

    private static PrivateProcessedMediaModerationAppealResolutionTransitionResult Result(
        PrivateProcessedMediaModerationAppealResolutionTransitionStatus status,
        PrivateProcessedMediaModerationAppealResolutionState? state = null) =>
        new(status, state);
}

/// <summary>Pure validation for trusted independent moderation-appeal resolutions.</summary>
public static class PrivateProcessedMediaModerationAppealResolutionContractValidator
{
    /// <summary>Validates an immutable server-owned appeal resolution.</summary>
    /// <param name="value">The untrusted resolution.</param>
    public static void Validate(PrivateProcessedMediaModerationAppealResolution value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.ResolutionId, nameof(value.ResolutionId));
        ValidateId(value.AppealId, nameof(value.AppealId));
        ValidateId(value.AppealRequestId, nameof(value.AppealRequestId));
        ValidateId(value.OriginalDecisionId, nameof(value.OriginalDecisionId));
        ValidateId(value.AssetId, nameof(value.AssetId));
        ValidateId(value.ReviewerId, nameof(value.ReviewerId));
        if (value.DraftRevision < 2 ||
            value.ReviewerKind != PrivateProcessedMediaReviewerKind.HumanModerator ||
            value.ReviewerAuthorizationRevision < 1 ||
            !ReasonMatchesOutcome(value.Outcome, value.Reason))
        {
            throw new ArgumentException("Appeal resolution binding or outcome is invalid.", nameof(value));
        }

        ValidateUtc(value.AppealReceivedAt, nameof(value.AppealReceivedAt));
        ValidateUtc(value.OriginalDecisionDecidedAt, nameof(value.OriginalDecisionDecidedAt));
        ValidateUtc(value.ResolvedAt, nameof(value.ResolvedAt));
    }

    /// <summary>Validates persisted resolution state against the exact Pending appeal.</summary>
    /// <param name="value">The untrusted persisted state.</param>
    public static void Validate(PrivateProcessedMediaModerationAppealResolutionState value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        PrivateProcessedMediaModerationAppealContractValidator.Validate(value.AppealState);
        if (value.Resolution is null)
        {
            return;
        }

        Validate(value.Resolution);
        var appeal = value.AppealState.Appeal;
        var originalDecision = value.AppealState.DecisionState.Decision;
        if (appeal is null || originalDecision is null ||
            value.Resolution.AppealId != appeal.AppealId ||
            value.Resolution.AppealRequestId != appeal.RequestId ||
            value.Resolution.OriginalDecisionId != originalDecision.DecisionId ||
            value.Resolution.AssetId != appeal.AssetId ||
            value.Resolution.DraftRevision != appeal.DraftRevision ||
            value.Resolution.AppealReceivedAt != appeal.ReceivedAt ||
            value.Resolution.OriginalDecisionDecidedAt != originalDecision.DecidedAt ||
            value.Resolution.ReviewerId == originalDecision.ReviewerId ||
            value.Resolution.ResolvedAt <= appeal.ReceivedAt)
        {
            throw new ArgumentException("Appeal resolution does not match its Pending appeal.", nameof(value));
        }
    }

    internal static bool Matches(
        PrivateProcessedMediaModerationAppealResolution resolution,
        PrivateProcessedMediaReviewerContext context,
        PrivateProcessedMediaModerationAppealReceipt appeal,
        PrivateProcessedMediaModerationDecision originalDecision) =>
        resolution.AppealId == appeal.AppealId &&
        resolution.AppealRequestId == appeal.RequestId &&
        resolution.OriginalDecisionId == originalDecision.DecisionId &&
        resolution.AssetId == appeal.AssetId &&
        resolution.DraftRevision == appeal.DraftRevision &&
        resolution.AppealReceivedAt == appeal.ReceivedAt &&
        resolution.OriginalDecisionDecidedAt == originalDecision.DecidedAt &&
        resolution.ReviewerKind == context.ReviewerKind &&
        resolution.ReviewerId == context.ReviewerId &&
        resolution.ReviewerAuthorizationRevision == context.AuthorizationRevision;

    private static bool ReasonMatchesOutcome(
        PrivateProcessedMediaModerationAppealOutcome outcome,
        PrivateProcessedMediaModerationAppealResolutionReason reason) =>
        outcome switch
        {
            PrivateProcessedMediaModerationAppealOutcome.Upheld =>
                reason == PrivateProcessedMediaModerationAppealResolutionReason.OriginalDecisionSupported,
            PrivateProcessedMediaModerationAppealOutcome.Overturned =>
                reason is PrivateProcessedMediaModerationAppealResolutionReason.OwnershipOrLicenseEvidenceAccepted or
                    PrivateProcessedMediaModerationAppealResolutionReason.NewPolicyContextAccepted,
            PrivateProcessedMediaModerationAppealOutcome.NeedsMoreInformation =>
                reason is PrivateProcessedMediaModerationAppealResolutionReason.OwnershipEvidenceRequired or
                    PrivateProcessedMediaModerationAppealResolutionReason.LicenseEvidenceRequired,
            _ => false,
        };

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported appeal-resolution version.");
        }
    }

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An opaque ID cannot be empty.", parameterName);
        }
    }

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be UTC.", parameterName);
        }
    }
}
