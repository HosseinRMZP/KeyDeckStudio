using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity;

/// <summary>Owner-safe bounded next actions after a private media review.</summary>
public enum PrivateProcessedMediaModerationOwnerNextAction
{
    /// <summary>No valid next action.</summary>
    None = 0,
    /// <summary>The review is approved but no publication has occurred.</summary>
    ApprovedNoAutomaticAction = 1,
    /// <summary>Update source or license declarations, then resubmit.</summary>
    UpdateSourceOrLicenseAndResubmit = 2,
    /// <summary>Replace the unsafe media, then resubmit.</summary>
    ReplaceMediaAndResubmit = 3,
    /// <summary>Edit or replace the media, then resubmit.</summary>
    EditOrReplaceAndResubmit = 4,
}

/// <summary>An allowlisted moderation result safe for the exact asset owner.</summary>
/// <param name="Version">The projection version.</param>
/// <param name="AssetId">The owner's opaque media asset ID.</param>
/// <param name="DraftRevision">The exact reviewed draft revision.</param>
/// <param name="Outcome">The Approved or Rejected result.</param>
/// <param name="ReasonCode">The owner-safe actionable reason code.</param>
/// <param name="NextAction">The bounded owner next-action classification.</param>
/// <param name="DecidedAt">The UTC decision time.</param>
public sealed record PrivateProcessedMediaModerationOwnerProjection(
    int Version,
    Guid AssetId,
    long DraftRevision,
    MediaModerationStatus Outcome,
    PrivateProcessedMediaModerationReasonCode ReasonCode,
    PrivateProcessedMediaModerationOwnerNextAction NextAction,
    DateTimeOffset DecidedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateProcessedMediaModerationOwnerProjection)} {{ Asset = [REDACTED], Revision = {DraftRevision}, Outcome = {Outcome}, Reason = {ReasonCode}, NextAction = {NextAction} }}";
}

internal enum PrivateProcessedMediaModerationOwnerReadStopReason
{
    None = 0,
    DecisionMissing = 1,
    NotOwner = 2,
}

internal sealed record PrivateProcessedMediaModerationOwnerReadDecision(
    bool Allowed,
    Guid? DecisionId,
    Guid? AssetId,
    long DraftRevision,
    MediaModerationStatus Outcome,
    PrivateProcessedMediaModerationReasonCode ReasonCode,
    DateTimeOffset? DecidedAt,
    PrivateProcessedMediaModerationOwnerReadStopReason StopReason)
{
    public override string ToString() =>
        $"{nameof(PrivateProcessedMediaModerationOwnerReadDecision)} {{ Allowed = {Allowed}, Decision = [REDACTED], Asset = [REDACTED], Revision = {DraftRevision}, StopReason = {StopReason} }}";
}

internal static class PrivateProcessedMediaModerationOwnerProjectionPolicy
{
    public static PrivateProcessedMediaModerationOwnerReadDecision Evaluate(
        PrivateProcessedMediaModerationDecisionState state,
        PrivateProcessedMediaMetadataOwnerContext context)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        PrivateProcessedMediaModerationDecisionContractValidator.Validate(state);
        PrivateProcessedMediaEditableMetadataContractValidator.Validate(context);

        var decision = state.Decision;
        if (decision is null)
        {
            var draft = state.IntakeState.MetadataState.DraftState.Draft;
            return Deny(
                draft?.AssetId,
                draft?.Revision ?? 0,
                PrivateProcessedMediaModerationOwnerReadStopReason.DecisionMissing);
        }

        var receipt = state.IntakeState.Receipt!;
        if (context.CallerKind != CreatorProfileViewerKind.Authenticated ||
            context.AuthenticatedAccountId != receipt.UserAccountId)
        {
            return Deny(
                decision.AssetId,
                decision.DraftRevision,
                PrivateProcessedMediaModerationOwnerReadStopReason.NotOwner);
        }

