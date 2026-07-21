using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed partial class PrivateProcessedMediaAssetDraftTests
{
    [Fact]
    public void AuthenticatedOwnerCanUpdateOnlyEditableMetadata()
    {
        var state = MetadataState();
        var draft = state.DraftState.Draft!;
        var tags = new List<string> { "گیمینگ", "alert" };
        var command = UpdateCommand(draft, Metadata(tags));

        var result = PrivateProcessedMediaMetadataTransition.Update(state, Owner(draft), command);
        tags[0] = "changed";

        Assert.Equal(PrivateProcessedMediaMetadataTransitionStatus.Applied, result.Status);
        Assert.Equal(2, result.State!.DraftState.Draft!.Revision);
        Assert.Equal(command.UpdatedAt, result.State.DraftState.Draft.UpdatedAt);
        Assert.Equal(["alert", "گیمینگ"], result.State.Metadata!.Tags);
        Assert.Equal(draft.OutputReferences, result.State.DraftState.Draft.OutputReferences);
        Assert.Equal(ContentVisibility.Private, result.State.DraftState.Draft.Visibility);
        Assert.Equal(MediaModerationStatus.Pending, result.State.DraftState.Draft.ModerationStatus);
    }

    [Fact]
    public void ExactReplayIsStructuralAndConflictingReplayFailsClosed()
    {
        var state = MetadataState();
        var draft = state.DraftState.Draft!;
        var command = UpdateCommand(draft, Metadata(["گیمینگ", "alert"]));
        var applied = PrivateProcessedMediaMetadataTransition.Update(state, Owner(draft), command);

        var replay = PrivateProcessedMediaMetadataTransition.Update(
            applied.State!, Owner(draft), command with { Metadata = Metadata(["alert", "گیمینگ"]) });
        var conflict = PrivateProcessedMediaMetadataTransition.Update(
            applied.State!, Owner(draft), command with { Metadata = Metadata(["different"]) });

        Assert.Equal(PrivateProcessedMediaMetadataTransitionStatus.Replayed, replay.Status);
        Assert.Same(applied.State, replay.State);
        Assert.Equal(PrivateProcessedMediaMetadataTransitionStatus.ReplayConflict, conflict.Status);
        Assert.Null(conflict.State);
    }

    [Fact]
    public void AnonymousNonOwnerAndClaimMismatchCannotEdit()
    {
        var state = MetadataState();
        var draft = state.DraftState.Draft!;
        var command = UpdateCommand(draft, Metadata());
        var anonymous = new PrivateProcessedMediaMetadataOwnerContext(1, CreatorProfileViewerKind.Anonymous, null);
        var other = new PrivateProcessedMediaMetadataOwnerContext(1, CreatorProfileViewerKind.Authenticated, Guid.NewGuid());

        Assert.Equal(
            PrivateProcessedMediaMetadataTransitionStatus.NotOwner,
            PrivateProcessedMediaMetadataTransition.Update(state, anonymous, command).Status);
        Assert.Equal(
            PrivateProcessedMediaMetadataTransitionStatus.NotOwner,
            PrivateProcessedMediaMetadataTransition.Update(state, other, command).Status);
        Assert.Equal(
            PrivateProcessedMediaMetadataTransitionStatus.NotOwner,
            PrivateProcessedMediaMetadataTransition.Update(
                state, Owner(draft), command with { UserAccountId = Guid.NewGuid() }).Status);
    }

    [Fact]
    public void TargetRevisionAndTimelineMismatchesFailClosed()
    {
        var state = MetadataState();
        var draft = state.DraftState.Draft!;
        var command = UpdateCommand(draft, Metadata());

        Assert.Equal(
            PrivateProcessedMediaMetadataTransitionStatus.TargetMismatch,
            PrivateProcessedMediaMetadataTransition.Update(
                state, Owner(draft), command with { AssetId = Guid.NewGuid() }).Status);
        Assert.Equal(
            PrivateProcessedMediaMetadataTransitionStatus.RevisionConflict,
            PrivateProcessedMediaMetadataTransition.Update(
                state, Owner(draft), command with { ExpectedDraftRevision = draft.Revision + 1 }).Status);
        Assert.Equal(
            PrivateProcessedMediaMetadataTransitionStatus.InvalidState,
            PrivateProcessedMediaMetadataTransition.Update(
                state, Owner(draft), command with { UpdatedAt = draft.UpdatedAt }).Status);
    }

    [Theory]
    [InlineData("", "valid")]
    [InlineData(" title", "valid")]
    [InlineData("title", "Upper")]
    [InlineData("title", "two words")]
    [InlineData("title", "emoji🎮")]
    public void MalformedTextOrTagsAreRejected(string title, string tag)
    {
        var metadata = Metadata([tag]) with { Title = title };

        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaEditableMetadataContractValidator.Validate(metadata));
    }

    [Fact]
    public void DuplicateExcessiveAndNonNormalizedTagsAreRejected()
    {
        var duplicate = Metadata(["same", "same"]);
        var excessive = Metadata(Enumerable.Range(0, 9).Select(index => $"tag{index}").ToArray());
        var decomposed = Metadata(["e\u0301"]);

        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaEditableMetadataContractValidator.Validate(duplicate));
        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaEditableMetadataContractValidator.Validate(excessive));
        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaEditableMetadataContractValidator.Validate(decomposed));
    }

    [Theory]
    [InlineData(PrivateProcessedMediaSourceDeclaration.Unspecified, PrivateProcessedMediaLicenseType.Unspecified)]
    [InlineData(PrivateProcessedMediaSourceDeclaration.OriginalWork, PrivateProcessedMediaLicenseType.LicensedUse)]
    [InlineData(PrivateProcessedMediaSourceDeclaration.LicensedThirdParty, PrivateProcessedMediaLicenseType.AllRightsReserved)]
    [InlineData(PrivateProcessedMediaSourceDeclaration.PublicDomain, PrivateProcessedMediaLicenseType.CreativeCommonsAttribution)]
    public void MissingOrMismatchedSourceAndLicenseAreRejected(
        PrivateProcessedMediaSourceDeclaration source,
        PrivateProcessedMediaLicenseType license)
    {
        var metadata = Metadata() with { SourceDeclaration = source, LicenseType = license };

        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaEditableMetadataContractValidator.Validate(metadata));
    }

    [Fact]
    public void MissingCategoryIsRejected()
    {
        var metadata = Metadata() with { Category = PrivateProcessedMediaCategory.None };

        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaEditableMetadataContractValidator.Validate(metadata));
    }

    [Fact]
    public void MetadataCommandCannotChangeProcessingModerationOrDeliveryFacts()
    {
        var propertyNames = typeof(UpdatePrivateProcessedMediaMetadataCommand)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();
        var forbiddenFragments = new[]
        {
            "Output", "Visibility", "Moderation", "Duration", "Mime", "Sha", "LikeCount", "DownloadCount", "Path", "Url",
        };

        Assert.DoesNotContain(propertyNames, name =>
            forbiddenFragments.Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void DiagnosticsRedactOwnerTextAndTags()
    {
        var state = MetadataState();
        var draft = state.DraftState.Draft!;
        var metadata = Metadata(["secret-tag"]);
        var command = UpdateCommand(draft, metadata);

        Assert.DoesNotContain(metadata.Title, metadata.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("secret-tag", metadata.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(draft.UserAccountId.ToString(), Owner(draft).ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(draft.AssetId.ToString(), command.ToString(), StringComparison.Ordinal);
    }

    private static PrivateProcessedMediaMetadataState MetadataState()
    {
        var pending = PendingState(MediaAssetType.SoundClip);
        var created = PrivateProcessedMediaAssetDraftTransition.Create(pending, Draft(pending));
        return new(1, created.State!, null);
    }

    private static PrivateProcessedMediaMetadataOwnerContext Owner(PrivateProcessedMediaAssetDraft draft) =>
        new(1, CreatorProfileViewerKind.Authenticated, draft.UserAccountId);

    private static UpdatePrivateProcessedMediaMetadataCommand UpdateCommand(
        PrivateProcessedMediaAssetDraft draft,
        PrivateProcessedMediaEditableMetadata metadata) =>
        new(1, draft.AssetId, draft.UserAccountId, draft.Revision, metadata, draft.UpdatedAt.AddMinutes(1));

    private static PrivateProcessedMediaEditableMetadata Metadata(IReadOnlyList<string>? tags = null) =>
        new(
            1,
            "Gaming alert",
            "A bounded owner description.",
            PrivateProcessedMediaCategory.Gaming,
            tags ?? ["gaming"],
            PrivateProcessedMediaSourceDeclaration.OriginalWork,
            PrivateProcessedMediaLicenseType.AllRightsReserved);
}
