using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed partial class PrivateProcessedMediaAssetDraftTests
{
    [Theory]
    [InlineData(MediaModerationStatus.Approved, PrivateProcessedMediaModerationReasonCode.PolicyCompliant)]
    [InlineData(MediaModerationStatus.Rejected, PrivateProcessedMediaModerationReasonCode.CopyrightOrLicense)]
    public void TrustedReviewerCanRecordBoundedDecisionWithoutPublishing(
        MediaModerationStatus outcome,
        PrivateProcessedMediaModerationReasonCode reason)
    {
        var state = SubmittedDecisionState();
        var context = TrustedReviewer();
        var decision = Decision(state, context, outcome, reason);

        var result = PrivateProcessedMediaModerationDecisionTransition.Decide(state, context, decision);
        var draft = result.State!.IntakeState.MetadataState.DraftState.Draft!;

        Assert.Equal(PrivateProcessedMediaModerationDecisionTransitionStatus.Applied, result.Status);
        Assert.Equal(outcome, result.State.Decision!.Outcome);
        Assert.Equal(ContentVisibility.Private, draft.Visibility);
        Assert.Equal(MediaModerationStatus.Pending, draft.ModerationStatus);
    }

    [Fact]
    public void ExactReplayIsIdempotentAndConflictFailsClosed()
    {
        var state = SubmittedDecisionState();
        var context = TrustedReviewer();
        var decision = Decision(state, context);
        var applied = PrivateProcessedMediaModerationDecisionTransition.Decide(state, context, decision);

        var replay = PrivateProcessedMediaModerationDecisionTransition.Decide(
            applied.State!, context, decision);
        var conflict = PrivateProcessedMediaModerationDecisionTransition.Decide(
            applied.State!, context, decision with { DecisionId = Guid.NewGuid() });

        Assert.Equal(PrivateProcessedMediaModerationDecisionTransitionStatus.Replayed, replay.Status);
        Assert.Same(applied.State, replay.State);
        Assert.Equal(PrivateProcessedMediaModerationDecisionTransitionStatus.ReplayConflict, conflict.Status);
        Assert.Null(conflict.State);
    }

    [Fact]
    public void MissingIntakeCannotReceiveDecision()
    {
        var intake = ReadyIntakeState();
        var state = new PrivateProcessedMediaModerationDecisionState(1, intake, null);
        var context = TrustedReviewer();
        var command = IntakeCommand(intake.MetadataState.DraftState.Draft!);
        var receipt = IntakeReceipt(intake, command);
        var proposed = new PrivateProcessedMediaModerationDecisionState(
            1, intake with { Receipt = receipt }, null);
        var decision = Decision(proposed, context);

        var result = PrivateProcessedMediaModerationDecisionTransition.Decide(state, context, decision);

        Assert.Equal(PrivateProcessedMediaModerationDecisionTransitionStatus.IntakeMissing, result.Status);
    }

    [Fact]
    public void UntrustedReviewerCannotDecide()
    {
        var state = SubmittedDecisionState();
        var trusted = TrustedReviewer();
        var decision = Decision(state, trusted);
        var untrusted = new PrivateProcessedMediaReviewerContext(
            1, false, PrivateProcessedMediaReviewerKind.None, null, 0);

        var result = PrivateProcessedMediaModerationDecisionTransition.Decide(
            state, untrusted, decision);

        Assert.Equal(PrivateProcessedMediaModerationDecisionTransitionStatus.UntrustedReviewer, result.Status);
    }

    [Fact]
    public void ReviewerAndIntakeMismatchesFailClosed()
    {
        var state = SubmittedDecisionState();
        var context = TrustedReviewer();
        var decision = Decision(state, context);
        var otherReviewer = context with { ReviewerId = Guid.NewGuid() };

        Assert.Equal(
            PrivateProcessedMediaModerationDecisionTransitionStatus.TargetMismatch,
            PrivateProcessedMediaModerationDecisionTransition.Decide(
                state, otherReviewer, decision).Status);
        Assert.Equal(
            PrivateProcessedMediaModerationDecisionTransitionStatus.TargetMismatch,
            PrivateProcessedMediaModerationDecisionTransition.Decide(
                state, context, decision with { IntakeId = Guid.NewGuid() }).Status);
        Assert.Equal(
            PrivateProcessedMediaModerationDecisionTransitionStatus.TargetMismatch,
            PrivateProcessedMediaModerationDecisionTransition.Decide(
                state, context, decision with { DraftRevision = decision.DraftRevision + 1 }).Status);
    }

    [Theory]
    [InlineData(MediaModerationStatus.Pending, PrivateProcessedMediaModerationReasonCode.PolicyCompliant)]
    [InlineData(MediaModerationStatus.Approved, PrivateProcessedMediaModerationReasonCode.CopyrightOrLicense)]
    [InlineData(MediaModerationStatus.Rejected, PrivateProcessedMediaModerationReasonCode.PolicyCompliant)]
    [InlineData(MediaModerationStatus.Rejected, PrivateProcessedMediaModerationReasonCode.None)]
    public void UnknownOrMismatchedOutcomeAndReasonAreRejected(
        MediaModerationStatus outcome,
        PrivateProcessedMediaModerationReasonCode reason)
    {
        var state = SubmittedDecisionState();
        var context = TrustedReviewer();
        var decision = Decision(state, context, outcome, reason);

        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaModerationDecisionContractValidator.Validate(decision));
    }

    [Fact]
    public void DecisionMustFollowIntakeReceipt()
    {
        var state = SubmittedDecisionState();
        var context = TrustedReviewer();
        var receipt = state.IntakeState.Receipt!;
        var decision = Decision(state, context) with { DecidedAt = receipt.ReceivedAt };

        var result = PrivateProcessedMediaModerationDecisionTransition.Decide(state, context, decision);

        Assert.Equal(PrivateProcessedMediaModerationDecisionTransitionStatus.InvalidState, result.Status);
    }

    [Fact]
    public void OwnerSubmissionCannotAuthorReviewDecision()
    {
        var propertyNames = typeof(SubmitPrivateProcessedMediaForModerationCommand)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();
        var forbidden = new[] { "Reviewer", "Outcome", "Reason", "Decision", "Decided" };

        Assert.DoesNotContain(propertyNames, name =>
            forbidden.Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void DecisionHasNoPublicationDeliveryOrFreeFormNotes()
    {
        var propertyNames = typeof(PrivateProcessedMediaModerationDecision)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();
        var forbidden = new[] { "Visibility", "Published", "Url", "Path", "Delivery", "Notes", "Text" };

        Assert.DoesNotContain(propertyNames, name =>
            forbidden.Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void DecisionDiagnosticsRedactPrivateIdentifiers()
    {
        var state = SubmittedDecisionState();
        var context = TrustedReviewer();
        var decision = Decision(state, context);

        Assert.DoesNotContain(context.ReviewerId!.Value.ToString(), context.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(decision.DecisionId.ToString(), decision.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(decision.IntakeId.ToString(), decision.ToString(), StringComparison.Ordinal);
    }

    private static PrivateProcessedMediaModerationDecisionState SubmittedDecisionState()
    {
        var intake = ReadyIntakeState();
        var draft = intake.MetadataState.DraftState.Draft!;
        var command = IntakeCommand(draft);
        var receipt = IntakeReceipt(intake, command);
        var submitted = PrivateProcessedMediaModerationIntakeTransition.Submit(
            intake, Owner(draft), command, receipt);
        return new(1, submitted.State!, null);
    }

    private static PrivateProcessedMediaReviewerContext TrustedReviewer() =>
        new(1, true, PrivateProcessedMediaReviewerKind.HumanModerator, Guid.NewGuid(), 1);

    private static PrivateProcessedMediaModerationDecision Decision(
        PrivateProcessedMediaModerationDecisionState state,
        PrivateProcessedMediaReviewerContext context,
        MediaModerationStatus outcome = MediaModerationStatus.Approved,
        PrivateProcessedMediaModerationReasonCode reason =
            PrivateProcessedMediaModerationReasonCode.PolicyCompliant)
    {
        var receipt = state.IntakeState.Receipt!;
        return new(
            1,
            Guid.NewGuid(),
            receipt.IntakeId,
            receipt.RequestId,
            receipt.AssetId,
            receipt.DraftRevision,
            receipt.ReceivedAt,
            context.ReviewerKind,
            context.ReviewerId!.Value,
            context.AuthorizationRevision,
            outcome,
            reason,
            receipt.ReceivedAt.AddMinutes(1));
    }
}
