using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed partial class PrivateProcessedMediaAssetDraftTests
{
    [Theory]
    [InlineData(
        PrivateProcessedMediaModerationAppealOutcome.Upheld,
        PrivateProcessedMediaModerationAppealResolutionReason.OriginalDecisionSupported)]
    [InlineData(
        PrivateProcessedMediaModerationAppealOutcome.Overturned,
        PrivateProcessedMediaModerationAppealResolutionReason.OwnershipOrLicenseEvidenceAccepted)]
    [InlineData(
        PrivateProcessedMediaModerationAppealOutcome.Overturned,
        PrivateProcessedMediaModerationAppealResolutionReason.NewPolicyContextAccepted)]
    [InlineData(
        PrivateProcessedMediaModerationAppealOutcome.NeedsMoreInformation,
        PrivateProcessedMediaModerationAppealResolutionReason.OwnershipEvidenceRequired)]
    [InlineData(
        PrivateProcessedMediaModerationAppealOutcome.NeedsMoreInformation,
        PrivateProcessedMediaModerationAppealResolutionReason.LicenseEvidenceRequired)]
    public void IndependentHumanCanResolvePendingAppealWithoutPublishing(
        PrivateProcessedMediaModerationAppealOutcome outcome,
        PrivateProcessedMediaModerationAppealResolutionReason reason)
    {
        var state = PendingResolutionState();
        var reviewer = IndependentHumanReviewer(state);
        var resolution = AppealResolution(state, reviewer, outcome, reason);

        var result = PrivateProcessedMediaModerationAppealResolutionTransition.Resolve(
            state, reviewer, resolution);
        var draft = result.State!.AppealState.DecisionState.IntakeState.MetadataState.DraftState.Draft!;

        Assert.Equal(PrivateProcessedMediaModerationAppealResolutionTransitionStatus.Applied, result.Status);
        Assert.Equal(outcome, result.State.Resolution!.Outcome);
        Assert.Equal(MediaModerationStatus.Rejected, result.State.AppealState.DecisionState.Decision!.Outcome);
        Assert.Equal(PrivateProcessedMediaModerationAppealStatus.Pending, result.State.AppealState.Appeal!.Status);
        Assert.Equal(ContentVisibility.Private, draft.Visibility);
        Assert.Equal(MediaModerationStatus.Pending, draft.ModerationStatus);
    }

    [Fact]
    public void ResolutionExactReplayIsIdempotentAndConflictFailsClosed()
    {
        var state = PendingResolutionState();
        var reviewer = IndependentHumanReviewer(state);
        var resolution = AppealResolution(state, reviewer);
        var applied = PrivateProcessedMediaModerationAppealResolutionTransition.Resolve(
            state, reviewer, resolution);

        var replay = PrivateProcessedMediaModerationAppealResolutionTransition.Resolve(
            applied.State!, reviewer, resolution);
        var conflict = PrivateProcessedMediaModerationAppealResolutionTransition.Resolve(
            applied.State!, reviewer, resolution with { ResolutionId = Guid.NewGuid() });

        Assert.Equal(PrivateProcessedMediaModerationAppealResolutionTransitionStatus.Replayed, replay.Status);
        Assert.Same(applied.State, replay.State);
        Assert.Equal(PrivateProcessedMediaModerationAppealResolutionTransitionStatus.ReplayConflict, conflict.Status);
        Assert.Null(conflict.State);
    }

    [Fact]
    public void MissingAppealCannotBeResolved()
    {
        var pending = PendingResolutionState();
        var reviewer = IndependentHumanReviewer(pending);
        var resolution = AppealResolution(pending, reviewer);
        var missing = new PrivateProcessedMediaModerationAppealResolutionState(
            1, pending.AppealState with { Appeal = null }, null);

        var result = PrivateProcessedMediaModerationAppealResolutionTransition.Resolve(
            missing, reviewer, resolution);

        Assert.Equal(PrivateProcessedMediaModerationAppealResolutionTransitionStatus.AppealMissing, result.Status);
    }

    [Fact]
    public void UntrustedAndAutomatedReviewersCannotResolveAppeal()
    {
        var state = PendingResolutionState();
        var human = IndependentHumanReviewer(state);
        var resolution = AppealResolution(state, human);
        var untrusted = new PrivateProcessedMediaReviewerContext(
            1, false, PrivateProcessedMediaReviewerKind.None, null, 0);
        var automated = new PrivateProcessedMediaReviewerContext(
            1, true, PrivateProcessedMediaReviewerKind.InternalPolicyService, Guid.NewGuid(), 1);

        Assert.Equal(
            PrivateProcessedMediaModerationAppealResolutionTransitionStatus.ReviewerNotEligible,
            PrivateProcessedMediaModerationAppealResolutionTransition.Resolve(
                state, untrusted, resolution).Status);
        Assert.Equal(
            PrivateProcessedMediaModerationAppealResolutionTransitionStatus.ReviewerNotEligible,
            PrivateProcessedMediaModerationAppealResolutionTransition.Resolve(
                state, automated, resolution).Status);
    }

    [Fact]
    public void OriginalReviewerCannotResolveAppeal()
    {
        var state = PendingResolutionState();
        var original = state.AppealState.DecisionState.Decision!;
        var sameReviewer = new PrivateProcessedMediaReviewerContext(
            1,
            true,
            PrivateProcessedMediaReviewerKind.HumanModerator,
            original.ReviewerId,
            original.ReviewerAuthorizationRevision);
        var resolution = AppealResolution(state, sameReviewer);

        var result = PrivateProcessedMediaModerationAppealResolutionTransition.Resolve(
            state, sameReviewer, resolution);

        Assert.Equal(PrivateProcessedMediaModerationAppealResolutionTransitionStatus.ReviewerConflict, result.Status);
    }

    [Fact]
    public void StaleAppealOrDecisionBindingFailsClosed()
    {
        var state = PendingResolutionState();
        var reviewer = IndependentHumanReviewer(state);
        var resolution = AppealResolution(state, reviewer);

        Assert.Equal(
            PrivateProcessedMediaModerationAppealResolutionTransitionStatus.TargetMismatch,
            PrivateProcessedMediaModerationAppealResolutionTransition.Resolve(
                state, reviewer, resolution with { AppealId = Guid.NewGuid() }).Status);
        Assert.Equal(
            PrivateProcessedMediaModerationAppealResolutionTransitionStatus.TargetMismatch,
            PrivateProcessedMediaModerationAppealResolutionTransition.Resolve(
                state, reviewer, resolution with { OriginalDecisionId = Guid.NewGuid() }).Status);
        Assert.Equal(
            PrivateProcessedMediaModerationAppealResolutionTransitionStatus.TargetMismatch,
            PrivateProcessedMediaModerationAppealResolutionTransition.Resolve(
                state, reviewer, resolution with { DraftRevision = resolution.DraftRevision + 1 }).Status);
    }

    [Theory]
    [InlineData(
        PrivateProcessedMediaModerationAppealOutcome.None,
        PrivateProcessedMediaModerationAppealResolutionReason.None)]
    [InlineData(
        PrivateProcessedMediaModerationAppealOutcome.Upheld,
        PrivateProcessedMediaModerationAppealResolutionReason.NewPolicyContextAccepted)]
    [InlineData(
        PrivateProcessedMediaModerationAppealOutcome.Overturned,
        PrivateProcessedMediaModerationAppealResolutionReason.OriginalDecisionSupported)]
    [InlineData(
        PrivateProcessedMediaModerationAppealOutcome.NeedsMoreInformation,
        PrivateProcessedMediaModerationAppealResolutionReason.OwnershipOrLicenseEvidenceAccepted)]
    public void UnknownOrMismatchedResolutionReasonIsRejected(
        PrivateProcessedMediaModerationAppealOutcome outcome,
        PrivateProcessedMediaModerationAppealResolutionReason reason)
    {
        var state = PendingResolutionState();
        var reviewer = IndependentHumanReviewer(state);
        var resolution = AppealResolution(state, reviewer, outcome, reason);

        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaModerationAppealResolutionContractValidator.Validate(resolution));
    }

    [Fact]
    public void ResolutionMustFollowAppealReceipt()
    {
        var state = PendingResolutionState();
        var reviewer = IndependentHumanReviewer(state);
        var resolution = AppealResolution(state, reviewer) with
        {
            ResolvedAt = state.AppealState.Appeal!.ReceivedAt,
        };

        var result = PrivateProcessedMediaModerationAppealResolutionTransition.Resolve(
            state, reviewer, resolution);

        Assert.Equal(PrivateProcessedMediaModerationAppealResolutionTransitionStatus.InvalidState, result.Status);
    }

    [Fact]
    public void OwnerAppealCannotAuthorResolutionFields()
    {
        var propertyNames = typeof(RequestPrivateProcessedMediaModerationAppealCommand)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();
        var forbidden = new[] { "Reviewer", "Resolution", "Outcome", "Resolved" };

        Assert.DoesNotContain(propertyNames, name =>
            forbidden.Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void ResolutionHasNoPublicationOrDeliveryAuthorityAndRedactsIds()
    {
        var state = PendingResolutionState();
        var reviewer = IndependentHumanReviewer(state);
        var resolution = AppealResolution(state, reviewer);
        var propertyNames = typeof(PrivateProcessedMediaModerationAppealResolution)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();
        var forbidden = new[] { "Visibility", "Published", "Url", "Path", "Credential", "Delivery" };

        Assert.DoesNotContain(propertyNames, name =>
            forbidden.Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase)));
        Assert.DoesNotContain(resolution.ResolutionId.ToString(), resolution.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(resolution.ReviewerId.ToString(), resolution.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void NonPendingAppealReceiptIsRejected()
    {
        var state = PendingResolutionState();

        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaModerationAppealContractValidator.Validate(
                state.AppealState.Appeal! with { Status = PrivateProcessedMediaModerationAppealStatus.None }));
    }

    private static PrivateProcessedMediaModerationAppealResolutionState PendingResolutionState()
    {
        var appealState = RejectedAppealState();
        var draft = appealState.DecisionState.IntakeState.MetadataState.DraftState.Draft!;
        var command = AppealCommand(appealState);
        var appealed = PrivateProcessedMediaModerationAppealTransition.Request(
            appealState, Owner(draft), command, AppealReceipt(appealState, command));
        return new(1, appealed.State!, null);
    }

    private static PrivateProcessedMediaReviewerContext IndependentHumanReviewer(
        PrivateProcessedMediaModerationAppealResolutionState state)
    {
        var originalReviewer = state.AppealState.DecisionState.Decision!.ReviewerId;
        var reviewerId = Guid.NewGuid();
        while (reviewerId == originalReviewer)
        {
            reviewerId = Guid.NewGuid();
        }

        return new(1, true, PrivateProcessedMediaReviewerKind.HumanModerator, reviewerId, 1);
    }

    private static PrivateProcessedMediaModerationAppealResolution AppealResolution(
        PrivateProcessedMediaModerationAppealResolutionState state,
        PrivateProcessedMediaReviewerContext reviewer,
        PrivateProcessedMediaModerationAppealOutcome outcome =
            PrivateProcessedMediaModerationAppealOutcome.Upheld,
        PrivateProcessedMediaModerationAppealResolutionReason reason =
            PrivateProcessedMediaModerationAppealResolutionReason.OriginalDecisionSupported)
    {
        var appeal = state.AppealState.Appeal!;
        var decision = state.AppealState.DecisionState.Decision!;
        return new(
            1,
            Guid.NewGuid(),
            appeal.AppealId,
            appeal.RequestId,
            decision.DecisionId,
            appeal.AssetId,
            appeal.DraftRevision,
            appeal.ReceivedAt,
            decision.DecidedAt,
            reviewer.ReviewerKind,
            reviewer.ReviewerId!.Value,
            reviewer.AuthorizationRevision,
            outcome,
            reason,
            appeal.ReceivedAt.AddMinutes(1));
    }
}
