using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed class PrivateMediaDerivedOutputManifestTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 22, 2, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(MediaAssetType.SoundClip)]
    [InlineData(MediaAssetType.VideoMeme)]
    public void CompleteAllowlistedManifestIsRecorded(MediaAssetType assetType)
    {
        var state = CompletedState(assetType);
        var manifest = Manifest(state);

        var result = PrivateMediaDerivedOutputTransition.Record(state, manifest);

        Assert.Equal(PrivateMediaDerivedOutputTransitionStatus.Applied, result.Status);
        Assert.Equal(manifest.Outputs, result.State!.Manifest!.Outputs);
        Assert.NotSame(manifest.Outputs, result.State.Manifest.Outputs);
    }

    [Fact]
    public void ExactReplayIsIdempotentConflictFailsAndStoredOutputsAreSnapshotted()
    {
        var state = CompletedState(MediaAssetType.SoundClip);
        var outputs = Manifest(state).Outputs.ToList();
        var manifest = Manifest(state) with { Outputs = outputs };
        var first = PrivateMediaDerivedOutputTransition.Record(state, manifest);

        var replay = PrivateMediaDerivedOutputTransition.Record(first.State!, manifest);
        var conflict = PrivateMediaDerivedOutputTransition.Record(
            first.State!, manifest with { ManifestId = Guid.NewGuid() });
        outputs[0] = outputs[0] with { ObservedSizeBytes = outputs[0].ObservedSizeBytes + 1 };

        Assert.Equal(PrivateMediaDerivedOutputTransitionStatus.Replayed, replay.Status);
        Assert.Equal(first.State, replay.State);
        Assert.Equal(PrivateMediaDerivedOutputTransitionStatus.ReplayConflict, conflict.Status);
        Assert.NotEqual(outputs[0], first.State!.Manifest!.Outputs[0]);
    }

    [Theory]
    [InlineData(PrivateMediaProcessingCompletionOutcome.Failed)]
    [InlineData(null)]
    public void MissingOrFailedProcessingCannotRecordManifest(
        PrivateMediaProcessingCompletionOutcome? completionOutcome)
    {
        var processing = ActiveProcessingState(MediaAssetType.SoundClip);
        if (completionOutcome.HasValue)
        {
            processing = Complete(processing, completionOutcome.Value);
        }

        var state = new PrivateMediaDerivedOutputState(1, processing, null);
        var completed = CompletedState(MediaAssetType.SoundClip);

        var result = PrivateMediaDerivedOutputTransition.Record(state, Manifest(completed));

        Assert.Equal(PrivateMediaDerivedOutputTransitionStatus.ProcessingNotCompleted, result.Status);
        Assert.Null(result.State);
    }

    [Theory]
    [InlineData(0, (int)PrivateMediaDerivedOutputTransitionStatus.TargetMismatch)]
    [InlineData(1, (int)PrivateMediaDerivedOutputTransitionStatus.TargetMismatch)]
    [InlineData(2, (int)PrivateMediaDerivedOutputTransitionStatus.RevisionConflict)]
    [InlineData(3, (int)PrivateMediaDerivedOutputTransitionStatus.ProfileMismatch)]
    [InlineData(4, (int)PrivateMediaDerivedOutputTransitionStatus.InvalidTimeline)]
    public void ManifestBindingMismatchFailsClosed(int mismatch, int expectedStatus)
    {
        var state = CompletedState(MediaAssetType.SoundClip);
        var manifest = Manifest(state);
        manifest = mismatch switch
        {
            0 => manifest with { JobId = Guid.NewGuid() },
            1 => manifest with { ReservationId = Guid.NewGuid() },
            2 => manifest with { ExpectedJobRevision = manifest.ExpectedJobRevision + 1 },
            3 => Manifest(state, PrivateMediaProcessingProfile.VideoMemeStandardV1),
            _ => manifest with { CreatedAt = state.Processing.Lease!.UpdatedAt.AddTicks(-1) },
        };

        var result = PrivateMediaDerivedOutputTransition.Record(state, manifest);

        Assert.Equal((PrivateMediaDerivedOutputTransitionStatus)expectedStatus, result.Status);
        Assert.Null(result.State);
    }

    [Fact]
    public void TotalOutputCannotExceedLeaseLimit()
    {
        var state = CompletedState(MediaAssetType.SoundClip);
        var manifest = Manifest(state);
        manifest = manifest with
        {
            Outputs = manifest.Outputs
                .Select(output => output with { ObservedSizeBytes = 400 })
                .ToArray(),
        };

        var result = PrivateMediaDerivedOutputTransition.Record(state, manifest);

        Assert.Equal(PrivateMediaDerivedOutputTransitionStatus.OutputLimitExceeded, result.Status);
        Assert.Null(result.State);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void MissingDuplicateOrWrongRolesAreInvalid(int invalidCase)
    {
        var state = CompletedState(MediaAssetType.SoundClip);
        var manifest = Manifest(state);
        var outputs = manifest.Outputs.ToArray();
        manifest = invalidCase switch
        {
            0 => manifest with { Outputs = outputs.Take(2).ToArray() },
            1 => manifest with { Outputs = [outputs[0], outputs[0], outputs[2]] },
            2 => manifest with
            {
                Outputs = [outputs[0], outputs[1], outputs[2] with { ObjectId = outputs[1].ObjectId }],
            },
            _ => manifest with
            {
                Outputs =
                [
                    outputs[0],
                    outputs[1],
                    outputs[2] with { Role = PrivateMediaDerivedOutputRole.Thumbnail },
                ],
            },
        };

        Assert.Throws<ArgumentException>(() =>
            PrivateMediaDerivedOutputContractValidator.Validate(manifest));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void InvalidOutputDescriptorIsRejected(int invalidCase)
    {
        var output = Output(PrivateMediaDerivedOutputRole.ProcessedAudio, 1);
        output = invalidCase switch
        {
            0 => output with { Role = PrivateMediaDerivedOutputRole.None },
            1 => output with { ObjectId = Guid.Empty },
            2 => output with { ObservedSizeBytes = 0 },
            _ => output with { ServerContentSha256 = new string('A', 64) },
        };

        Assert.Throws<ArgumentException>(() => PrivateMediaDerivedOutputContractValidator.Validate(output));
    }

    [Fact]
    public void PersistedManifestMustMatchCompletedLeaseAndOutputLimit()
    {
        var state = CompletedState(MediaAssetType.SoundClip);
        var manifest = Manifest(state);

        Assert.Throws<ArgumentException>(() =>
            PrivateMediaDerivedOutputContractValidator.Validate(
                state with { Manifest = manifest with { ExpectedJobRevision = 99 } }));
        Assert.Throws<ArgumentException>(() =>
            PrivateMediaDerivedOutputContractValidator.Validate(
                state with
                {
                    Manifest = manifest with
                    {
                        Outputs = manifest.Outputs
                            .Select(output => output with { ObservedSizeBytes = 400 })
                            .ToArray(),
                    },
                }));
    }

    [Fact]
    public void ClientCommandsExposeNoOutputManifestSurfaceAndDiagnosticsAreRedacted()
    {
        var state = CompletedState(MediaAssetType.SoundClip);
        var manifest = Manifest(state);
        var clientMediaCommandProperties = typeof(PrivateMediaUploadIntent).Assembly
            .GetTypes()
            .Where(type => type.Name.Contains("Media", StringComparison.Ordinal) &&
                           type.Name.EndsWith("Command", StringComparison.Ordinal))
            .SelectMany(type => type.GetProperties())
            .Select(property => property.Name)
            .ToArray();
        var contractProperties = new[]
        {
            typeof(PrivateMediaDerivedOutput),
            typeof(PrivateMediaDerivedOutputManifest),
            typeof(PrivateMediaDerivedOutputState),
        }
        .SelectMany(type => type.GetProperties())
        .Select(property => property.Name)
        .ToArray();

        Assert.DoesNotContain(clientMediaCommandProperties, name =>
            name.Contains("OutputRole", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("ContentSha", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(contractProperties, name =>
            name.Contains("Path", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Url", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Codec", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("ObjectKey", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(manifest.ManifestId.ToString(), manifest.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(
            manifest.Outputs[0].ServerContentSha256,
            manifest.Outputs[0].ToString(),
            StringComparison.Ordinal);
    }

    private static PrivateMediaDerivedOutputManifest Manifest(
        PrivateMediaDerivedOutputState state,
        PrivateMediaProcessingProfile? profileOverride = null)
    {
        var lease = state.Processing.Lease!;
        var profile = profileOverride ?? lease.Profile;
        var roles = profile == PrivateMediaProcessingProfile.SoundClipStandardV1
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
        return new(
            1,
            Guid.NewGuid(),
            lease.JobId,
            lease.ReservationId,
            lease.Revision,
            profile,
            roles.Select((role, index) => Output(role, index + 1)).ToArray(),
            lease.UpdatedAt.AddMinutes(1));
    }

    private static PrivateMediaDerivedOutput Output(PrivateMediaDerivedOutputRole role, int salt) =>
        new(1, role, Guid.NewGuid(), 100, new string((char)('a' + salt), 64));

    private static PrivateMediaDerivedOutputState CompletedState(MediaAssetType assetType)
    {
        var processing = Complete(
            ActiveProcessingState(assetType),
            PrivateMediaProcessingCompletionOutcome.Succeeded);
        return new(1, processing, Manifest: null);
    }

    private static PrivateMediaProcessingState Complete(
        PrivateMediaProcessingState state,
        PrivateMediaProcessingCompletionOutcome outcome)
    {
        var lease = state.Lease!;
        return PrivateMediaProcessingTransition.Complete(
            state,
            new(1, lease.JobId, lease.ReservationId, 1, 1, outcome, lease.CreatedAt.AddMinutes(1))).State!;
    }

    private static PrivateMediaProcessingState ActiveProcessingState(MediaAssetType assetType)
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
        var createdAt = Now.AddMinutes(4);
        var lease = new PrivateMediaProcessingLease(
            1, Guid.NewGuid(), reservation.ReservationId, ownerId, 2,
            receipt.QuarantineObjectId, metadata.ExtractedAt,
            PrivateMediaProcessingTransition.RequiredProfile(assetType), limits,
            PrivateMediaProcessingLeaseStatus.Active, 1, 1,
            createdAt, createdAt, createdAt.AddSeconds(limits.LeaseDurationSeconds));
        return PrivateMediaProcessingTransition.Create(processing, lease).State!;
    }
}
