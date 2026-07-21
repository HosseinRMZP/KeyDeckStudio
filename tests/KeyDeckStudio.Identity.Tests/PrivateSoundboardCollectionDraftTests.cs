using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed class PrivateSoundboardCollectionDraftTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 22, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ExactOwnerCanCreatePrivatePersianSoundboardAndItemsAreSnapshotted()
    {
        var ownerId = Guid.NewGuid();
        var items = Items().ToList();
        var command = Command(ownerId, items) with
        {
            Name = "صداهای بازی",
            Description = "مجموعهٔ خصوصی من",
        };

        var result = Save(
            EmptyState(), Owner(ownerId), command);
        items[0] = items[0] with { AssetId = Guid.NewGuid() };

        Assert.Equal(PrivateSoundboardCollectionDraftTransitionStatus.Applied, result.Status);
        Assert.Equal(CollectionType.Soundboard, result.State!.Draft!.CollectionType);
        Assert.Equal(ContentVisibility.Private, result.State.Draft.Visibility);
        Assert.Equal(1, result.State.Draft.Revision);
        Assert.NotEqual(items[0], result.State.Draft.Items[0]);
    }

    [Fact]
    public void ExactOwnerCanUpdateAtExactRevision()
    {
        var ownerId = Guid.NewGuid();
        var first = Command(ownerId, Items());
        var created = Save(EmptyState(), Owner(ownerId), first);
        var update = first with
        {
            RequestId = Guid.NewGuid(),
            ExpectedRevision = 1,
            Name = "Updated soundboard",
            RequestedAt = Now.AddMinutes(1),
        };

        var result = Save(created.State!, Owner(ownerId), update);
        var updatedDraft = Assert.IsType<PrivateSoundboardCollectionDraft>(result.State?.Draft);
        var createdDraft = Assert.IsType<PrivateSoundboardCollectionDraft>(created.State?.Draft);

        Assert.Equal(PrivateSoundboardCollectionDraftTransitionStatus.Applied, result.Status);
        Assert.Equal(2, updatedDraft.Revision);
        Assert.Equal("Updated soundboard", updatedDraft.Name);
        Assert.Equal(createdDraft.CreatedAt, updatedDraft.CreatedAt);
    }

    [Fact]
    public void SoundboardExactReplayIsStructuralAndConflictFailsClosed()
    {
        var ownerId = Guid.NewGuid();
        var command = Command(ownerId, Items());
        var created = Save(EmptyState(), Owner(ownerId), command);
        var replay = Save(
            created.State!, Owner(ownerId), command with { Items = command.Items.Reverse().ToArray() });
        var conflict = Save(
            created.State!, Owner(ownerId), command with { Name = "Different" });

        Assert.Equal(PrivateSoundboardCollectionDraftTransitionStatus.Replayed, replay.Status);
        Assert.Same(created.State, replay.State);
        Assert.Equal(PrivateSoundboardCollectionDraftTransitionStatus.ReplayConflict, conflict.Status);
        Assert.Null(conflict.State);
    }

    [Fact]
    public void AnonymousNonOwnerAndClaimMismatchCannotSave()
    {
        var ownerId = Guid.NewGuid();
        var command = Command(ownerId, Items());
        var anonymous = new PrivateSoundboardOwnerContext(1, CreatorProfileViewerKind.Anonymous, null);
        var other = Owner(Guid.NewGuid());

        Assert.Equal(
            PrivateSoundboardCollectionDraftTransitionStatus.NotOwner,
            Save(EmptyState(), anonymous, command).Status);
        Assert.Equal(
            PrivateSoundboardCollectionDraftTransitionStatus.NotOwner,
            Save(EmptyState(), other, command).Status);

        var created = Save(EmptyState(), Owner(ownerId), command);
        Assert.Equal(
            PrivateSoundboardCollectionDraftTransitionStatus.NotOwner,
            Save(
                created.State!, Owner(ownerId), command with
                {
                    RequestId = Guid.NewGuid(),
                    UserAccountId = Guid.NewGuid(),
                    ExpectedRevision = 1,
                    RequestedAt = Now.AddMinutes(1),
                }).Status);
    }

    [Fact]
    public void StaleRevisionAndWrongCollectionFailClosed()
    {
        var ownerId = Guid.NewGuid();
        var command = Command(ownerId, Items());
        var created = Save(EmptyState(), Owner(ownerId), command);
        var next = command with
        {
            RequestId = Guid.NewGuid(),
            ExpectedRevision = 2,
            RequestedAt = Now.AddMinutes(1),
        };

        Assert.Equal(
            PrivateSoundboardCollectionDraftTransitionStatus.RevisionConflict,
            Save(created.State!, Owner(ownerId), next).Status);
        Assert.Equal(
            PrivateSoundboardCollectionDraftTransitionStatus.TargetMismatch,
            Save(
                created.State!, Owner(ownerId), next with { CollectionId = Guid.NewGuid() }).Status);
    }

    [Fact]
    public void ClientDeclaredSoundClipWithoutServerEvidenceCannotBeSaved()
    {
        var ownerId = Guid.NewGuid();
        var command = Command(ownerId, Items());

        var result = PrivateSoundboardCollectionDraftTransition.Save(
            EmptyState(), Owner(ownerId), command, []);

        Assert.Equal(PrivateSoundboardCollectionDraftTransitionStatus.AssetEvidenceMissing, result.Status);
        Assert.Null(result.State);
    }

    [Fact]
    public void MissingDuplicateAndStaleServerEvidenceFailClosed()
    {
        var ownerId = Guid.NewGuid();
        var command = Command(ownerId, Items());
        var assets = Assets(ownerId, command.Items);

        var missing = PrivateSoundboardCollectionDraftTransition.Save(
            EmptyState(), Owner(ownerId), command, assets[..1]);
        var duplicate = PrivateSoundboardCollectionDraftTransition.Save(
            EmptyState(), Owner(ownerId), command, [assets[0], assets[0]]);
        var staleAssets = assets.ToArray();
        staleAssets[0] = staleAssets[0] with { Revision = 2 };
        var stale = PrivateSoundboardCollectionDraftTransition.Save(
            EmptyState(), Owner(ownerId), command, staleAssets);

        Assert.Equal(PrivateSoundboardCollectionDraftTransitionStatus.AssetEvidenceMismatch, missing.Status);
        Assert.Equal(PrivateSoundboardCollectionDraftTransitionStatus.AssetEvidenceMismatch, duplicate.Status);
        Assert.Equal(PrivateSoundboardCollectionDraftTransitionStatus.AssetRevisionConflict, stale.Status);
        Assert.Null(stale.State);
    }

    [Fact]
    public void MixedOwnerAndNonSoundClipServerEvidenceAreIneligible()
    {
        var ownerId = Guid.NewGuid();
        var command = Command(ownerId, Items());
        var assets = Assets(ownerId, command.Items);
        var mixedOwner = assets.ToArray();
        mixedOwner[0] = mixedOwner[0] with { UserAccountId = Guid.NewGuid() };
        var video = assets.ToArray();
        video[0] = Asset(command.Items[0], ownerId, MediaAssetType.VideoMeme);

        var ownerResult = PrivateSoundboardCollectionDraftTransition.Save(
            EmptyState(), Owner(ownerId), command, mixedOwner);
        var typeResult = PrivateSoundboardCollectionDraftTransition.Save(
            EmptyState(), Owner(ownerId), command, video);

        Assert.Equal(PrivateSoundboardCollectionDraftTransitionStatus.AssetIneligible, ownerResult.Status);
        Assert.Equal(PrivateSoundboardCollectionDraftTransitionStatus.AssetIneligible, typeResult.Status);
    }

    [Fact]
    public void ExactReplayDoesNotDependOnLaterAssetLookup()
    {
        var ownerId = Guid.NewGuid();
        var command = Command(ownerId, Items());
        var created = Save(EmptyState(), Owner(ownerId), command);

        var replay = PrivateSoundboardCollectionDraftTransition.Save(
            created.State!, Owner(ownerId), command, []);

        Assert.Equal(PrivateSoundboardCollectionDraftTransitionStatus.Replayed, replay.Status);
        Assert.Same(created.State, replay.State);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" leading")]
    [InlineData("trailing ")]
    [InlineData("control\tcharacter")]
    [InlineData("e\u0301")]
    public void MalformedSoundboardNameIsRejected(string name)
    {
        var command = Command(Guid.NewGuid(), Items()) with { Name = name };

        Assert.Throws<ArgumentException>(() =>
            PrivateSoundboardCollectionDraftContractValidator.Validate(command));
    }

    [Fact]
    public void EmptyDuplicateGappedAndWrongTypeItemsAreRejected()
    {
        var ownerId = Guid.NewGuid();
        var valid = Items().ToArray();
        var invalidSets = new IReadOnlyList<PrivateSoundboardItemReference>[]
        {
            [],
            [valid[0], valid[0] with { Position = 1 }],
            [valid[0], valid[1] with { Position = 2 }],
            [valid[0] with { AssetType = MediaAssetType.VideoMeme }, valid[1]],
        };

        foreach (var items in invalidSets)
        {
            Assert.Throws<ArgumentException>(() =>
                PrivateSoundboardCollectionDraftContractValidator.Validate(Command(ownerId, items)));
        }
    }

    [Fact]
    public void MoreThanSixtyFourItemsAreRejected()
    {
        var items = Enumerable.Range(0, 65)
            .Select(position => new PrivateSoundboardItemReference(
                1, Guid.NewGuid(), MediaAssetType.SoundClip, position))
            .ToArray();

        Assert.Throws<ArgumentException>(() =>
            PrivateSoundboardCollectionDraftContractValidator.Validate(Command(Guid.NewGuid(), items)));
    }

    [Fact]
    public void PersistedItemsMustRemainInCanonicalOrder()
    {
        var ownerId = Guid.NewGuid();
        var created = Save(
            EmptyState(), Owner(ownerId), Command(ownerId, Items()));
        var draft = Assert.IsType<PrivateSoundboardCollectionDraft>(created.State?.Draft);
        var reordered = draft with { Items = draft.Items.Reverse().ToArray() };

        Assert.Throws<ArgumentException>(() =>
            PrivateSoundboardCollectionDraftContractValidator.Validate(reordered));
    }

    [Fact]
    public void UpdateTimestampMustMoveForward()
    {
        var ownerId = Guid.NewGuid();
        var command = Command(ownerId, Items());
        var created = Save(EmptyState(), Owner(ownerId), command);
        var update = command with { RequestId = Guid.NewGuid(), ExpectedRevision = 1 };

        var result = Save(
            created.State!, Owner(ownerId), update);

        Assert.Equal(PrivateSoundboardCollectionDraftTransitionStatus.InvalidState, result.Status);
    }

    [Fact]
    public void SoundboardContractsExcludeMediaDeliveryPlaybackAndSocialFacts()
    {
        var propertyNames = new[]
        {
            typeof(PrivateSoundboardItemReference),
            typeof(SavePrivateSoundboardCollectionDraftCommand),
            typeof(PrivateSoundboardCollectionDraft),
        }
        .SelectMany(type => type.GetProperties())
        .Select(property => property.Name)
        .ToArray();
        var forbidden = new[]
        {
            "Bytes", "Path", "Url", "Credential", "Token", "Play", "Action", "Command",
            "Like", "Follower", "Download", "Published", "PublicUrl", "Counter",
        };

        Assert.DoesNotContain(propertyNames, name =>
            forbidden.Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void SoundboardDiagnosticsRedactIdsTextAndItems()
    {
        var ownerId = Guid.NewGuid();
        var command = Command(ownerId, Items());
        var result = Save(
            EmptyState(), Owner(ownerId), command);

        Assert.DoesNotContain(command.Name, command.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(command.CollectionId.ToString(), command.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(ownerId.ToString(), result.State!.Draft!.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(command.Items[0].AssetId.ToString(), result.State.Draft.ToString(), StringComparison.Ordinal);
    }

    private static PrivateSoundboardCollectionDraftState EmptyState() => new(1, null);

    private static PrivateSoundboardOwnerContext Owner(Guid ownerId) =>
        new(1, CreatorProfileViewerKind.Authenticated, ownerId);

    private static PrivateSoundboardCollectionDraftTransitionResult Save(
        PrivateSoundboardCollectionDraftState state,
        PrivateSoundboardOwnerContext context,
        SavePrivateSoundboardCollectionDraftCommand command) =>
        PrivateSoundboardCollectionDraftTransition.Save(
            state,
            context,
            command,
            Assets(command.UserAccountId, command.Items));

    private static SavePrivateSoundboardCollectionDraftCommand Command(
        Guid ownerId,
        IReadOnlyList<PrivateSoundboardItemReference> items) =>
        new(
            1,
            Guid.NewGuid(),
            Guid.NewGuid(),
            ownerId,
            0,
            "Gaming sounds",
            "My private soundboard.",
            items,
            Now);

    private static IReadOnlyList<PrivateSoundboardItemReference> Items() =>
        [
            new PrivateSoundboardItemReference(1, Guid.NewGuid(), MediaAssetType.SoundClip, 0)
            {
                ExpectedAssetRevision = 1,
            },
            new PrivateSoundboardItemReference(1, Guid.NewGuid(), MediaAssetType.SoundClip, 1)
            {
                ExpectedAssetRevision = 1,
            },
        ];

    private static PrivateProcessedMediaAssetDraft[] Assets(
        Guid ownerId,
        IReadOnlyList<PrivateSoundboardItemReference> items) =>
        items.Select(item => Asset(item, ownerId, MediaAssetType.SoundClip)).ToArray();

    private static PrivateProcessedMediaAssetDraft Asset(
        PrivateSoundboardItemReference item,
        Guid ownerId,
        MediaAssetType assetType) =>
        new(
            1,
            item.AssetId,
            ownerId,
            assetType,
            Guid.NewGuid(),
            Now.AddMinutes(-2),
            1,
            OutputReferences(assetType),
            ContentVisibility.Private,
            MediaModerationStatus.Pending,
            item.ExpectedAssetRevision,
            Now.AddMinutes(-1),
            Now.AddMinutes(-1));

    private static IReadOnlyList<PrivateProcessedMediaOutputReference> OutputReferences(
        MediaAssetType assetType) =>
        assetType == MediaAssetType.SoundClip
            ?
            [
                new(1, PrivateMediaDerivedOutputRole.ProcessedAudio, Guid.NewGuid()),
                new(1, PrivateMediaDerivedOutputRole.AudioPreview, Guid.NewGuid()),
                new(1, PrivateMediaDerivedOutputRole.Waveform, Guid.NewGuid()),
            ]
            :
            [
                new(1, PrivateMediaDerivedOutputRole.ProcessedVideo, Guid.NewGuid()),
                new(1, PrivateMediaDerivedOutputRole.VideoPreview, Guid.NewGuid()),
                new(1, PrivateMediaDerivedOutputRole.Thumbnail, Guid.NewGuid()),
            ];
}
