using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed class PrivateMediaProcessingLeaseTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 22, 1, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(MediaAssetType.SoundClip, PrivateMediaProcessingProfile.SoundClipStandardV1)]
    [InlineData(MediaAssetType.VideoMeme, PrivateMediaProcessingProfile.VideoMemeStandardV1)]
    public void AllowlistedProfileCreatesBoundedLease(
        MediaAssetType assetType,
        PrivateMediaProcessingProfile profile)
    {
        var state = PendingState(assetType);
        var lease = ProposedLease(state, profile);

        var result = PrivateMediaProcessingTransition.Create(state, lease);

        Assert.Equal(PrivateMediaProcessingTransitionStatus.Applied, result.Status);
        Assert.Equal(lease, result.State!.Lease);
        Assert.Equal(PrivateMediaProcessingLeaseStatus.Active, result.State.Lease!.Status);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void MissingOrRejectedMetadataCannotCreateLease(int metadataCase)
    {
        var valid = PendingState(MediaAssetType.SoundClip);
        var state = metadataCase == 0
            ? valid with { Metadata = valid.Metadata with { MetadataFacts = null } }
            : valid with
            {
                Metadata = valid.Metadata with
                {
                    MetadataFacts = valid.Metadata.MetadataFacts! with
                    {
                        DurationMilliseconds =
                            PrivateMediaUploadMetadataLimits.MaximumSoundClipDurationMilliseconds + 1,
                    },
                },
            };

        var result = PrivateMediaProcessingTransition.Create(
            state,
            ProposedLease(valid, PrivateMediaProcessingProfile.SoundClipStandardV1));

        Assert.Equal(PrivateMediaProcessingTransitionStatus.MetadataNotAccepted, result.Status);
        Assert.Null(result.State);
    }

    [Fact]
    public void ExactCreationReplayReturnsCurrentStateAndConflictFailsClosed()
    {
        var state = PendingState(MediaAssetType.SoundClip);
        var lease = ProposedLease(state, PrivateMediaProcessingProfile.SoundClipStandardV1);
        var first = PrivateMediaProcessingTransition.Create(state, lease);

        var replay = PrivateMediaProcessingTransition.Create(first.State!, lease);
        var conflict = PrivateMediaProcessingTransition.Create(
            first.State!, lease with { JobId = Guid.NewGuid() });
        var forgedTerminal = PrivateMediaProcessingTransition.Create(
            first.State!, lease with { Status = PrivateMediaProcessingLeaseStatus.Completed });

        Assert.Equal(PrivateMediaProcessingTransitionStatus.Replayed, replay.Status);
        Assert.Equal(first.State, replay.State);
        Assert.Equal(PrivateMediaProcessingTransitionStatus.ReplayConflict, conflict.Status);
        Assert.Null(conflict.State);
        Assert.Equal(PrivateMediaProcessingTransitionStatus.InvalidState, forgedTerminal.Status);
    }

    [Theory]
    [InlineData(0, (int)PrivateMediaProcessingTransitionStatus.TargetMismatch)]
    [InlineData(1, (int)PrivateMediaProcessingTransitionStatus.TargetMismatch)]
    [InlineData(2, (int)PrivateMediaProcessingTransitionStatus.TargetMismatch)]
    [InlineData(3, (int)PrivateMediaProcessingTransitionStatus.TargetMismatch)]
    [InlineData(4, (int)PrivateMediaProcessingTransitionStatus.RevisionConflict)]
    [InlineData(5, (int)PrivateMediaProcessingTransitionStatus.ProfileMismatch)]
    public void CreationBindingMismatchFailsClosed(
        int mismatch,
        int expectedStatus)
    {
        var state = PendingState(MediaAssetType.SoundClip);
        var lease = ProposedLease(state, PrivateMediaProcessingProfile.SoundClipStandardV1);
        lease = mismatch switch
        {
            0 => lease with { ReservationId = Guid.NewGuid() },
            1 => lease with { UserAccountId = Guid.NewGuid() },
            2 => lease with { QuarantineObjectId = Guid.NewGuid() },
            3 => lease with { ExpectedMetadataExtractedAt = lease.ExpectedMetadataExtractedAt.AddTicks(1) },
            4 => lease with { ExpectedReservationRevision = lease.ExpectedReservationRevision + 1 },
            _ => lease with { Profile = PrivateMediaProcessingProfile.VideoMemeStandardV1 },
        };

        var result = PrivateMediaProcessingTransition.Create(state, lease);

        Assert.Equal((PrivateMediaProcessingTransitionStatus)expectedStatus, result.Status);
        Assert.Null(result.State);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void InvalidResourceLimitIsRejected(int invalidLimit)
    {
        var limits = Limits();
        limits = invalidLimit switch
        {
            0 => limits with { MaximumExecutionSeconds = 0 },
            1 => limits with { MaximumMemoryBytes = 63L * 1024 * 1024 },
            2 => limits with { MaximumOutputBytes = 501L * 1024 * 1024 },
            3 => limits with { MaximumAttempts = 4 },
            4 => limits with { LeaseDurationSeconds = 601 },
            _ => limits with { MaximumExecutionSeconds = 301, LeaseDurationSeconds = 300 },
        };

        Assert.Throws<ArgumentException>(() => PrivateMediaProcessingContractValidator.Validate(limits));
    }

    [Theory]
    [InlineData(PrivateMediaProcessingCompletionOutcome.Failed, PrivateMediaProcessingLeaseStatus.Failed)]
    [InlineData(PrivateMediaProcessingCompletionOutcome.Succeeded, PrivateMediaProcessingLeaseStatus.Completed)]
    public void CompletionIsRevisionedAndExactlyReplayable(
        PrivateMediaProcessingCompletionOutcome outcome,
        PrivateMediaProcessingLeaseStatus expectedStatus)
    {
        var active = ActiveState();
        var lease = active.Lease!;
        var observation = new PrivateMediaProcessingCompletionObservation(
            1,
            lease.JobId,
            lease.ReservationId,
            1,
            1,
            outcome,
            lease.CreatedAt.AddMinutes(1));

        var completed = PrivateMediaProcessingTransition.Complete(active, observation);
        var replay = PrivateMediaProcessingTransition.Complete(completed.State!, observation);

        Assert.Equal(PrivateMediaProcessingTransitionStatus.Applied, completed.Status);
        Assert.Equal(expectedStatus, completed.State!.Lease!.Status);
        Assert.Equal(2, completed.State.Lease.Revision);
        Assert.Equal(PrivateMediaProcessingTransitionStatus.Replayed, replay.Status);
        Assert.Equal(completed.State, replay.State);
    }

    [Fact]
    public void ConflictingLateStaleOrWrongAttemptCompletionFailsClosed()
    {
        var active = ActiveState();
        var lease = active.Lease!;
        var valid = new PrivateMediaProcessingCompletionObservation(
            1, lease.JobId, lease.ReservationId, 1, 1,
            PrivateMediaProcessingCompletionOutcome.Succeeded, lease.CreatedAt.AddMinutes(1));
        var completed = PrivateMediaProcessingTransition.Complete(active, valid);

        var conflict = PrivateMediaProcessingTransition.Complete(
            completed.State!, valid with { Outcome = PrivateMediaProcessingCompletionOutcome.Failed });
        var late = PrivateMediaProcessingTransition.Complete(
            active, valid with { CompletedAt = lease.ExpiresAt });
        var stale = PrivateMediaProcessingTransition.Complete(
            active, valid with { ExpectedRevision = 2 });
        var wrongAttempt = PrivateMediaProcessingTransition.Complete(
            active, valid with { Attempt = 2 });

        Assert.Equal(PrivateMediaProcessingTransitionStatus.ReplayConflict, conflict.Status);
        Assert.Equal(PrivateMediaProcessingTransitionStatus.InvalidState, late.Status);
        Assert.Equal(PrivateMediaProcessingTransitionStatus.RevisionConflict, stale.Status);
        Assert.Equal(PrivateMediaProcessingTransitionStatus.InvalidState, wrongAttempt.Status);
    }

    [Fact]
    public void ExpiryRequiresDeadlineAndIsExactlyReplayable()
    {
        var active = ActiveState();
        var lease = active.Lease!;
        var earlyObservation = new PrivateMediaProcessingExpiryObservation(
            1, lease.JobId, lease.ReservationId, 1, lease.ExpiresAt.AddTicks(-1));
        var observation = earlyObservation with { ObservedAt = lease.ExpiresAt };

        var early = PrivateMediaProcessingTransition.Expire(active, earlyObservation);
        var expired = PrivateMediaProcessingTransition.Expire(active, observation);
        var replay = PrivateMediaProcessingTransition.Expire(expired.State!, observation);
        var conflict = PrivateMediaProcessingTransition.Expire(
            expired.State!, observation with { ObservedAt = observation.ObservedAt.AddTicks(1) });

        Assert.Equal(PrivateMediaProcessingTransitionStatus.InvalidState, early.Status);
        Assert.Equal(PrivateMediaProcessingTransitionStatus.Applied, expired.Status);
        Assert.Equal(PrivateMediaProcessingLeaseStatus.Expired, expired.State!.Lease!.Status);
        Assert.Equal(PrivateMediaProcessingTransitionStatus.Replayed, replay.Status);
        Assert.Equal(PrivateMediaProcessingTransitionStatus.ReplayConflict, conflict.Status);
    }

    [Fact]
    public void PersistedLifecycleMustBeConsistent()
    {
        var active = ActiveState();

        Assert.Throws<ArgumentException>(() =>
            PrivateMediaProcessingContractValidator.Validate(
                active with { Lease = active.Lease! with { Revision = 2 } }));
        Assert.Throws<ArgumentException>(() =>
            PrivateMediaProcessingContractValidator.Validate(
                active with
                {
                    Lease = active.Lease! with
                    {
                        Status = PrivateMediaProcessingLeaseStatus.Completed,
                        Revision = 2,
                        UpdatedAt = active.Lease.ExpiresAt,
                    },
                }));
    }

    [Fact]
    public void ContractsExposeNoExecutableSurfaceAndDiagnosticsRedactTargets()
    {
        var state = PendingState(MediaAssetType.VideoMeme);
        var lease = ProposedLease(state, PrivateMediaProcessingProfile.VideoMemeStandardV1);
        var propertyNames = new[]
        {
            typeof(PrivateMediaProcessingLease),
            typeof(PrivateMediaProcessingResourceLimits),
            typeof(PrivateMediaProcessingState),
        }
        .SelectMany(type => type.GetProperties())
        .Select(property => property.Name)
        .ToArray();
        var clientCommandProperties = typeof(PrivateMediaUploadIntent).Assembly
            .GetTypes()
            .Where(type => type.Name.EndsWith("Command", StringComparison.Ordinal))
            .SelectMany(type => type.GetProperties())
            .Select(property => property.Name)
            .ToArray();

        Assert.DoesNotContain(propertyNames, IsExecutableSurface);
        Assert.DoesNotContain(clientCommandProperties, name =>
            name.Contains("ProcessingProfile", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("MaximumMemory", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("MaximumOutput", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(lease.JobId.ToString(), lease.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(lease.ReservationId.ToString(), state.ToString(), StringComparison.Ordinal);
    }

    private static bool IsExecutableSurface(string name) =>
        name.Contains("Executable", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("Arguments", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("Codec", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("Path", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("Url", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("ObjectKey", StringComparison.OrdinalIgnoreCase);

    private static PrivateMediaProcessingState ActiveState()
    {
        var pending = PendingState(MediaAssetType.SoundClip);
        var lease = ProposedLease(pending, PrivateMediaProcessingProfile.SoundClipStandardV1);
        return PrivateMediaProcessingTransition.Create(pending, lease).State!;
    }

    private static PrivateMediaProcessingResourceLimits Limits() =>
        new(1, 120, 512L * 1024 * 1024, 100L * 1024 * 1024, 2, 300);

    private static PrivateMediaProcessingLease ProposedLease(
        PrivateMediaProcessingState state,
        PrivateMediaProcessingProfile profile)
    {
        var reservation = state.Metadata.Inspection.Completion.Reservation;
        var metadata = state.Metadata.MetadataFacts!;
        var createdAt = metadata.ExtractedAt.AddMinutes(1);
        var limits = Limits();
        return new(
            1,
            Guid.NewGuid(),
            reservation.ReservationId,
            reservation.Intent.UserAccountId,
            reservation.Revision,
            state.Metadata.Inspection.Completion.QuarantineCompletion!.QuarantineObjectId,
            metadata.ExtractedAt,
            profile,
            limits,
            PrivateMediaProcessingLeaseStatus.Active,
            1,
            1,
            createdAt,
            createdAt,
            createdAt.AddSeconds(limits.LeaseDurationSeconds));
    }

    private static PrivateMediaProcessingState PendingState(MediaAssetType assetType)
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
        return new(1, recorded.State!, Lease: null);
    }
}
