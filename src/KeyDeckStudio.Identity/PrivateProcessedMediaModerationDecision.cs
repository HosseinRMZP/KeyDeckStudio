using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity;

/// <summary>Trusted moderation reviewer types.</summary>
public enum PrivateProcessedMediaReviewerKind
{
    /// <summary>No trusted reviewer.</summary>
    None = 0,
    /// <summary>An authorized human moderator.</summary>
    HumanModerator = 1,
    /// <summary>An authorized internal policy service.</summary>
    InternalPolicyService = 2,
}

/// <summary>Allowlisted moderation decision reason codes.</summary>
public enum PrivateProcessedMediaModerationReasonCode
{
    /// <summary>No reason was supplied.</summary>
    None = 0,
    /// <summary>The submitted snapshot complies with current policy.</summary>
    PolicyCompliant = 1,
    /// <summary>Copyright, ownership or licensing requirements failed.</summary>
    CopyrightOrLicense = 2,
    /// <summary>Malware, unsafe media or harmful technical content was found.</summary>
    MalwareOrUnsafe = 3,
    /// <summary>Privacy or impersonation policy failed.</summary>
    PrivacyOrImpersonation = 4,
    /// <summary>Harassment, hate or abusive-content policy failed.</summary>
    HarassmentOrHate = 5,
    /// <summary>Spam, deception or manipulation policy failed.</summary>
    SpamOrDeception = 6,
    /// <summary>The content is outside the supported policy or media scope.</summary>
    UnsupportedContent = 7,
}

/// <summary>A server-established reviewer authorization context.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="IsTrusted">Whether upstream server authorization succeeded.</param>
/// <param name="ReviewerKind">The allowlisted reviewer type.</param>
/// <param name="ReviewerId">The opaque private reviewer ID, or null.</param>
/// <param name="AuthorizationRevision">The exact reviewer authorization revision.</param>
public sealed record PrivateProcessedMediaReviewerContext(
    int Version,
    bool IsTrusted,
    PrivateProcessedMediaReviewerKind ReviewerKind,
    Guid? ReviewerId,
    long AuthorizationRevision)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateProcessedMediaReviewerContext)} {{ Trusted = {IsTrusted}, Kind = {ReviewerKind}, Reviewer = [REDACTED], AuthorizationRevision = {AuthorizationRevision} }}";
}

/// <summary>An immutable server-owned moderation review decision.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="DecisionId">The opaque server-generated decision ID.</param>
/// <param name="IntakeId">The exact intake receipt ID.</param>
/// <param name="IntakeRequestId">The exact intake idempotency request ID.</param>
/// <param name="AssetId">The exact private asset ID.</param>
/// <param name="DraftRevision">The exact submitted draft revision.</param>
/// <param name="IntakeReceivedAt">The exact intake receipt time.</param>
/// <param name="ReviewerKind">The trusted reviewer type.</param>
/// <param name="ReviewerId">The opaque private reviewer ID.</param>
/// <param name="ReviewerAuthorizationRevision">The exact reviewer authorization revision.</param>
/// <param name="Outcome">The allowlisted Approved or Rejected review result.</param>
/// <param name="ReasonCode">The bounded reason code compatible with the outcome.</param>
/// <param name="DecidedAt">The UTC server decision time.</param>
public sealed record PrivateProcessedMediaModerationDecision(
    int Version,
    Guid DecisionId,
    Guid IntakeId,
    Guid IntakeRequestId,
    Guid AssetId,
    long DraftRevision,
    DateTimeOffset IntakeReceivedAt,
    PrivateProcessedMediaReviewerKind ReviewerKind,
    Guid ReviewerId,
    long ReviewerAuthorizationRevision,
    MediaModerationStatus Outcome,
    PrivateProcessedMediaModerationReasonCode ReasonCode,
    DateTimeOffset DecidedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateProcessedMediaModerationDecision)} {{ Decision = [REDACTED], Intake = [REDACTED], Asset = [REDACTED], Reviewer = [REDACTED], Outcome = {Outcome}, Reason = {ReasonCode}, Revision = {DraftRevision} }}";
}

