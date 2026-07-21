using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed class PrivateSoundboardOwnerProjectionTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 22, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ExactOwnerReceivesOrderedAvailableItemsAndInputsAreSnapshotted()
    {
        var ownerId = Guid.NewGuid();
        var state = State(ownerId);
        var decision = PrivateSoundboardOwnerProjectionPolicy.Authorize(state, Owner(ownerId));
        var assets = Assets(state.Draft!).ToArray();

        var projection = PrivateSoundboardOwnerProjectionPolicy.CreateProjection(decision, state, assets);
        assets[0] = assets[0] with { Revision = 99 };

        Assert.True(decision.Allowed);
        Assert.Equal([0, 1], projection.Items.Select(item => item.Position));
        Assert.All(projection.Items, item =>
            Assert.Equal(PrivateSoundboardItemAvailability.Available, item.Availability));
    }

    [Fact]
    public void AnonymousAndNonOwnerAreDeniedAndCannotProject()
    {
        var ownerId = Guid.NewGuid();
        var state = State(ownerId);
        var anonymous = PrivateSoundboardOwnerProjectionPolicy.Authorize(
            state, new(1, CreatorProfileViewerKind.Anonymous, null));
        var other = PrivateSoundboardOwnerProjectionPolicy.Authorize(state, Owner(Guid.NewGuid()));

        Assert.False(anonymous.Allowed);
        Assert.False(other.Allowed);
        Assert.Throws<InvalidOperationException>(() =>
            PrivateSoundboardOwnerProjectionPolicy.CreateProjection(anonymous, state, []));
        Assert.Throws<InvalidOperationException>(() =>
            PrivateSoundboardOwnerProjectionPolicy.CreateProjection(other, state, []));
    }

    [Fact]
    public void StaleOrRetargetedDecisionFailsClosed()
    {
        var ownerId = Guid.NewGuid();
        var state = State(ownerId);
        var decision = PrivateSoundboardOwnerProjectionPolicy.Authorize(state, Owner(ownerId));
        var changed = state with { Draft = state.Draft! with { Revision = state.Draft.Revision + 1 } };

        Assert.Throws<InvalidOperationException>(() =>
            PrivateSoundboardOwnerProjectionPolicy.CreateProjection(decision, changed, []));
        Assert.Throws<InvalidOperationException>(() =>
            PrivateSoundboardOwnerProjectionPolicy.CreateProjection(
                decision with { CollectionId = Guid.NewGuid() }, state, []));
    }

    [Fact]
    public void ChangedOrMissingAssetIsProjectedUnavailable()
    {
        var ownerId = Guid.NewGuid();
        var state = State(ownerId);
        var decision = PrivateSoundboardOwnerProjectionPolicy.Authorize(state, Owner(ownerId));
        var baseline = Assets(state.Draft!).ToArray();
        var variants = new[]
        {
            baseline[0] with { Revision = baseline[0].Revision + 1 },
            baseline[0] with { UserAccountId = Guid.NewGuid() },
            baseline[0] with { AssetType = MediaAssetType.VideoMeme },
            baseline[0] with { Visibility = ContentVisibility.Removed },
            baseline[0] with { ModerationStatus = MediaModerationStatus.Rejected },
        };

        foreach (var variant in variants)
        {
            var projection = PrivateSoundboardOwnerProjectionPolicy.CreateProjection(
                decision, state, [variant, baseline[1]]);
            Assert.Equal(PrivateSoundboardItemAvailability.Unavailable, projection.Items[0].Availability);
            Assert.Equal(PrivateSoundboardItemAvailability.Available, projection.Items[1].Availability);
        }

        var missing = PrivateSoundboardOwnerProjectionPolicy.CreateProjection(
            decision, state, [baseline[1]]);
        Assert.Equal(PrivateSoundboardItemAvailability.Unavailable, missing.Items[0].Availability);
    }

    [Fact]
    public void DuplicateOrOutOfScopeCurrentEvidenceFailsClosed()
    {
        var ownerId = Guid.NewGuid();
        var state = State(ownerId);
        var decision = PrivateSoundboardOwnerProjectionPolicy.Authorize(state, Owner(ownerId));
        var assets = Assets(state.Draft!).ToArray();
        var unknown = assets[0] with { AssetId = Guid.NewGuid() };

        Assert.Throws<InvalidOperationException>(() =>
            PrivateSoundboardOwnerProjectionPolicy.CreateProjection(
                decision, state, [assets[0], assets[0]]));
        Assert.Throws<InvalidOperationException>(() =>
            PrivateSoundboardOwnerProjectionPolicy.CreateProjection(decision, state, [unknown]));
    }

    [Fact]
    public void ProjectionExcludesInternalEvidenceAndDeliveryAuthority()
    {
        var propertyNames = new[]
        {
            typeof(PrivateSoundboardOwnerItemProjection),
            typeof(PrivateSoundboardOwnerProjection),
        }
        .SelectMany(type => type.GetProperties())
        .Select(property => property.Name)
        .ToArray();
        var forbidden = new[]
        {
            "Owner", "Revision", "Moderation", "Visibility", "Output", "Bytes", "Path",
            "Url", "Credential", "Token", "Play", "Action", "Command", "Reason",
        };

        Assert.DoesNotContain(propertyNames, name =>
            forbidden.Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void ProjectionDiagnosticsRedactIdsAndText()
    {
        var ownerId = Guid.NewGuid();
        var state = State(ownerId);
        var decision = PrivateSoundboardOwnerProjectionPolicy.Authorize(state, Owner(ownerId));
        var projection = PrivateSoundboardOwnerProjectionPolicy.CreateProjection(
            decision, state, Assets(state.Draft!));

        Assert.DoesNotContain(ownerId.ToString(), decision.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(projection.CollectionId.ToString(), projection.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(projection.Name, projection.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(projection.Items[0].AssetId.ToString(), projection.Items[0].ToString(), StringComparison.Ordinal);
    }

    private static PrivateSoundboardCollectionDraftState State(Guid ownerId)
    {
        var items = new[]
        {
            Item(position: 0, revision: 2),
            Item(position: 1, revision: 4),
        };
        return new(
            1,
            new(
                1,
                Guid.NewGuid(),
                ownerId,
                CollectionType.Soundboard,
                "Private sounds",
                "Owner only.",
                ContentVisibility.Private,
                items,
                3,
                Guid.NewGuid(),
                Now.AddMinutes(-1),
                Now));
    }

    private static PrivateSoundboardItemReference Item(int position, long revision) =>
        new(1, Guid.NewGuid(), MediaAssetType.SoundClip, position)
        {
            ExpectedAssetRevision = revision,
        };

    private static PrivateSoundboardOwnerContext Owner(Guid ownerId) =>
        new(1, CreatorProfileViewerKind.Authenticated, ownerId);

    private static PrivateSoundboardCurrentAssetSnapshot[] Assets(
        PrivateSoundboardCollectionDraft draft) =>
        draft.Items.Select(item => new PrivateSoundboardCurrentAssetSnapshot(
            1,
            item.AssetId,
            draft.UserAccountId,
            MediaAssetType.SoundClip,
            item.ExpectedAssetRevision,
            ContentVisibility.Private,
            MediaModerationStatus.Pending))
        .ToArray();
}