        return new(
            Allowed: true,
            decision.DecisionId,
            decision.AssetId,
            decision.DraftRevision,
            decision.Outcome,
            decision.ReasonCode,
            decision.DecidedAt,
            PrivateProcessedMediaModerationOwnerReadStopReason.None);
    }

    public static PrivateProcessedMediaModerationOwnerProjection CreateProjection(
        PrivateProcessedMediaModerationOwnerReadDecision readDecision,
        PrivateProcessedMediaModerationDecisionState state)
    {
        ArgumentNullException.ThrowIfNull(readDecision);
        ArgumentNullException.ThrowIfNull(state);
        PrivateProcessedMediaModerationDecisionContractValidator.Validate(state);
        var decision = state.Decision;
        if (!readDecision.Allowed || decision is null ||
            readDecision.DecisionId != decision.DecisionId ||
            readDecision.AssetId != decision.AssetId ||
            readDecision.DraftRevision != decision.DraftRevision ||
            readDecision.Outcome != decision.Outcome ||
            readDecision.ReasonCode != decision.ReasonCode ||
            readDecision.DecidedAt != decision.DecidedAt)
        {
            throw new InvalidOperationException("The owner read decision cannot project this moderation result.");
        }

        var projection = new PrivateProcessedMediaModerationOwnerProjection(
            IdentityContractValidator.CurrentVersion,
            decision.AssetId,
            decision.DraftRevision,
            decision.Outcome,
            decision.ReasonCode,
            NextAction(decision.Outcome, decision.ReasonCode),
            decision.DecidedAt);
        PrivateProcessedMediaModerationOwnerProjectionContractValidator.Validate(projection);
        return projection;
    }

    private static PrivateProcessedMediaModerationOwnerReadDecision Deny(
        Guid? assetId,
        long draftRevision,
        PrivateProcessedMediaModerationOwnerReadStopReason stopReason) =>
        new(
            false,
            null,
            assetId,
            draftRevision,
            MediaModerationStatus.Pending,
            PrivateProcessedMediaModerationReasonCode.None,
            null,
            stopReason);

    private static PrivateProcessedMediaModerationOwnerNextAction NextAction(
        MediaModerationStatus outcome,
        PrivateProcessedMediaModerationReasonCode reasonCode) =>
        (outcome, reasonCode) switch
        {
            (MediaModerationStatus.Approved, PrivateProcessedMediaModerationReasonCode.PolicyCompliant) =>
                PrivateProcessedMediaModerationOwnerNextAction.ApprovedNoAutomaticAction,
            (MediaModerationStatus.Rejected, PrivateProcessedMediaModerationReasonCode.CopyrightOrLicense) =>
                PrivateProcessedMediaModerationOwnerNextAction.UpdateSourceOrLicenseAndResubmit,
            (MediaModerationStatus.Rejected, PrivateProcessedMediaModerationReasonCode.MalwareOrUnsafe) =>
                PrivateProcessedMediaModerationOwnerNextAction.ReplaceMediaAndResubmit,
            (MediaModerationStatus.Rejected, _) =>
                PrivateProcessedMediaModerationOwnerNextAction.EditOrReplaceAndResubmit,
            _ => PrivateProcessedMediaModerationOwnerNextAction.None,
        };
}

/// <summary>Pure validation for the allowlisted owner moderation projection.</summary>
public static class PrivateProcessedMediaModerationOwnerProjectionContractValidator
{
    /// <summary>Validates one owner-safe projection.</summary>
    /// <param name="value">The untrusted projection.</param>
    public static void Validate(PrivateProcessedMediaModerationOwnerProjection value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value), value.Version, "Unsupported moderation-owner-projection version.");
        }

        if (value.AssetId == Guid.Empty || value.DraftRevision < 2 ||
            value.DecidedAt.Offset != TimeSpan.Zero ||
            !ProjectionCombinationIsValid(value.Outcome, value.ReasonCode, value.NextAction))
        {
            throw new ArgumentException("Owner moderation projection is invalid.", nameof(value));
        }
    }

    private static bool ProjectionCombinationIsValid(
        MediaModerationStatus outcome,
        PrivateProcessedMediaModerationReasonCode reasonCode,
        PrivateProcessedMediaModerationOwnerNextAction nextAction) =>
        (outcome, reasonCode, nextAction) switch
        {
            (MediaModerationStatus.Approved,
                PrivateProcessedMediaModerationReasonCode.PolicyCompliant,
                PrivateProcessedMediaModerationOwnerNextAction.ApprovedNoAutomaticAction) => true,
            (MediaModerationStatus.Rejected,
                PrivateProcessedMediaModerationReasonCode.CopyrightOrLicense,
                PrivateProcessedMediaModerationOwnerNextAction.UpdateSourceOrLicenseAndResubmit) => true,
            (MediaModerationStatus.Rejected,
                PrivateProcessedMediaModerationReasonCode.MalwareOrUnsafe,
                PrivateProcessedMediaModerationOwnerNextAction.ReplaceMediaAndResubmit) => true,
            (MediaModerationStatus.Rejected,
                PrivateProcessedMediaModerationReasonCode.PrivacyOrImpersonation or
                    PrivateProcessedMediaModerationReasonCode.HarassmentOrHate or
                    PrivateProcessedMediaModerationReasonCode.SpamOrDeception or
                    PrivateProcessedMediaModerationReasonCode.UnsupportedContent,
                PrivateProcessedMediaModerationOwnerNextAction.EditOrReplaceAndResubmit) => true,
            _ => false,
        };
}
