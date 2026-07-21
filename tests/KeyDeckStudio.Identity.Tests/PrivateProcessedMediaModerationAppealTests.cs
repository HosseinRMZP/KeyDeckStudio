using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed partial class PrivateProcessedMediaAssetDraftTests
{
    [Fact]
    public void ExactOwnerCanRecordPendingPersianAppealWithoutChangingDecision()
    {
        var state = RejectedAppealState();
        var draft = state.DecisionState.IntakeState.MetadataState.DraftState.Draft!;
        var command = AppealCommand(state, "این رسانه متعلق به من است و مدرک مجوز را ارائه می‌کنم.");
        var receipt = AppealReceipt(state, command);

        var result = PrivateProcessedMediaModerationAppealTransition.Request(
            state, Owner(draft), command, receipt);

        Assert.Equal(PrivateProcessedMediaModerationAppealTransitionStatus.Applied, result.Status);
        Assert.Equal(PrivateProcessedMediaModerationAppealStatus.Pending, result.State!.Appeal!.Status);
        Assert.Equal(MediaModerationStatus.Rejected, result.State.DecisionState.Decision!.Outcome);
        Assert.Equal(ContentVisibility.Private, draft.Visibility);
        Assert.Equal(MediaModerationStatus.Pending, draft.ModerationStatus);
    }

    [Fact]
    public void AppealExactReplayIsIdempotentAndConflictFailsClosed()
    {
        var state = RejectedAppealState();
        var draft = state.DecisionState.IntakeState.MetadataState.DraftState.Draft!;
        var command = AppealCommand(state);
        var receipt = AppealReceipt(state, command);
        var applied = PrivateProcessedMediaModerationAppealTransition.Request(
            state, Owner(draft), command, receipt);

        var replay = PrivateProcessedMediaModerationAppealTransition.Request(
            applied.State!, Owner(draft), command, receipt);
        var conflict = PrivateProcessedMediaModerationAppealTransition.Request(
            applied.State!, Owner(draft), command, receipt with { AppealId = Guid.NewGuid() });

        Assert.Equal(PrivateProcessedMediaModerationAppealTransitionStatus.Replayed, replay.Status);
        Assert.Same(applied.State, replay.State);
        Assert.Equal(PrivateProcessedMediaModerationAppealTransitionStatus.ReplayConflict, conflict.Status);
        Assert.Null(conflict.State);
    }

    [Fact]
    public void MissingDecisionAndApprovedDecisionAreNotAppealable()
    {
        var missing = new PrivateProcessedMediaModerationAppealState(1, SubmittedDecisionState(), null);
        var rejected = RejectedAppealState();
        var draft = rejected.DecisionState.IntakeState.MetadataState.DraftState.Draft!;
        var command = AppealCommand(rejected);
        var receipt = AppealReceipt(rejected, command);
        var approvedDecisionState = DecidedOwnerProjectionState(out _);
        var approved = new PrivateProcessedMediaModerationAppealState(1, approvedDecisionState, null);
        var approvedDraft = approved.DecisionState.IntakeState.MetadataState.DraftState.Draft!;
        var approvedCommand = AppealCommand(approved) with
        {
            ExpectedReasonCode = PrivateProcessedMediaModerationReasonCode.CopyrightOrLicense,
        };
        var approvedReceipt = AppealReceipt(approved, approvedCommand) with
        {
            RejectionReasonCode = PrivateProcessedMediaModerationReasonCode.CopyrightOrLicense,
        };

        Assert.Equal(
            PrivateProcessedMediaModerationAppealTransitionStatus.DecisionMissing,
            PrivateProcessedMediaModerationAppealTransition.Request(
                missing, Owner(draft), command, receipt).Status);
        Assert.Equal(
            PrivateProcessedMediaModerationAppealTransitionStatus.NotAppealable,
            PrivateProcessedMediaModerationAppealTransition.Request(
                approved, Owner(approvedDraft), approvedCommand, approvedReceipt).Status);
    }

    [Fact]
    public void AnonymousNonOwnerAndClaimMismatchCannotAppeal()
    {
        var state = RejectedAppealState();
        var draft = state.DecisionState.IntakeState.MetadataState.DraftState.Draft!;
        var command = AppealCommand(state);
        var receipt = AppealReceipt(state, command);
        var anonymous = new PrivateProcessedMediaMetadataOwnerContext(1, CreatorProfileViewerKind.Anonymous, null);
        var other = new PrivateProcessedMediaMetadataOwnerContext(
            1, CreatorProfileViewerKind.Authenticated, Guid.NewGuid());

        Assert.Equal(
            PrivateProcessedMediaModerationAppealTransitionStatus.NotOwner,
            PrivateProcessedMediaModerationAppealTransition.Request(state, anonymous, command, receipt).Status);
        Assert.Equal(
            PrivateProcessedMediaModerationAppealTransitionStatus.NotOwner,
            PrivateProcessedMediaModerationAppealTransition.Request(state, other, command, receipt).Status);
        Assert.Equal(
            PrivateProcessedMediaModerationAppealTransitionStatus.NotOwner,
            PrivateProcessedMediaModerationAppealTransition.Request(
                state, Owner(draft), command with { UserAccountId = Guid.NewGuid() }, receipt).Status);
    }

    [Fact]
    public void StaleOrChangedDecisionBindingFailsClosed()
    {
        var state = RejectedAppealState();
        var draft = state.DecisionState.IntakeState.MetadataState.DraftState.Draft!;
        var command = AppealCommand(state);
        var receipt = AppealReceipt(state, command);

        Assert.Equal(
            PrivateProcessedMediaModerationAppealTransitionStatus.TargetMismatch,
            PrivateProcessedMediaModerationAppealTransition.Request(
                state, Owner(draft), command with { ExpectedDraftRevision = command.ExpectedDraftRevision + 1 },
                receipt).Status);
        Assert.Equal(
            PrivateProcessedMediaModerationAppealTransitionStatus.TargetMismatch,
            PrivateProcessedMediaModerationAppealTransition.Request(
                state, Owner(draft), command with
                {
                    ExpectedReasonCode = PrivateProcessedMediaModerationReasonCode.SpamOrDeception,
                }, receipt).Status);
        Assert.Equal(
            PrivateProcessedMediaModerationAppealTransitionStatus.TargetMismatch,
            PrivateProcessedMediaModerationAppealTransition.Request(
                state, Owner(draft), command with { ExpectedDecidedAt = command.ExpectedDecidedAt.AddTicks(1) },
                receipt).Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" leading")]
    [InlineData("trailing ")]
    [InlineData("control\tcharacter")]
    [InlineData("e\u0301")]
    public void MalformedAppealStatementsAreRejected(string statement)
    {
        var state = RejectedAppealState();
        var command = AppealCommand(state, statement);

        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaModerationAppealContractValidator.Validate(command));
    }

    [Fact]
    public void ExcessiveAppealStatementIsRejected()
    {
        var command = AppealCommand(RejectedAppealState(), new string('a', 1001));

        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaModerationAppealContractValidator.Validate(command));
    }

    [Fact]
    public void UnknownAppealReasonIsRejected()
    {
        var command = AppealCommand(RejectedAppealState()) with
        {
            ExpectedReasonCode = (PrivateProcessedMediaModerationReasonCode)999,
        };

        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaModerationAppealContractValidator.Validate(command));
    }

    [Fact]
    public void AppealMustFollowRejectedDecision()
    {
        var state = RejectedAppealState();
        var draft = state.DecisionState.IntakeState.MetadataState.DraftState.Draft!;
        var command = AppealCommand(state) with { RequestedAt = state.DecisionState.Decision!.DecidedAt };
        var receipt = AppealReceipt(state, command) with
        {
            RequestedAt = command.RequestedAt,
            ReceivedAt = command.RequestedAt.AddSeconds(1),
        };

        Assert.Equal(
            PrivateProcessedMediaModerationAppealTransitionStatus.InvalidState,
            PrivateProcessedMediaModerationAppealTransition.Request(
                state, Owner(draft), command, receipt).Status);
    }

    [Fact]
    public void OwnerAppealCannotAuthorReviewOrDeliveryFacts()
    {
        var propertyNames = typeof(RequestPrivateProcessedMediaModerationAppealCommand)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();
        var forbidden = new[]
        {
            "Reviewer", "Outcome", "Status", "Resolved", "Visibility", "Intake", "Output",
            "Url", "Path", "Credential", "Published", "Delivery",
        };

        Assert.DoesNotContain(propertyNames, name =>
            forbidden.Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void AppealDiagnosticsRedactStatementAndIdentifiers()
    {
        var state = RejectedAppealState();
        var command = AppealCommand(state, "private appeal statement");
        var receipt = AppealReceipt(state, command);

        Assert.DoesNotContain(command.Statement, command.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(receipt.AppealId.ToString(), receipt.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(receipt.AssetId.ToString(), receipt.ToString(), StringComparison.Ordinal);
    }

    private static PrivateProcessedMediaModerationAppealState RejectedAppealState()
    {
        var decided = DecidedOwnerProjectionState(
            out _,
            MediaModerationStatus.Rejected,
            PrivateProcessedMediaModerationReasonCode.CopyrightOrLicense);
        return new(1, decided, null);
    }

    private static RequestPrivateProcessedMediaModerationAppealCommand AppealCommand(
        PrivateProcessedMediaModerationAppealState state,
        string statement = "I own this media and can provide license evidence.")
    {
        var decision = state.DecisionState.Decision ??
            Decision(
                new PrivateProcessedMediaModerationDecisionState(
                    1, state.DecisionState.IntakeState, null),
                TrustedReviewer(),
                MediaModerationStatus.Rejected,
                PrivateProcessedMediaModerationReasonCode.CopyrightOrLicense);
        var intake = state.DecisionState.IntakeState.Receipt!;
        return new(
            1,
            Guid.NewGuid(),
            decision.AssetId,
            intake.UserAccountId,
            decision.DraftRevision,
            decision.ReasonCode,
            decision.DecidedAt,
            statement,
            decision.DecidedAt.AddMinutes(1));
    }

    private static PrivateProcessedMediaModerationAppealReceipt AppealReceipt(
        PrivateProcessedMediaModerationAppealState state,
        RequestPrivateProcessedMediaModerationAppealCommand command) =>
        new(
            1,
            Guid.NewGuid(),
            command.RequestId,
            command.AssetId,
            command.UserAccountId,
            command.ExpectedDraftRevision,
            command.ExpectedReasonCode,
            command.ExpectedDecidedAt,
            command.Statement,
            PrivateProcessedMediaModerationAppealStatus.Pending,
            command.RequestedAt,
            command.RequestedAt.AddSeconds(1));
}
