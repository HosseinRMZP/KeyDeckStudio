namespace KeyDeckStudio.Identity.Tests;

public sealed partial class PrivateProcessedMediaAssetDraftTests
{
    [Fact]
    public void ExactOwnerCanCreateImmutableIntakeSnapshot()
    {
        var state = ReadyIntakeState();
        var draft = state.MetadataState.DraftState.Draft!;
        var command = IntakeCommand(draft);
        var references = draft.OutputReferences.Reverse().ToList();
        var receipt = IntakeReceipt(state, command) with { OutputReferences = references };

        var result = PrivateProcessedMediaModerationIntakeTransition.Submit(
            state, Owner(draft), command, receipt);
        references[0] = references[0] with { ObjectId = Guid.NewGuid() };

        Assert.Equal(PrivateProcessedMediaModerationIntakeTransitionStatus.Applied, result.Status);
        Assert.Equal(draft.OutputReferences, result.State!.Receipt!.OutputReferences);
        Assert.Equal(state.MetadataState.Metadata!.Title, result.State.Receipt.Metadata.Title);
        Assert.Equal(state.MetadataState.Metadata.Tags, result.State.Receipt.Metadata.Tags);
        Assert.Equal(KeyDeckStudio.Core.Future.ContentVisibility.Private, draft.Visibility);
        Assert.Equal(KeyDeckStudio.Core.Future.MediaModerationStatus.Pending, draft.ModerationStatus);
    }

    [Fact]
    public void ExactReplayIsIdempotentAndConflictingReplayFailsClosed()
    {
        var state = ReadyIntakeState();
        var draft = state.MetadataState.DraftState.Draft!;
        var command = IntakeCommand(draft);
        var receipt = IntakeReceipt(state, command);
        var applied = PrivateProcessedMediaModerationIntakeTransition.Submit(
            state, Owner(draft), command, receipt);

        var replay = PrivateProcessedMediaModerationIntakeTransition.Submit(
            applied.State!, Owner(draft), command,
            receipt with { OutputReferences = receipt.OutputReferences.Reverse().ToArray() });
        var conflict = PrivateProcessedMediaModerationIntakeTransition.Submit(
            applied.State!, Owner(draft), command, receipt with { IntakeId = Guid.NewGuid() });
        var differentRequest = PrivateProcessedMediaModerationIntakeTransition.Submit(
            applied.State!, Owner(draft), command with { RequestId = Guid.NewGuid() }, receipt);

        Assert.Equal(PrivateProcessedMediaModerationIntakeTransitionStatus.Replayed, replay.Status);
        Assert.Same(applied.State, replay.State);
        Assert.Equal(PrivateProcessedMediaModerationIntakeTransitionStatus.ReplayConflict, conflict.Status);
        Assert.Null(conflict.State);
        Assert.Equal(
            PrivateProcessedMediaModerationIntakeTransitionStatus.SnapshotMismatch,
            differentRequest.Status);
    }

    [Fact]
    public void MetadataIsRequiredBeforeIntake()
    {
        var metadataState = MetadataState();
        var state = new PrivateProcessedMediaModerationIntakeState(1, metadataState, null);
        var draft = metadataState.DraftState.Draft!;
        var command = IntakeCommand(draft);
        var receipt = new PrivateProcessedMediaModerationIntakeReceipt(
            1, Guid.NewGuid(), command.RequestId, draft.AssetId, draft.UserAccountId,
            draft.AssetType, draft.Revision + 1, draft.UpdatedAt, draft.ExpectedManifestId,
            draft.ExpectedJobRevision, draft.OutputReferences, Metadata(),
            command.RequestedAt, command.RequestedAt);

        var result = PrivateProcessedMediaModerationIntakeTransition.Submit(
            state, Owner(draft), command with { ExpectedDraftRevision = draft.Revision + 1 }, receipt);

        Assert.Equal(PrivateProcessedMediaModerationIntakeTransitionStatus.MetadataMissing, result.Status);
    }

    [Fact]
    public void AnonymousNonOwnerAndClaimMismatchCannotSubmit()
    {
        var state = ReadyIntakeState();
        var draft = state.MetadataState.DraftState.Draft!;
        var command = IntakeCommand(draft);
        var receipt = IntakeReceipt(state, command);
        var anonymous = new PrivateProcessedMediaMetadataOwnerContext(1, CreatorProfileViewerKind.Anonymous, null);
        var other = new PrivateProcessedMediaMetadataOwnerContext(
            1, CreatorProfileViewerKind.Authenticated, Guid.NewGuid());

        Assert.Equal(
            PrivateProcessedMediaModerationIntakeTransitionStatus.NotOwner,
            PrivateProcessedMediaModerationIntakeTransition.Submit(state, anonymous, command, receipt).Status);
        Assert.Equal(
            PrivateProcessedMediaModerationIntakeTransitionStatus.NotOwner,
            PrivateProcessedMediaModerationIntakeTransition.Submit(state, other, command, receipt).Status);
        Assert.Equal(
            PrivateProcessedMediaModerationIntakeTransitionStatus.NotOwner,
            PrivateProcessedMediaModerationIntakeTransition.Submit(
                state, Owner(draft), command with { UserAccountId = Guid.NewGuid() }, receipt).Status);
    }

