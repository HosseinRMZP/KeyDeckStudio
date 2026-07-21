namespace KeyDeckStudio.Identity;

/// <summary>Owner-safe bounded next actions after an appeal resolution.</summary>
public enum PrivateProcessedMediaModerationAppealOwnerNextAction
{
    /// <summary>No valid next action.</summary>
    None = 0,
    /// <summary>The original decision remains and no automatic action occurred.</summary>
    OriginalDecisionRemainsNoAutomaticAction = 1,
    /// <summary>The appeal was overturned but requires a separate moderation action.</summary>
    OverturnedAwaitingSeparateModerationAction = 2,
    /// <summary>Provide additional ownership evidence through a future reviewed flow.</summary>
    ProvideOwnershipEvidence = 3,
    /// <summary>Provide additional license evidence through a future reviewed flow.</summary>
    ProvideLicenseEvidence = 4,
}

/// <summary>An allowlisted appeal result safe for the exact asset owner.</summary>
/// <param name="Version">The projection version.</param>
/// <param name="AssetId">The owner's opaque private asset ID.</param>
/// <param name="DraftRevision">The exact appealed draft revision.</param>
/// <param name="Outcome">The Upheld, Overturned or NeedsMoreInformation outcome.</param>
/// <param name="Reason">The owner-safe bounded resolution reason.</param>
/// <param name="NextAction">The bounded owner next-action classification.</param>
/// <param name="ResolvedAt">The UTC resolution time.</param>
public sealed record PrivateProcessedMediaModerationAppealOwnerProjection(
    int Version,
    Guid AssetId,
    long DraftRevision,
    PrivateProcessedMediaModerationAppealOutcome Outcome,
    PrivateProcessedMediaModerationAppealResolutionReason Reason,
    PrivateProcessedMediaModerationAppealOwnerNextAction NextAction,
    DateTimeOffset ResolvedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateProcessedMediaModerationAppealOwnerProjection)} {{ Asset = [REDACTED], Revision = {DraftRevision}, Outcome = {Outcome}, Reason = {Reason}, NextAction = {NextAction} }}";
}

internal enum PrivateProcessedMediaModerationAppealOwnerReadStopReason
{
    None = 0,
    ResolutionMissing = 1,
    NotOwner = 2,
}

internal sealed record PrivateProcessedMediaModerationAppealOwnerReadDecision(
    bool Allowed,
    Guid? ResolutionId,
    Guid? AssetId,
    long DraftRevision,
    PrivateProcessedMediaModerationAppealOutcome Outcome,
    PrivateProcessedMediaModerationAppealResolutionReason Reason,
    DateTimeOffset? ResolvedAt,
    PrivateProcessedMediaModerationAppealOwnerReadStopReason StopReason)
{
    public override string ToString() =>
        $"{nameof(PrivateProcessedMediaModerationAppealOwnerReadDecision)} {{ Allowed = {Allowed}, Resolution = [REDACTED], Asset = [REDACTED], Revision = {DraftRevision}, StopReason = {StopReason} }}";
}

internal static class PrivateProcessedMediaModerationAppealOwnerProjectionPolicy
{
    public static PrivateProcessedMediaModerationAppealOwnerReadDecision Evaluate(
        PrivateProcessedMediaModerationAppealResolutionState state,
        PrivateProcessedMediaMetadataOwnerContext context)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        PrivateProcessedMediaModerationAppealResolutionContractValidator.Validate(state);
        PrivateProcessedMediaEditableMetadataContractValidator.Validate(context);

        var resolution = state.Resolution;
        if (resolution is null)
        {
            var appeal = state.AppealState.Appeal;
            return Deny(
                appeal?.AssetId,
                appeal?.DraftRevision ?? 0,
                PrivateProcessedMediaModerationAppealOwnerReadStopReason.ResolutionMissing);
        }

        var ownerId = state.AppealState.Appeal!.UserAccountId;
        if (context.CallerKind != CreatorProfileViewerKind.Authenticated ||
            context.AuthenticatedAccountId != ownerId)
        {
            return Deny(
                resolution.AssetId,
                resolution.DraftRevision,
                PrivateProcessedMediaModerationAppealOwnerReadStopReason.NotOwner);
        }

