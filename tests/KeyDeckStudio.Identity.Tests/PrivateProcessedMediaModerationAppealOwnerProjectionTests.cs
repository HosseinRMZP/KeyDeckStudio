using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed partial class PrivateProcessedMediaAssetDraftTests
{
    [Theory]
    [InlineData(
        PrivateProcessedMediaModerationAppealOutcome.Upheld,
        PrivateProcessedMediaModerationAppealResolutionReason.OriginalDecisionSupported,
        PrivateProcessedMediaModerationAppealOwnerNextAction.OriginalDecisionRemainsNoAutomaticAction)]
    [InlineData(
        PrivateProcessedMediaModerationAppealOutcome.Overturned,
        PrivateProcessedMediaModerationAppealResolutionReason.OwnershipOrLicenseEvidenceAccepted,
        PrivateProcessedMediaModerationAppealOwnerNextAction.OverturnedAwaitingSeparateModerationAction)]
    [InlineData(
        PrivateProcessedMediaModerationAppealOutcome.Overturned,
        PrivateProcessedMediaModerationAppealResolutionReason.NewPolicyContextAccepted,
        PrivateProcessedMediaModerationAppealOwnerNextAction.OverturnedAwaitingSeparateModerationAction)]
    [InlineData(
        PrivateProcessedMediaModerationAppealOutcome.NeedsMoreInformation,
        PrivateProcessedMediaModerationAppealResolutionReason.OwnershipEvidenceRequired,
        PrivateProcessedMediaModerationAppealOwnerNextAction.ProvideOwnershipEvidence)]
    [InlineData(
        PrivateProcessedMediaModerationAppealOutcome.NeedsMoreInformation,
        PrivateProcessedMediaModerationAppealResolutionReason.LicenseEvidenceRequired,
        PrivateProcessedMediaModerationAppealOwnerNextAction.ProvideLicenseEvidence)]
    public void ExactOwnerReceivesSafeAppealResultAndNextAction(
        PrivateProcessedMediaModerationAppealOutcome outcome,
        PrivateProcessedMediaModerationAppealResolutionReason reason,
        PrivateProcessedMediaModerationAppealOwnerNextAction expectedAction)
    {
        var state = ResolvedAppealProjectionState(out _, outcome, reason);
        var draft = state.AppealState.DecisionState.IntakeState.MetadataState.DraftState.Draft!;
        var read = PrivateProcessedMediaModerationAppealOwnerProjectionPolicy.Evaluate(state, Owner(draft));

        var projection = PrivateProcessedMediaModerationAppealOwnerProjectionPolicy.CreateProjection(read, state);

        Assert.True(read.Allowed);
        Assert.Equal(outcome, projection.Outcome);
        Assert.Equal(reason, projection.Reason);
        Assert.Equal(expectedAction, projection.NextAction);
        Assert.Equal(MediaModerationStatus.Rejected, state.AppealState.DecisionState.Decision!.Outcome);
        Assert.Equal(ContentVisibility.Private, draft.Visibility);
        Assert.Equal(MediaModerationStatus.Pending, draft.ModerationStatus);
    }

    [Fact]
    public void AnonymousAndNonOwnerAppealResultReadsFailClosed()
    {
        var state = ResolvedAppealProjectionState(out _);
        var anonymous = new PrivateProcessedMediaMetadataOwnerContext(1, CreatorProfileViewerKind.Anonymous, null);
        var other = new PrivateProcessedMediaMetadataOwnerContext(
            1, CreatorProfileViewerKind.Authenticated, Guid.NewGuid());

        var anonymousRead = PrivateProcessedMediaModerationAppealOwnerProjectionPolicy.Evaluate(state, anonymous);
        var otherRead = PrivateProcessedMediaModerationAppealOwnerProjectionPolicy.Evaluate(state, other);

        Assert.False(anonymousRead.Allowed);
        Assert.Equal(PrivateProcessedMediaModerationAppealOwnerReadStopReason.NotOwner, anonymousRead.StopReason);
        Assert.False(otherRead.Allowed);
        Assert.Equal(PrivateProcessedMediaModerationAppealOwnerReadStopReason.NotOwner, otherRead.StopReason);
    }

    [Fact]
    public void MissingAppealResolutionCannotBeProjected()
    {
        var state = PendingResolutionState();
        var draft = state.AppealState.DecisionState.IntakeState.MetadataState.DraftState.Draft!;

        var read = PrivateProcessedMediaModerationAppealOwnerProjectionPolicy.Evaluate(state, Owner(draft));

        Assert.False(read.Allowed);
        Assert.Equal(PrivateProcessedMediaModerationAppealOwnerReadStopReason.ResolutionMissing, read.StopReason);
        Assert.Throws<InvalidOperationException>(() =>
            PrivateProcessedMediaModerationAppealOwnerProjectionPolicy.CreateProjection(read, state));
    }

    [Fact]
    public void StaleOrMismatchedAppealReadAuthorizationCannotProject()
    {
        var state = ResolvedAppealProjectionState(out _);
        var draft = state.AppealState.DecisionState.IntakeState.MetadataState.DraftState.Draft!;
        var read = PrivateProcessedMediaModerationAppealOwnerProjectionPolicy.Evaluate(state, Owner(draft));

        Assert.Throws<InvalidOperationException>(() =>
            PrivateProcessedMediaModerationAppealOwnerProjectionPolicy.CreateProjection(
                read with { ResolutionId = Guid.NewGuid() }, state));
        Assert.Throws<InvalidOperationException>(() =>
            PrivateProcessedMediaModerationAppealOwnerProjectionPolicy.CreateProjection(
                read with { DraftRevision = read.DraftRevision + 1 }, state));
        Assert.Throws<InvalidOperationException>(() =>
            PrivateProcessedMediaModerationAppealOwnerProjectionPolicy.CreateProjection(
                read with { Outcome = PrivateProcessedMediaModerationAppealOutcome.Overturned }, state));
    }

    [Fact]
    public void AppealProjectionExcludesInternalSensitiveAndDeliveryFacts()
    {
        var propertyNames = typeof(PrivateProcessedMediaModerationAppealOwnerProjection)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();
        var forbidden = new[]
        {
            "Reviewer", "Authorization", "ResolutionId", "AppealId", "Request", "Decision",
            "Statement", "Output", "Metadata", "Url", "Path", "Credential", "Visibility",
            "Published", "Delivery",
        };

        Assert.DoesNotContain(propertyNames, name =>
            forbidden.Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void InvalidAppealProjectionCombinationIsRejected()
    {
        var state = ResolvedAppealProjectionState(out _);
        var draft = state.AppealState.DecisionState.IntakeState.MetadataState.DraftState.Draft!;
        var read = PrivateProcessedMediaModerationAppealOwnerProjectionPolicy.Evaluate(state, Owner(draft));
        var projection = PrivateProcessedMediaModerationAppealOwnerProjectionPolicy.CreateProjection(read, state);

        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaModerationAppealOwnerProjectionContractValidator.Validate(
                projection with
                {
                    NextAction = PrivateProcessedMediaModerationAppealOwnerNextAction.ProvideLicenseEvidence,
                }));
    }

    [Fact]
    public void AppealReadAndProjectionDiagnosticsRedactInternalIds()
    {
        var state = ResolvedAppealProjectionState(out _);
        var draft = state.AppealState.DecisionState.IntakeState.MetadataState.DraftState.Draft!;
        var read = PrivateProcessedMediaModerationAppealOwnerProjectionPolicy.Evaluate(state, Owner(draft));
        var projection = PrivateProcessedMediaModerationAppealOwnerProjectionPolicy.CreateProjection(read, state);

        Assert.DoesNotContain(read.ResolutionId!.Value.ToString(), read.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(projection.AssetId.ToString(), projection.ToString(), StringComparison.Ordinal);
    }

    private static PrivateProcessedMediaModerationAppealResolutionState ResolvedAppealProjectionState(
        out PrivateProcessedMediaReviewerContext reviewer,
        PrivateProcessedMediaModerationAppealOutcome outcome =
            PrivateProcessedMediaModerationAppealOutcome.Upheld,
        PrivateProcessedMediaModerationAppealResolutionReason reason =
            PrivateProcessedMediaModerationAppealResolutionReason.OriginalDecisionSupported)
    {
        var state = PendingResolutionState();
        reviewer = IndependentHumanReviewer(state);
        var resolved = PrivateProcessedMediaModerationAppealResolutionTransition.Resolve(
            state, reviewer, AppealResolution(state, reviewer, outcome, reason));
        return resolved.State!;
    }
}
