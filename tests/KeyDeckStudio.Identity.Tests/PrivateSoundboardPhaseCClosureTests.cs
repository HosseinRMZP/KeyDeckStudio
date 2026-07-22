using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed class PrivateSoundboardPhaseCClosureTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 22, 23, 0, 0, TimeSpan.Zero);
    private static readonly string[] ForbiddenPublicPropertyFragments =
        ["Path", "Url", "Credential", "Token", "Playback", "Executable", "Route", "Connection"];

    [Fact]
    public void SaveProjectArchiveIndexRestoreAndRevalidateRemainConsistent()
    {
        var ownerId = Guid.NewGuid();
        var item = new PrivateSoundboardItemReference(1, Guid.NewGuid(), MediaAssetType.SoundClip, 0)
        {
            ExpectedAssetRevision = 1,
        };
        var save = new SavePrivateSoundboardCollectionDraftCommand(
            1,
            Guid.NewGuid(),
            Guid.NewGuid(),
            ownerId,
            0,
            "Phase C closure",
            null,
            [item],
            Now);
        var owner = new PrivateSoundboardOwnerContext(1, CreatorProfileViewerKind.Authenticated, ownerId);
        var created = PrivateSoundboardCollectionDraftTransition.Save(
            new(1, null), owner, save, [ProcessedAsset(item, ownerId)]);
        var activeState = Assert.IsType<PrivateSoundboardCollectionDraftState>(created.State);
        var activeDecision = PrivateSoundboardOwnerProjectionPolicy.Authorize(activeState, owner);
        var current = CurrentAsset(item, ownerId);
        var detail = PrivateSoundboardOwnerProjectionPolicy.CreateProjection(
            activeDecision, activeState, [current]);

        Assert.Equal(PrivateSoundboardItemAvailability.Available, detail.Items[0].Availability);

        var archive = new ChangePrivateSoundboardLifecycleCommand(
            1,
            Guid.NewGuid(),
            activeState.Draft!.CollectionId,
            ownerId,
            activeState.Draft.Revision,
            PrivateSoundboardLifecycleStatus.Archived,
            Now.AddMinutes(1));
        var archived = PrivateSoundboardLifecycleTransition.Change(activeState, owner, archive);
        var archivedState = Assert.IsType<PrivateSoundboardCollectionDraftState>(archived.State);
        var archivedDraft = Assert.IsType<PrivateSoundboardCollectionDraft>(archivedState.Draft);
        var archivedDecision = PrivateSoundboardOwnerProjectionPolicy.Authorize(archivedState, owner);
        var index = PrivateSoundboardOwnerIndexProjectionPolicy.CreateProjection(owner, [archivedDraft]);

        Assert.Same(activeState.Draft.Items, archivedDraft.Items);
        Assert.False(archivedDecision.Allowed);
        Assert.Equal(PrivateSoundboardLifecycleStatus.Archived, index.Soundboards[0].LifecycleStatus);
        Assert.Throws<InvalidOperationException>(() =>
            PrivateSoundboardOwnerProjectionPolicy.CreateProjection(archivedDecision, archivedState, [current]));

        var restore = archive with
        {
            RequestId = Guid.NewGuid(),
            ExpectedRevision = archivedDraft.Revision,
            TargetStatus = PrivateSoundboardLifecycleStatus.Active,
            RequestedAt = Now.AddMinutes(2),
        };
        var restored = PrivateSoundboardLifecycleTransition.Change(archivedState, owner, restore);
        var restoredState = Assert.IsType<PrivateSoundboardCollectionDraftState>(restored.State);
        var restoredDecision = PrivateSoundboardOwnerProjectionPolicy.Authorize(restoredState, owner);
        var stale = PrivateSoundboardOwnerProjectionPolicy.CreateProjection(
            restoredDecision, restoredState, [current with { Revision = 2 }]);

        Assert.True(restoredDecision.Allowed);
        Assert.Equal(PrivateSoundboardItemAvailability.Unavailable, stale.Items[0].Availability);
    }

    [Fact]
    public void EveryFutureFeatureRemainsDisabledAtPhaseCClosure()
    {
        Assert.All(FutureFeatureDefaults.Values, feature => Assert.False(feature.Value));
    }

    [Fact]
    public void PublicSoundboardContractsExposeNoRuntimeOrDeliveryAuthority()
    {
        var publicProperties = typeof(PrivateSoundboardCollectionDraft).Assembly
            .GetExportedTypes()
            .Where(type => type.Name.StartsWith("PrivateSoundboard", StringComparison.Ordinal))
            .SelectMany(type => type.GetProperties())
            .Select(property => property.Name)
            .ToArray();

        Assert.DoesNotContain(publicProperties, name =>
            ForbiddenPublicPropertyFragments.Any(
                fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase)));
    }

    private static PrivateProcessedMediaAssetDraft ProcessedAsset(
        PrivateSoundboardItemReference item,
        Guid ownerId) =>
        new(
            1,
            item.AssetId,
            ownerId,
            MediaAssetType.SoundClip,
            Guid.NewGuid(),
            Now.AddMinutes(-2),
            1,
            [
                new(1, PrivateMediaDerivedOutputRole.ProcessedAudio, Guid.NewGuid()),
                new(1, PrivateMediaDerivedOutputRole.AudioPreview, Guid.NewGuid()),
                new(1, PrivateMediaDerivedOutputRole.Waveform, Guid.NewGuid()),
            ],
            ContentVisibility.Private,
            MediaModerationStatus.Pending,
            item.ExpectedAssetRevision,
            Now.AddMinutes(-1),
            Now.AddMinutes(-1));

    private static PrivateSoundboardCurrentAssetSnapshot CurrentAsset(
        PrivateSoundboardItemReference item,
        Guid ownerId) =>
        new(
            1,
            item.AssetId,
            ownerId,
            MediaAssetType.SoundClip,
            item.ExpectedAssetRevision,
            ContentVisibility.Private,
            MediaModerationStatus.Pending);
}