        return new(
            Allowed: true,
            resolution.ResolutionId,
            resolution.AssetId,
            resolution.DraftRevision,
            resolution.Outcome,
            resolution.Reason,
            resolution.ResolvedAt,
            PrivateProcessedMediaModerationAppealOwnerReadStopReason.None);
    }

    public static PrivateProcessedMediaModerationAppealOwnerProjection CreateProjection(
        PrivateProcessedMediaModerationAppealOwnerReadDecision readDecision,
        PrivateProcessedMediaModerationAppealResolutionState state)
    {
        ArgumentNullException.ThrowIfNull(readDecision);
        ArgumentNullException.ThrowIfNull(state);
        PrivateProcessedMediaModerationAppealResolutionContractValidator.Validate(state);
        var resolution = state.Resolution;
        if (!readDecision.Allowed || resolution is null ||
            readDecision.ResolutionId != resolution.ResolutionId ||
            readDecision.AssetId != resolution.AssetId ||
            readDecision.DraftRevision != resolution.DraftRevision ||
            readDecision.Outcome != resolution.Outcome ||
            readDecision.Reason != resolution.Reason ||
            readDecision.ResolvedAt != resolution.ResolvedAt)
        {
            throw new InvalidOperationException("The owner read decision cannot project this appeal result.");
        }

        var projection = new PrivateProcessedMediaModerationAppealOwnerProjection(
            IdentityContractValidator.CurrentVersion,
            resolution.AssetId,
            resolution.DraftRevision,
            resolution.Outcome,
            resolution.Reason,
            NextAction(resolution.Outcome, resolution.Reason),
            resolution.ResolvedAt);
        PrivateProcessedMediaModerationAppealOwnerProjectionContractValidator.Validate(projection);
        return projection;
    }

    private static PrivateProcessedMediaModerationAppealOwnerReadDecision Deny(
        Guid? assetId,
        long draftRevision,
        PrivateProcessedMediaModerationAppealOwnerReadStopReason stopReason) =>
        new(
            false,
            null,
            assetId,
            draftRevision,
            PrivateProcessedMediaModerationAppealOutcome.None,
            PrivateProcessedMediaModerationAppealResolutionReason.None,
            null,
            stopReason);

    private static PrivateProcessedMediaModerationAppealOwnerNextAction NextAction(
        PrivateProcessedMediaModerationAppealOutcome outcome,
        PrivateProcessedMediaModerationAppealResolutionReason reason) =>
        (outcome, reason) switch
        {
            (PrivateProcessedMediaModerationAppealOutcome.Upheld,
                PrivateProcessedMediaModerationAppealResolutionReason.OriginalDecisionSupported) =>
                PrivateProcessedMediaModerationAppealOwnerNextAction.OriginalDecisionRemainsNoAutomaticAction,
            (PrivateProcessedMediaModerationAppealOutcome.Overturned, _) =>
                PrivateProcessedMediaModerationAppealOwnerNextAction.OverturnedAwaitingSeparateModerationAction,
            (PrivateProcessedMediaModerationAppealOutcome.NeedsMoreInformation,
                PrivateProcessedMediaModerationAppealResolutionReason.OwnershipEvidenceRequired) =>
                PrivateProcessedMediaModerationAppealOwnerNextAction.ProvideOwnershipEvidence,
            (PrivateProcessedMediaModerationAppealOutcome.NeedsMoreInformation,
                PrivateProcessedMediaModerationAppealResolutionReason.LicenseEvidenceRequired) =>
                PrivateProcessedMediaModerationAppealOwnerNextAction.ProvideLicenseEvidence,
            _ => PrivateProcessedMediaModerationAppealOwnerNextAction.None,
        };
}

/// <summary>Pure validation for the allowlisted owner-safe appeal projection.</summary>
public static class PrivateProcessedMediaModerationAppealOwnerProjectionContractValidator
{
    /// <summary>Validates one owner-safe appeal-result projection.</summary>
    /// <param name="value">The untrusted projection.</param>
    public static void Validate(PrivateProcessedMediaModerationAppealOwnerProjection value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value), value.Version, "Unsupported appeal-owner-projection version.");
        }

        if (value.AssetId == Guid.Empty || value.DraftRevision < 2 ||
            value.ResolvedAt.Offset != TimeSpan.Zero ||
            !ProjectionCombinationIsValid(value.Outcome, value.Reason, value.NextAction))
        {
            throw new ArgumentException("Owner appeal projection is invalid.", nameof(value));
        }
    }

    private static bool ProjectionCombinationIsValid(
        PrivateProcessedMediaModerationAppealOutcome outcome,
        PrivateProcessedMediaModerationAppealResolutionReason reason,
        PrivateProcessedMediaModerationAppealOwnerNextAction nextAction) =>
        (outcome, reason, nextAction) switch
        {
            (PrivateProcessedMediaModerationAppealOutcome.Upheld,
                PrivateProcessedMediaModerationAppealResolutionReason.OriginalDecisionSupported,
                PrivateProcessedMediaModerationAppealOwnerNextAction.OriginalDecisionRemainsNoAutomaticAction) => true,
            (PrivateProcessedMediaModerationAppealOutcome.Overturned,
                PrivateProcessedMediaModerationAppealResolutionReason.OwnershipOrLicenseEvidenceAccepted or
                    PrivateProcessedMediaModerationAppealResolutionReason.NewPolicyContextAccepted,
                PrivateProcessedMediaModerationAppealOwnerNextAction.OverturnedAwaitingSeparateModerationAction) => true,
            (PrivateProcessedMediaModerationAppealOutcome.NeedsMoreInformation,
                PrivateProcessedMediaModerationAppealResolutionReason.OwnershipEvidenceRequired,
                PrivateProcessedMediaModerationAppealOwnerNextAction.ProvideOwnershipEvidence) => true,
            (PrivateProcessedMediaModerationAppealOutcome.NeedsMoreInformation,
                PrivateProcessedMediaModerationAppealResolutionReason.LicenseEvidenceRequired,
                PrivateProcessedMediaModerationAppealOwnerNextAction.ProvideLicenseEvidence) => true,
            _ => false,
        };
}
