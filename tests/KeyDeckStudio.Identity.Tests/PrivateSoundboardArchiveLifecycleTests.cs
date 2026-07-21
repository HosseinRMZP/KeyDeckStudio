using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed class PrivateSoundboardArchiveLifecycleTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 22, 21, 0, 0, TimeSpan.Zero);
    private static readonly string[] ForbiddenLifecyclePropertyFragments =
        ["Delete", "Asset", "Path", "Url", "Playback", "Retention"];

    [Fact]
    public void ExactOwnerCanArchiveWithoutChangingSoundClipReferences()
    {
        var ownerId = Guid.NewGuid();
        var state = State(ownerId);
        var command = Command(state.Draft!, ownerId, PrivateSoundboardLifecycleStatus.Archived);

        var result = PrivateSoundboardLifecycleTransition.Change(state, Owner(ownerId), command);
        var archived = Assert.IsType<PrivateSoundboardCollectionDraft>(result.State?.Draft);
        var read = PrivateSoundboardOwnerProjectionPolicy.Authorize(result.State!, Owner(ownerId));

        Assert.Equal(PrivateSoundboardLifecycleTransitionStatus.Applied, result.Status);
        Assert.Equal(PrivateSoundboardLifecycleStatus.Archived, archived.LifecycleStatus);
        Assert.Equal(2, archived.Revision);
        Assert.Equal(command.RequestedAt, archived.ArchivedAt);
        Assert.Same(state.Draft!.Items, archived.Items);
        Assert.False(read.Allowed);
        Assert.Equal(PrivateSoundboardOwnerReadStopReason.Archived, read.StopReason);
    }

    [Fact]
    public void ExactOwnerCanRestoreArchivedSoundboard()
    {
        var ownerId = Guid.NewGuid();
        var state = State(ownerId);
        var archived = PrivateSoundboardLifecycleTransition.Change(
            state,
            Owner(ownerId),
            Command(state.Draft!, ownerId, PrivateSoundboardLifecycleStatus.Archived));
        var restore = Command(
            archived.State!.Draft!,
            ownerId,
            PrivateSoundboardLifecycleStatus.Active,
            Now.AddMinutes(2));

        var result = PrivateSoundboardLifecycleTransition.Change(archived.State, Owner(ownerId), restore);
        var restored = Assert.IsType<PrivateSoundboardCollectionDraft>(result.State?.Draft);

        Assert.Equal(PrivateSoundboardLifecycleTransitionStatus.Applied, result.Status);
        Assert.Equal(PrivateSoundboardLifecycleStatus.Active, restored.LifecycleStatus);
        Assert.Equal(3, restored.Revision);
        Assert.Null(restored.ArchivedAt);
        Assert.True(PrivateSoundboardOwnerProjectionPolicy.Authorize(result.State!, Owner(ownerId)).Allowed);
    }

    [Fact]
    public void ExactReplayIsIdempotentAndConflictingReuseFailsClosed()
    {
        var ownerId = Guid.NewGuid();
        var state = State(ownerId);
        var command = Command(state.Draft!, ownerId, PrivateSoundboardLifecycleStatus.Archived);
        var archived = PrivateSoundboardLifecycleTransition.Change(state, Owner(ownerId), command);

        var replay = PrivateSoundboardLifecycleTransition.Change(archived.State!, Owner(ownerId), command);
        var conflict = PrivateSoundboardLifecycleTransition.Change(
            archived.State!, Owner(ownerId), command with { RequestedAt = command.RequestedAt.AddMinutes(1) });

        Assert.Equal(PrivateSoundboardLifecycleTransitionStatus.Replayed, replay.Status);
        Assert.Same(archived.State, replay.State);
        Assert.Equal(PrivateSoundboardLifecycleTransitionStatus.ReplayConflict, conflict.Status);
        Assert.Null(conflict.State);
    }

    [Fact]
    public void AnonymousNonOwnerWrongTargetAndStaleRevisionFailClosed()
    {
        var ownerId = Guid.NewGuid();
        var state = State(ownerId);
        var command = Command(state.Draft!, ownerId, PrivateSoundboardLifecycleStatus.Archived);
        var anonymous = new PrivateSoundboardOwnerContext(1, CreatorProfileViewerKind.Anonymous, null);

        Assert.Equal(
            PrivateSoundboardLifecycleTransitionStatus.NotOwner,
            PrivateSoundboardLifecycleTransition.Change(state, anonymous, command).Status);
        Assert.Equal(
            PrivateSoundboardLifecycleTransitionStatus.NotOwner,
            PrivateSoundboardLifecycleTransition.Change(state, Owner(Guid.NewGuid()), command).Status);
        Assert.Equal(
            PrivateSoundboardLifecycleTransitionStatus.TargetMismatch,
            PrivateSoundboardLifecycleTransition.Change(
                state, Owner(ownerId), command with { CollectionId = Guid.NewGuid() }).Status);
        Assert.Equal(
            PrivateSoundboardLifecycleTransitionStatus.RevisionConflict,
            PrivateSoundboardLifecycleTransition.Change(
                state, Owner(ownerId), command with { ExpectedRevision = 2 }).Status);
    }

    [Fact]
    public void SameStateAndNonForwardTimeAreRejected()
    {
        var ownerId = Guid.NewGuid();
        var state = State(ownerId);
        var same = Command(state.Draft!, ownerId, PrivateSoundboardLifecycleStatus.Active);
        var old = Command(
            state.Draft!, ownerId, PrivateSoundboardLifecycleStatus.Archived, state.Draft!.UpdatedAt);

        Assert.Equal(
            PrivateSoundboardLifecycleTransitionStatus.InvalidState,
            PrivateSoundboardLifecycleTransition.Change(state, Owner(ownerId), same).Status);
        Assert.Equal(
            PrivateSoundboardLifecycleTransitionStatus.InvalidState,
            PrivateSoundboardLifecycleTransition.Change(state, Owner(ownerId), old).Status);
    }

    [Fact]
    public void ArchivedSoundboardCannotBeEdited()
    {
        var ownerId = Guid.NewGuid();
        var state = State(ownerId);
        var archived = PrivateSoundboardLifecycleTransition.Change(
            state,
            Owner(ownerId),
            Command(state.Draft!, ownerId, PrivateSoundboardLifecycleStatus.Archived));
        var draft = archived.State!.Draft!;
        var save = new SavePrivateSoundboardCollectionDraftCommand(
            1,
            Guid.NewGuid(),
            draft.CollectionId,
            ownerId,
            draft.Revision,
            draft.Name,
            draft.Description,
            draft.Items,
            draft.UpdatedAt.AddMinutes(1));

        var result = PrivateSoundboardCollectionDraftTransition.Save(
            archived.State, Owner(ownerId), save, []);

        Assert.Equal(PrivateSoundboardCollectionDraftTransitionStatus.InvalidState, result.Status);
        Assert.Null(result.State);
    }

    [Fact]
    public void LifecycleDiagnosticsRedactIdsAndExposeNoDeletionAuthority()
    {
        var ownerId = Guid.NewGuid();
        var state = State(ownerId);
        var command = Command(state.Draft!, ownerId, PrivateSoundboardLifecycleStatus.Archived);
        var propertyNames = typeof(ChangePrivateSoundboardLifecycleCommand)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();

        Assert.DoesNotContain(ownerId.ToString(), command.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(command.CollectionId.ToString(), command.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(propertyNames, name =>
            ForbiddenLifecyclePropertyFragments.Any(
                fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase)));
    }

    private static PrivateSoundboardCollectionDraftState State(Guid ownerId)
    {
        var item = new PrivateSoundboardItemReference(1, Guid.NewGuid(), MediaAssetType.SoundClip, 0)
        {
            ExpectedAssetRevision = 1,
        };
        return new(
            1,
            new(
                1,
                Guid.NewGuid(),
                ownerId,
                CollectionType.Soundboard,
                "Private sounds",
                null,
                ContentVisibility.Private,
                [item],
                1,
                Guid.NewGuid(),
                Now.AddMinutes(-1),
                Now));
    }

    private static PrivateSoundboardOwnerContext Owner(Guid ownerId) =>
        new(1, CreatorProfileViewerKind.Authenticated, ownerId);

    private static ChangePrivateSoundboardLifecycleCommand Command(
        PrivateSoundboardCollectionDraft draft,
        Guid ownerId,
        PrivateSoundboardLifecycleStatus target,
        DateTimeOffset? requestedAt = null) =>
        new(
            1,
            Guid.NewGuid(),
            draft.CollectionId,
            ownerId,
            draft.Revision,
            target,
            requestedAt ?? Now.AddMinutes(1));
}