    [Fact]
    public void WrongTargetAndStaleRevisionFailClosed()
    {
        var state = ReadyIntakeState();
        var draft = state.MetadataState.DraftState.Draft!;
        var command = IntakeCommand(draft);
        var receipt = IntakeReceipt(state, command);

        Assert.Equal(
            PrivateProcessedMediaModerationIntakeTransitionStatus.TargetMismatch,
            PrivateProcessedMediaModerationIntakeTransition.Submit(
                state, Owner(draft), command with { AssetId = Guid.NewGuid() }, receipt).Status);
        Assert.Equal(
            PrivateProcessedMediaModerationIntakeTransitionStatus.RevisionConflict,
            PrivateProcessedMediaModerationIntakeTransition.Submit(
                state, Owner(draft), command with { ExpectedDraftRevision = draft.Revision + 1 }, receipt).Status);
    }

    [Fact]
    public void ChangedMetadataOrOutputSnapshotFailsClosed()
    {
        var state = ReadyIntakeState();
        var draft = state.MetadataState.DraftState.Draft!;
        var command = IntakeCommand(draft);
        var receipt = IntakeReceipt(state, command);
        var changedOutput = receipt.OutputReferences
            .Select((reference, index) => index == 0
                ? reference with { ObjectId = Guid.NewGuid() }
                : reference)
            .ToArray();

        Assert.Equal(
            PrivateProcessedMediaModerationIntakeTransitionStatus.SnapshotMismatch,
            PrivateProcessedMediaModerationIntakeTransition.Submit(
                state, Owner(draft), command,
                receipt with { Metadata = receipt.Metadata with { Title = "Changed" } }).Status);
        Assert.Equal(
            PrivateProcessedMediaModerationIntakeTransitionStatus.SnapshotMismatch,
            PrivateProcessedMediaModerationIntakeTransition.Submit(
                state, Owner(draft), command, receipt with { OutputReferences = changedOutput }).Status);
    }

    [Fact]
    public void InvalidSubmissionTimelineIsRejected()
    {
        var state = ReadyIntakeState();
        var draft = state.MetadataState.DraftState.Draft!;
        var command = IntakeCommand(draft);
        var receipt = IntakeReceipt(state, command);

        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaModerationIntakeContractValidator.Validate(
                receipt with { ReceivedAt = command.RequestedAt.AddTicks(-1) }));
        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaModerationIntakeContractValidator.Validate(
                command with { RequestedAt = command.RequestedAt.ToOffset(TimeSpan.FromHours(1)) }));

        var staleCommand = command with { RequestedAt = draft.UpdatedAt };
        var staleReceipt = receipt with
        {
            RequestedAt = draft.UpdatedAt,
            ReceivedAt = draft.UpdatedAt.AddSeconds(1),
        };
        Assert.Equal(
            PrivateProcessedMediaModerationIntakeTransitionStatus.InvalidState,
            PrivateProcessedMediaModerationIntakeTransition.Submit(
                state, Owner(draft), staleCommand, staleReceipt).Status);
    }

    [Fact]
    public void SubmissionCannotAuthorModerationOrDeliveryFields()
    {
        var propertyNames = typeof(SubmitPrivateProcessedMediaForModerationCommand)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();
        var forbidden = new[]
        {
            "Output", "Metadata", "Visibility", "Moderation", "Decision", "Queue", "Url", "Path",
        };

        Assert.DoesNotContain(propertyNames, name =>
            forbidden.Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void IntakeDiagnosticsRedactIdentifiersAndOwnerContent()
    {
        var state = ReadyIntakeState();
        var draft = state.MetadataState.DraftState.Draft!;
        var command = IntakeCommand(draft);
        var receipt = IntakeReceipt(state, command);

        Assert.DoesNotContain(command.RequestId.ToString(), command.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(draft.AssetId.ToString(), receipt.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(receipt.Metadata.Title, receipt.ToString(), StringComparison.Ordinal);
    }

    private static PrivateProcessedMediaModerationIntakeState ReadyIntakeState()
    {
        var state = MetadataState();
        var draft = state.DraftState.Draft!;
        var updated = PrivateProcessedMediaMetadataTransition.Update(
            state, Owner(draft), UpdateCommand(draft, Metadata()));
        return new(1, updated.State!, null);
    }

    private static SubmitPrivateProcessedMediaForModerationCommand IntakeCommand(
        PrivateProcessedMediaAssetDraft draft) =>
        new(1, Guid.NewGuid(), draft.AssetId, draft.UserAccountId, draft.Revision, draft.UpdatedAt.AddMinutes(1));

    private static PrivateProcessedMediaModerationIntakeReceipt IntakeReceipt(
        PrivateProcessedMediaModerationIntakeState state,
        SubmitPrivateProcessedMediaForModerationCommand command)
    {
        var draft = state.MetadataState.DraftState.Draft!;
        return new(
            1,
            Guid.NewGuid(),
            command.RequestId,
            draft.AssetId,
            draft.UserAccountId,
            draft.AssetType,
            draft.Revision,
            draft.UpdatedAt,
            draft.ExpectedManifestId,
            draft.ExpectedJobRevision,
            draft.OutputReferences,
            state.MetadataState.Metadata!,
            command.RequestedAt,
            command.RequestedAt.AddSeconds(1));
    }
}