/// <summary>A moderation intake state and its optional immutable review decision.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="IntakeState">The exact validated private intake state.</param>
/// <param name="Decision">The immutable review decision, or null.</param>
public sealed record PrivateProcessedMediaModerationDecisionState(
    int Version,
    PrivateProcessedMediaModerationIntakeState IntakeState,
    PrivateProcessedMediaModerationDecision? Decision)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateProcessedMediaModerationDecisionState)} {{ Intake = [REDACTED], Decision = [REDACTED] }}";
}

internal enum PrivateProcessedMediaModerationDecisionTransitionStatus
{
    Applied = 0,
    Replayed = 1,
    ReplayConflict = 2,
    IntakeMissing = 3,
    UntrustedReviewer = 4,
    TargetMismatch = 5,
    InvalidState = 6,
}

internal sealed record PrivateProcessedMediaModerationDecisionTransitionResult(
    PrivateProcessedMediaModerationDecisionTransitionStatus Status,
    PrivateProcessedMediaModerationDecisionState? State);

internal static class PrivateProcessedMediaModerationDecisionTransition
{
    public static PrivateProcessedMediaModerationDecisionTransitionResult Decide(
        PrivateProcessedMediaModerationDecisionState state,
        PrivateProcessedMediaReviewerContext context,
        PrivateProcessedMediaModerationDecision proposedDecision)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(proposedDecision);
        PrivateProcessedMediaModerationDecisionContractValidator.Validate(state);
        PrivateProcessedMediaModerationDecisionContractValidator.Validate(context);
        PrivateProcessedMediaModerationDecisionContractValidator.Validate(proposedDecision);

        var receipt = state.IntakeState.Receipt;
        if (receipt is null)
        {
            return Result(PrivateProcessedMediaModerationDecisionTransitionStatus.IntakeMissing);
        }

        if (!context.IsTrusted)
        {
            return Result(PrivateProcessedMediaModerationDecisionTransitionStatus.UntrustedReviewer);
        }

        if (!PrivateProcessedMediaModerationDecisionContractValidator.Matches(
                proposedDecision,
                context,
                receipt))
        {
            return Result(PrivateProcessedMediaModerationDecisionTransitionStatus.TargetMismatch);
        }

        if (proposedDecision.DecidedAt <= receipt.ReceivedAt)
        {
            return Result(PrivateProcessedMediaModerationDecisionTransitionStatus.InvalidState);
        }

        if (state.Decision is not null)
        {
            return state.Decision == proposedDecision
                ? Result(PrivateProcessedMediaModerationDecisionTransitionStatus.Replayed, state)
                : Result(PrivateProcessedMediaModerationDecisionTransitionStatus.ReplayConflict);
        }

        var updated = state with { Decision = proposedDecision };
        PrivateProcessedMediaModerationDecisionContractValidator.Validate(updated);
        return Result(PrivateProcessedMediaModerationDecisionTransitionStatus.Applied, updated);
    }

    private static PrivateProcessedMediaModerationDecisionTransitionResult Result(
        PrivateProcessedMediaModerationDecisionTransitionStatus status,
        PrivateProcessedMediaModerationDecisionState? state = null) =>
        new(status, state);
}

/// <summary>Pure validation for trusted private-media moderation decisions.</summary>
public static class PrivateProcessedMediaModerationDecisionContractValidator
{
    /// <summary>Validates a server-established reviewer context.</summary>
    /// <param name="value">The untrusted context.</param>
    public static void Validate(PrivateProcessedMediaReviewerContext value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        var validTrusted = value.IsTrusted &&
            value.ReviewerKind is PrivateProcessedMediaReviewerKind.HumanModerator or
                PrivateProcessedMediaReviewerKind.InternalPolicyService &&
            value.ReviewerId.HasValue && value.ReviewerId.Value != Guid.Empty &&
            value.AuthorizationRevision >= 1;
        var validUntrusted = !value.IsTrusted &&
            value.ReviewerKind == PrivateProcessedMediaReviewerKind.None &&
            value.ReviewerId is null && value.AuthorizationRevision == 0;
        if (!validTrusted && !validUntrusted)
        {
            throw new ArgumentException("Reviewer trust context is inconsistent.", nameof(value));
        }
    }

