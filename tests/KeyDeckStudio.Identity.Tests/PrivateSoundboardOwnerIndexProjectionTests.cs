using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed class PrivateSoundboardOwnerIndexProjectionTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 22, 22, 0, 0, TimeSpan.Zero);
    private static readonly string[] ForbiddenIndexPropertyFragments =
        ["Item", "Asset", "Revision", "Description", "Owner", "Output", "Path", "Url", "Play"];

    [Fact]
    public void ExactOwnerReceivesNewestFirstActiveAndArchivedEntries()
    {
        var ownerId = Guid.NewGuid();
        var older = Draft(ownerId, Guid.Parse("10000000-0000-0000-0000-000000000000"), Now.AddMinutes(-1));
        var newerActive = Draft(ownerId, Guid.Parse("20000000-0000-0000-0000-000000000000"), Now);
        var newerArchived = Archive(
            Draft(ownerId, Guid.Parse("30000000-0000-0000-0000-000000000000"), Now));

        var projection = PrivateSoundboardOwnerIndexProjectionPolicy.CreateProjection(
            Owner(ownerId), [older, newerArchived, newerActive]);

        Assert.Equal(
            [newerActive.CollectionId, newerArchived.CollectionId, older.CollectionId],
            projection.Soundboards.Select(item => item.CollectionId));
        Assert.Equal(PrivateSoundboardLifecycleStatus.Active, projection.Soundboards[0].LifecycleStatus);
        Assert.Equal(PrivateSoundboardLifecycleStatus.Archived, projection.Soundboards[1].LifecycleStatus);
    }

    [Fact]
    public void MutableDraftInputIsSnapshotted()
    {
        var ownerId = Guid.NewGuid();
        var drafts = new[] { Draft(ownerId, Guid.NewGuid(), Now) };

        var projection = PrivateSoundboardOwnerIndexProjectionPolicy.CreateProjection(Owner(ownerId), drafts);
        drafts[0] = Draft(ownerId, Guid.NewGuid(), Now.AddMinutes(1));

        Assert.Single(projection.Soundboards);
        Assert.NotEqual(drafts[0].CollectionId, projection.Soundboards[0].CollectionId);
    }

    [Fact]
    public void AnonymousNonOwnerAndMixedOwnerFailClosed()
    {
        var ownerId = Guid.NewGuid();
        var draft = Draft(ownerId, Guid.NewGuid(), Now);
        var anonymous = new PrivateSoundboardOwnerContext(1, CreatorProfileViewerKind.Anonymous, null);
        var mixed = new[] { draft, Draft(Guid.NewGuid(), Guid.NewGuid(), Now.AddMinutes(-1)) };

        Assert.Throws<InvalidOperationException>(() =>
            PrivateSoundboardOwnerIndexProjectionPolicy.CreateProjection(anonymous, [draft]));
        Assert.Throws<InvalidOperationException>(() =>
            PrivateSoundboardOwnerIndexProjectionPolicy.CreateProjection(Owner(Guid.NewGuid()), [draft]));
        Assert.Throws<InvalidOperationException>(() =>
            PrivateSoundboardOwnerIndexProjectionPolicy.CreateProjection(Owner(ownerId), mixed));
    }

    [Fact]
    public void EmptyDuplicateAndOversizedInputAreRejected()
    {
        var ownerId = Guid.NewGuid();
        var draft = Draft(ownerId, Guid.NewGuid(), Now);
        var oversized = Enumerable.Range(0, 101)
            .Select(index => Draft(ownerId, Guid.NewGuid(), Now.AddSeconds(-index)))
            .ToArray();

        Assert.Throws<ArgumentException>(() =>
            PrivateSoundboardOwnerIndexProjectionPolicy.CreateProjection(Owner(ownerId), []));
        Assert.Throws<ArgumentException>(() =>
            PrivateSoundboardOwnerIndexProjectionPolicy.CreateProjection(Owner(ownerId), [draft, draft]));
        Assert.Throws<ArgumentException>(() =>
            PrivateSoundboardOwnerIndexProjectionPolicy.CreateProjection(Owner(ownerId), oversized));
    }

    [Fact]
    public void IndexProjectionExcludesItemMediaAndDeliveryDetails()
    {
        var propertyNames = new[]
        {
            typeof(PrivateSoundboardOwnerIndexItem),
            typeof(PrivateSoundboardOwnerIndexProjection),
        }
        .SelectMany(type => type.GetProperties())
        .Select(property => property.Name)
        .ToArray();

        Assert.DoesNotContain(propertyNames, name =>
            ForbiddenIndexPropertyFragments.Any(
                fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void IndexDiagnosticsRedactCollectionAndName()
    {
        var ownerId = Guid.NewGuid();
        var draft = Draft(ownerId, Guid.NewGuid(), Now);
        var projection = PrivateSoundboardOwnerIndexProjectionPolicy.CreateProjection(Owner(ownerId), [draft]);
        var item = projection.Soundboards[0];

        Assert.DoesNotContain(item.CollectionId.ToString(), item.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(item.Name, item.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(item.CollectionId.ToString(), projection.ToString(), StringComparison.Ordinal);
    }

    private static PrivateSoundboardCollectionDraft Draft(
        Guid ownerId,
        Guid collectionId,
        DateTimeOffset updatedAt)
    {
        var item = new PrivateSoundboardItemReference(1, Guid.NewGuid(), MediaAssetType.SoundClip, 0)
        {
            ExpectedAssetRevision = 1,
        };
        return new(
            1,
            collectionId,
            ownerId,
            CollectionType.Soundboard,
            $"Sounds {collectionId:N}"[..20],
            null,
            ContentVisibility.Private,
            [item],
            1,
            Guid.NewGuid(),
            updatedAt.AddMinutes(-1),
            updatedAt);
    }

    private static PrivateSoundboardCollectionDraft Archive(PrivateSoundboardCollectionDraft draft) =>
        draft with
        {
            LifecycleStatus = PrivateSoundboardLifecycleStatus.Archived,
            LastLifecycleRequestId = Guid.NewGuid(),
            ArchivedAt = draft.UpdatedAt,
            Revision = draft.Revision + 1,
        };

    private static PrivateSoundboardOwnerContext Owner(Guid ownerId) =>
        new(1, CreatorProfileViewerKind.Authenticated, ownerId);
}
