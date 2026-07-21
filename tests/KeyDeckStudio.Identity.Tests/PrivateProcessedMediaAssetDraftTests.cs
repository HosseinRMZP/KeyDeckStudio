using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed partial class PrivateProcessedMediaAssetDraftTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 22, 3, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(MediaAssetType.SoundClip)]
    [InlineData(MediaAssetType.VideoMeme)]
    public void ValidDraftStartsPrivatePendingAtRevisionOne(MediaAssetType assetType)
    {
        var state = PendingState(assetType);
        var draft = Draft(state);

        var result = PrivateProcessedMediaAssetDraftTransition.Create(state, draft);

        Assert.Equal(PrivateProcessedMediaAssetDraftTransitionStatus.Applied, result.Status);
        Assert.Equal(ContentVisibility.Private, result.State!.Draft!.Visibility);
        Assert.Equal(MediaModerationStatus.Pending, result.State.Draft.ModerationStatus);
        Assert.Equal(1, result.State.Draft.Revision);
        Assert.NotSame(draft.OutputReferences, result.State.Draft.OutputReferences);
    }

    [Theory]
    [InlineData(ContentVisibility.Unlisted, MediaModerationStatus.Pending)]
    [InlineData(ContentVisibility.Public, MediaModerationStatus.Pending)]
    [InlineData(ContentVisibility.Private, MediaModerationStatus.Approved)]
    [InlineData(ContentVisibility.Private, MediaModerationStatus.Processing)]
    public void DraftCannotStartVisibleOrModerated(
        ContentVisibility visibility,
        MediaModerationStatus moderationStatus)
    {
        var state = PendingState(MediaAssetType.SoundClip);

        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaAssetDraftContractValidator.Validate(
                Draft(state) with { Visibility = visibility, ModerationStatus = moderationStatus }));
    }

    [Fact]
    public void ExactReplayIgnoresReferenceOrderAndConflictFailsClosed()
    {
        var state = PendingState(MediaAssetType.SoundClip);
        var references = Draft(state).OutputReferences.ToList();
        var draft = Draft(state) with { OutputReferences = references };
        var first = PrivateProcessedMediaAssetDraftTransition.Create(state, draft);

        var replay = PrivateProcessedMediaAssetDraftTransition.Create(
            first.State!, draft with { OutputReferences = references.AsEnumerable().Reverse().ToArray() });
        var conflict = PrivateProcessedMediaAssetDraftTransition.Create(
            first.State!, draft with { AssetId = Guid.NewGuid() });
        references[0] = references[0] with { ObjectId = Guid.NewGuid() };

        Assert.Equal(PrivateProcessedMediaAssetDraftTransitionStatus.Replayed, replay.Status);
        Assert.Equal(first.State, replay.State);
        Assert.Equal(PrivateProcessedMediaAssetDraftTransitionStatus.ReplayConflict, conflict.Status);
        Assert.NotEqual(references[0], first.State!.Draft!.OutputReferences[0]);
    }

    [Fact]
    public void MissingManifestCannotCreateDraft()
    {
        var valid = PendingState(MediaAssetType.SoundClip);
        var state = valid with
        {
            DerivedOutputs = valid.DerivedOutputs with { Manifest = null },
        };

        var result = PrivateProcessedMediaAssetDraftTransition.Create(state, Draft(valid));

        Assert.Equal(PrivateProcessedMediaAssetDraftTransitionStatus.ManifestMissing, result.Status);
        Assert.Null(result.State);
    }

    [Theory]
    [InlineData(0, (int)PrivateProcessedMediaAssetDraftTransitionStatus.TargetMismatch)]
    [InlineData(1, (int)PrivateProcessedMediaAssetDraftTransitionStatus.TargetMismatch)]
    [InlineData(2, (int)PrivateProcessedMediaAssetDraftTransitionStatus.TargetMismatch)]
    [InlineData(3, (int)PrivateProcessedMediaAssetDraftTransitionStatus.TargetMismatch)]
    [InlineData(4, (int)PrivateProcessedMediaAssetDraftTransitionStatus.RevisionConflict)]
    [InlineData(5, (int)PrivateProcessedMediaAssetDraftTransitionStatus.OutputMismatch)]
    public void ExactBindingMismatchFailsClosed(int mismatch, int expectedStatus)
    {
        var state = PendingState(MediaAssetType.SoundClip);
        var draft = Draft(state);
        draft = mismatch switch
        {
            0 => draft with { UserAccountId = Guid.NewGuid() },
            1 => Draft(state, MediaAssetType.VideoMeme),
            2 => draft with { ExpectedManifestId = Guid.NewGuid() },
            3 => draft with { ExpectedManifestCreatedAt = draft.ExpectedManifestCreatedAt.AddTicks(1) },
            4 => draft with { ExpectedJobRevision = draft.ExpectedJobRevision + 1 },
            _ => draft with
            {
                OutputReferences = draft.OutputReferences
                    .Select((reference, index) => index == 0
                        ? reference with { ObjectId = Guid.NewGuid() }
                        : reference)
                    .ToArray(),
            },
        };

        var result = PrivateProcessedMediaAssetDraftTransition.Create(state, draft);

        Assert.Equal((PrivateProcessedMediaAssetDraftTransitionStatus)expectedStatus, result.Status);
        Assert.Null(result.State);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void MissingOrDuplicateOutputReferencesAreInvalid(int invalidCase)
    {
        var state = PendingState(MediaAssetType.SoundClip);
        var draft = Draft(state);
        var references = draft.OutputReferences.ToArray();
        draft = invalidCase switch
        {
            0 => draft with { OutputReferences = references.Take(2).ToArray() },
            1 => draft with { OutputReferences = [references[0], references[0], references[2]] },
            2 => draft with
            {
                OutputReferences =
                    [references[0], references[1], references[2] with { ObjectId = references[1].ObjectId }],
            },
            _ => draft with
            {
                OutputReferences =
                    [references[0], references[1], references[2] with { Role = PrivateMediaDerivedOutputRole.Thumbnail }],
            },
        };

        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaAssetDraftContractValidator.Validate(draft));
    }

    [Fact]
    public void CreationRequiresInitialRevisionAndValidTimeline()
    {
        var state = PendingState(MediaAssetType.SoundClip);
        var draft = Draft(state);

        var stale = PrivateProcessedMediaAssetDraftTransition.Create(
            state, draft with { Revision = 2 });
        var early = PrivateProcessedMediaAssetDraftTransition.Create(
            state, draft with
            {
                CreatedAt = draft.ExpectedManifestCreatedAt.AddTicks(-1),
                UpdatedAt = draft.ExpectedManifestCreatedAt.AddTicks(-1),
            });

        Assert.Equal(PrivateProcessedMediaAssetDraftTransitionStatus.InvalidState, stale.Status);
        Assert.Equal(PrivateProcessedMediaAssetDraftTransitionStatus.InvalidState, early.Status);
    }

    [Fact]
    public void PersistedDraftMustMatchManifestOwnerTypeAndReferences()
    {
        var state = PendingState(MediaAssetType.SoundClip);
        var draft = Draft(state);

        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaAssetDraftContractValidator.Validate(
                state with { Draft = draft with { UserAccountId = Guid.NewGuid() } }));
        Assert.Throws<ArgumentException>(() =>
            PrivateProcessedMediaAssetDraftContractValidator.Validate(
                state with
                {
                    Draft = draft with
                    {
                        OutputReferences = draft.OutputReferences
                            .Select((reference, index) => index == 0
                                ? reference with { ObjectId = Guid.NewGuid() }
                                : reference)
                            .ToArray(),
                    },
                }));
    }

    [Fact]
    public void DraftHasNoPublicDeliveryCountersOrClientProcessingFacts()
    {
        var state = PendingState(MediaAssetType.SoundClip);
        var draft = Draft(state);
        var propertyNames = new[]
        {
            typeof(PrivateProcessedMediaOutputReference),
            typeof(PrivateProcessedMediaAssetDraft),
            typeof(PrivateProcessedMediaAssetDraftState),
        }
        .SelectMany(type => type.GetProperties())
        .Select(property => property.Name)
        .ToArray();

        Assert.DoesNotContain(propertyNames, name =>
            name.Contains("Url", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Path", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Published", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("DownloadCount", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("LikeCount", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("ContentSha", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("DetectedMime", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(draft.AssetId.ToString(), draft.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(draft.UserAccountId.ToString(), state.ToString(), StringComparison.Ordinal);
    }

    private static PrivateProcessedMediaAssetDraft Draft(
        PrivateProcessedMediaAssetDraftState state,
        MediaAssetType? assetTypeOverride = null)
    {
        var manifest = state.DerivedOutputs.Manifest!;
        var reservation = state.DerivedOutputs.Processing.Metadata.Inspection.Completion.Reservation;
        var assetType = assetTypeOverride ?? reservation.Intent.AssetType;
        IReadOnlyList<PrivateProcessedMediaOutputReference> references;
        if (assetType == reservation.Intent.AssetType)
        {
            references = manifest.Outputs
                .Select(output => new PrivateProcessedMediaOutputReference(1, output.Role, output.ObjectId))
                .ToArray();
        }
        else
        {
            var roles = new[]
            {
                PrivateMediaDerivedOutputRole.ProcessedVideo,
                PrivateMediaDerivedOutputRole.VideoPreview,
                PrivateMediaDerivedOutputRole.Thumbnail,
            };
            references = roles
                .Select(role => new PrivateProcessedMediaOutputReference(1, role, Guid.NewGuid()))
                .ToArray();
        }

        var createdAt = manifest.CreatedAt.AddMinutes(1);
        return new(
            1,
            Guid.NewGuid(),
            reservation.Intent.UserAccountId,
            assetType,
            manifest.ManifestId,
            manifest.CreatedAt,
            manifest.ExpectedJobRevision,
            references,
            ContentVisibility.Private,
            MediaModerationStatus.Pending,
            1,
            createdAt,
            createdAt);
    }

    private static PrivateProcessedMediaAssetDraftState PendingState(MediaAssetType assetType)
    {
        var ownerId = Guid.NewGuid();
        var isAudio = assetType == MediaAssetType.SoundClip;
        var intent = new PrivateMediaUploadIntent(
            1, Guid.NewGuid(), ownerId, assetType, ContentVisibility.Private, 100,
            isAudio ? "audio/mpeg" : "video/mp4", isAudio ? ".mp3" : ".mp4", Now);
        var reservation = new PrivateMediaUploadReservation(
            1, Guid.NewGuid(), intent, PrivateMediaUploadReservationStatus.Active,
            1, Now, Now, Now.AddMinutes(10));
        var completion = PrivateMediaUploadQuarantineCompletionTransition.Complete(
            new(1, reservation, null),
            new(1, reservation.ReservationId, ownerId, 1, Guid.NewGuid(), 100,
                new string('a', 64), Now.AddMinutes(1)));
        var receipt = completion.Aggregate!.QuarantineCompletion!;
        var inspection = PrivateMediaUploadQuarantineInspectionTransition.Inspect(
            new(1, completion.Aggregate, null),
            new(1, reservation.ReservationId, ownerId, 2, receipt.QuarantineObjectId,
                intent.DeclaredMimeType, true, PrivateMediaMalwareInspectionOutcome.Clean,
                PrivateMediaDecodeInspectionOutcome.Valid, Now.AddMinutes(2)));
        var metadataState = new PrivateMediaUploadMetadataState(1, inspection.State!, null);
        var metadata = new PrivateMediaUploadMetadataFacts(
            1, reservation.ReservationId, ownerId, 2, receipt.QuarantineObjectId,
            inspection.State!.InspectionFacts!.InspectedAt,
            isAudio ? 60_000 : 30_000, 1, isAudio ? 0 : 1,
            isAudio ? null : 1920, isAudio ? null : 1080, Now.AddMinutes(3));
        var recorded = PrivateMediaUploadMetadataTransition.Record(metadataState, metadata);
        var processing = new PrivateMediaProcessingState(1, recorded.State!, null);
        var limits = new PrivateMediaProcessingResourceLimits(
            1, 120, 512L * 1024 * 1024, 1000, 2, 300);
        var leaseCreatedAt = Now.AddMinutes(4);
        var lease = new PrivateMediaProcessingLease(
            1, Guid.NewGuid(), reservation.ReservationId, ownerId, 2,
            receipt.QuarantineObjectId, metadata.ExtractedAt,
            PrivateMediaProcessingTransition.RequiredProfile(assetType), limits,
            PrivateMediaProcessingLeaseStatus.Active, 1, 1,
            leaseCreatedAt, leaseCreatedAt, leaseCreatedAt.AddSeconds(limits.LeaseDurationSeconds));
        var active = PrivateMediaProcessingTransition.Create(processing, lease).State!;
        var completed = PrivateMediaProcessingTransition.Complete(
            active,
            new(1, lease.JobId, lease.ReservationId, 1, 1,
                PrivateMediaProcessingCompletionOutcome.Succeeded, leaseCreatedAt.AddMinutes(1))).State!;
        var roles = isAudio
            ? new[]
            {
                PrivateMediaDerivedOutputRole.ProcessedAudio,
                PrivateMediaDerivedOutputRole.AudioPreview,
                PrivateMediaDerivedOutputRole.Waveform,
            }
            :
            [
                PrivateMediaDerivedOutputRole.ProcessedVideo,
                PrivateMediaDerivedOutputRole.VideoPreview,
                PrivateMediaDerivedOutputRole.Thumbnail,
            ];
        var manifest = new PrivateMediaDerivedOutputManifest(
            1, Guid.NewGuid(), lease.JobId, lease.ReservationId, 2, lease.Profile,
            roles.Select((role, index) =>
                new PrivateMediaDerivedOutput(1, role, Guid.NewGuid(), 100, new string((char)('a' + index), 64)))
                .ToArray(),
            completed.Lease!.UpdatedAt.AddMinutes(1));
        var outputState = PrivateMediaDerivedOutputTransition.Record(
            new(1, completed, null),
            manifest).State!;
        return new(1, outputState, Draft: null);
    }
}