    /// <summary>Validates an immutable server-owned moderation decision.</summary>
    /// <param name="value">The untrusted decision.</param>
    public static void Validate(PrivateProcessedMediaModerationDecision value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.DecisionId, nameof(value.DecisionId));
        ValidateId(value.IntakeId, nameof(value.IntakeId));
        ValidateId(value.IntakeRequestId, nameof(value.IntakeRequestId));
        ValidateId(value.AssetId, nameof(value.AssetId));
        ValidateId(value.ReviewerId, nameof(value.ReviewerId));
        if (value.DraftRevision < 2 || value.ReviewerAuthorizationRevision < 1 ||
            value.ReviewerKind is not (PrivateProcessedMediaReviewerKind.HumanModerator or
                PrivateProcessedMediaReviewerKind.InternalPolicyService) ||
            !ReasonMatchesOutcome(value.Outcome, value.ReasonCode))
        {
            throw new ArgumentException("Moderation decision binding or outcome is invalid.", nameof(value));
        }

        ValidateUtc(value.IntakeReceivedAt, nameof(value.IntakeReceivedAt));
        ValidateUtc(value.DecidedAt, nameof(value.DecidedAt));
    }

    /// <summary>Validates persisted decision state against its exact intake receipt.</summary>
    /// <param name="value">The untrusted persisted state.</param>
    public static void Validate(PrivateProcessedMediaModerationDecisionState value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        PrivateProcessedMediaModerationIntakeContractValidator.Validate(value.IntakeState);
        if (value.Decision is null)
        {
            return;
        }

        Validate(value.Decision);
        var receipt = value.IntakeState.Receipt;
        if (receipt is null || value.Decision.IntakeId != receipt.IntakeId ||
            value.Decision.IntakeRequestId != receipt.RequestId ||
            value.Decision.AssetId != receipt.AssetId ||
            value.Decision.DraftRevision != receipt.DraftRevision ||
            value.Decision.IntakeReceivedAt != receipt.ReceivedAt ||
            value.Decision.DecidedAt <= receipt.ReceivedAt)
        {
            throw new ArgumentException("Moderation decision does not match its intake receipt.", nameof(value));
        }
    }

    internal static bool Matches(
        PrivateProcessedMediaModerationDecision decision,
        PrivateProcessedMediaReviewerContext context,
        PrivateProcessedMediaModerationIntakeReceipt receipt) =>
        decision.IntakeId == receipt.IntakeId &&
        decision.IntakeRequestId == receipt.RequestId &&
        decision.AssetId == receipt.AssetId &&
        decision.DraftRevision == receipt.DraftRevision &&
        decision.IntakeReceivedAt == receipt.ReceivedAt &&
        decision.ReviewerKind == context.ReviewerKind &&
        decision.ReviewerId == context.ReviewerId &&
        decision.ReviewerAuthorizationRevision == context.AuthorizationRevision;

    private static bool ReasonMatchesOutcome(
        MediaModerationStatus outcome,
        PrivateProcessedMediaModerationReasonCode reasonCode) =>
        outcome switch
        {
            MediaModerationStatus.Approved =>
                reasonCode == PrivateProcessedMediaModerationReasonCode.PolicyCompliant,
            MediaModerationStatus.Rejected =>
                reasonCode is PrivateProcessedMediaModerationReasonCode.CopyrightOrLicense or
                    PrivateProcessedMediaModerationReasonCode.MalwareOrUnsafe or
                    PrivateProcessedMediaModerationReasonCode.PrivacyOrImpersonation or
                    PrivateProcessedMediaModerationReasonCode.HarassmentOrHate or
                    PrivateProcessedMediaModerationReasonCode.SpamOrDeception or
                    PrivateProcessedMediaModerationReasonCode.UnsupportedContent,
            _ => false,
        };

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported moderation-decision version.");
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
