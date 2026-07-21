using System.Globalization;
using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed class PrivateMediaUploadMetadataTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 22, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(MediaAssetType.SoundClip)]
    [InlineData(MediaAssetType.VideoMeme)]
    public void BoundedMetadataIsAcceptedForSupportedMedia(MediaAssetType assetType)
    {
        var state = PendingState(assetType);
        var facts = ValidFacts(state, assetType);

        var result = PrivateMediaUploadMetadataTransition.Record(state, facts);

        Assert.Equal(PrivateMediaUploadMetadataStatus.Applied, result.Status);
        Assert.Equal(PrivateMediaUploadMetadataDisposition.AcceptedForProcessing, result.Disposition);
        Assert.Equal(facts, result.State!.MetadataFacts);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void MediaSpecificPolicyRejectsOutOfBoundsFacts(int rejectedCase)
    {
        var assetType = rejectedCase < 3 ? MediaAssetType.SoundClip : MediaAssetType.VideoMeme;
        var state = PendingState(assetType);
        var facts = ValidFacts(state, assetType);
        facts = rejectedCase switch
        {
            0 => facts with { WidthPixels = 100, HeightPixels = 100 },
            1 => facts with { AudioStreamCount = 2 },
            2 => facts with
            {
                DurationMilliseconds = PrivateMediaUploadMetadataLimits.MaximumSoundClipDurationMilliseconds + 1,
            },
            3 => facts with { WidthPixels = null, HeightPixels = null },
            4 => facts with { WidthPixels = 4096, HeightPixels = 4096 },
            5 => facts with { VideoStreamCount = 2 },
            6 => facts with
            {
                DurationMilliseconds = PrivateMediaUploadMetadataLimits.MaximumVideoMemeDurationMilliseconds + 1,
            },
            _ => facts with { AudioStreamCount = 2 },
        };

        var result = PrivateMediaUploadMetadataTransition.Record(state, facts);

        Assert.Equal(PrivateMediaUploadMetadataStatus.Applied, result.Status);
        Assert.Equal(PrivateMediaUploadMetadataDisposition.Rejected, result.Disposition);
    }

    [Fact]
    public void ExactReplayIsIdempotentAndConflictingReplayFailsClosed()
    {
        var state = PendingState(MediaAssetType.SoundClip);
        var facts = ValidFacts(state, MediaAssetType.SoundClip);
        var first = PrivateMediaUploadMetadataTransition.Record(state, facts);

        var replay = PrivateMediaUploadMetadataTransition.Record(first.State!, facts);
        var conflict = PrivateMediaUploadMetadataTransition.Record(
            first.State!, facts with { DurationMilliseconds = facts.DurationMilliseconds + 1 });

        Assert.Equal(PrivateMediaUploadMetadataStatus.Replayed, replay.Status);
        Assert.Equal(first.State, replay.State);
        Assert.Equal(PrivateMediaUploadMetadataStatus.ReplayConflict, conflict.Status);
        Assert.Null(conflict.State);
        Assert.Null(conflict.Disposition);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void MissingOrRejectedInspectionCannotProduceMetadata(int inspectionCase)
    {
        var state = PendingState(MediaAssetType.SoundClip);
        var inspection = state.Inspection;
        inspection = inspectionCase == 0
            ? inspection with { InspectionFacts = null }
            : inspection with
            {
                InspectionFacts = inspection.InspectionFacts! with
                {
                    MalwareOutcome = PrivateMediaMalwareInspectionOutcome.Detected,
                },
            };
        state = state with { Inspection = inspection };

        var result = PrivateMediaUploadMetadataTransition.Record(
            state, ValidFacts(PendingState(MediaAssetType.SoundClip), MediaAssetType.SoundClip));

        Assert.Equal(PrivateMediaUploadMetadataStatus.InspectionNotAccepted, result.Status);
        Assert.Null(result.State);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void MismatchedTargetFailsClosed(int mismatch)
    {
        var state = PendingState(MediaAssetType.SoundClip);
        var facts = ValidFacts(state, MediaAssetType.SoundClip);
        facts = mismatch switch
        {
            0 => facts with { ReservationId = Guid.NewGuid() },
            1 => facts with { UserAccountId = Guid.NewGuid() },
            _ => facts with { QuarantineObjectId = Guid.NewGuid() },
        };

        var result = PrivateMediaUploadMetadataTransition.Record(state, facts);

        Assert.Equal(PrivateMediaUploadMetadataStatus.TargetMismatch, result.Status);
        Assert.Null(result.State);
    }

    [Fact]
    public void StaleRevisionInspectionMismatchAndEarlyExtractionFailClosed()
    {
        var state = PendingState(MediaAssetType.SoundClip);
        var facts = ValidFacts(state, MediaAssetType.SoundClip);

        var stale = PrivateMediaUploadMetadataTransition.Record(
            state, facts with { ExpectedReservationRevision = facts.ExpectedReservationRevision + 1 });
        var inspectionMismatch = PrivateMediaUploadMetadataTransition.Record(
            state, facts with { ExpectedInspectedAt = facts.ExpectedInspectedAt.AddTicks(1) });
        var early = PrivateMediaUploadMetadataTransition.Record(
            state, facts with { ExtractedAt = facts.ExpectedInspectedAt.AddTicks(-1) });

        Assert.Equal(PrivateMediaUploadMetadataStatus.RevisionConflict, stale.Status);
        Assert.Equal(PrivateMediaUploadMetadataStatus.InspectionMismatch, inspectionMismatch.Status);
        Assert.Equal(PrivateMediaUploadMetadataStatus.InvalidTimeline, early.Status);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void ImpossibleMetadataIsInvalid(int invalidCase)
    {
        var state = PendingState(MediaAssetType.VideoMeme);
        var facts = ValidFacts(state, MediaAssetType.VideoMeme);
        facts = invalidCase switch
        {
            0 => facts with { DurationMilliseconds = 0 },
            1 => facts with { AudioStreamCount = -1 },
            2 => facts with { VideoStreamCount = 33 },
            3 => facts with { WidthPixels = 100, HeightPixels = null },
            4 => facts with { WidthPixels = 0, HeightPixels = 100 },
            _ => facts with { WidthPixels = 16385, HeightPixels = 100 },
        };

        Assert.Throws<ArgumentException>(() =>
            PrivateMediaUploadMetadataContractValidator.Validate(facts));
    }

    [Fact]
    public void PersistedStateMustBindMetadataToExactInspection()
    {
        var state = PendingState(MediaAssetType.SoundClip);
        var facts = ValidFacts(state, MediaAssetType.SoundClip);

        Assert.Throws<ArgumentException>(() =>
            PrivateMediaUploadMetadataContractValidator.Validate(
                state with
                {
                    MetadataFacts = facts with { ExpectedInspectedAt = facts.ExpectedInspectedAt.AddTicks(1) },
                }));
        Assert.Throws<ArgumentException>(() =>
            PrivateMediaUploadMetadataContractValidator.Validate(
                state with
                {
                    Inspection = state.Inspection with
                    {
                        InspectionFacts = state.Inspection.InspectionFacts! with
                        {
                            MalwareOutcome = PrivateMediaMalwareInspectionOutcome.Detected,
                        },
                    },
                    MetadataFacts = facts,
                }));
    }

    [Fact]
    public void ClientCommandsExposeNoExtractedMetadataAndDiagnosticsAreRedacted()
    {
        var state = PendingState(MediaAssetType.VideoMeme);
        var facts = ValidFacts(state, MediaAssetType.VideoMeme);
        var forbidden = new HashSet<string>(StringComparer.Ordinal)
        {
            nameof(PrivateMediaUploadMetadataFacts.DurationMilliseconds),
            nameof(PrivateMediaUploadMetadataFacts.AudioStreamCount),
            nameof(PrivateMediaUploadMetadataFacts.VideoStreamCount),
            nameof(PrivateMediaUploadMetadataFacts.WidthPixels),
            nameof(PrivateMediaUploadMetadataFacts.HeightPixels),
        };
        var clientCommandProperties = typeof(PrivateMediaUploadIntent).Assembly
            .GetTypes()
            .Where(type => type.Name.EndsWith("Command", StringComparison.Ordinal))
            .SelectMany(type => type.GetProperties())
            .Select(property => property.Name)
            .ToArray();
        var contractProperties = new[]
        {
            typeof(PrivateMediaUploadMetadataFacts),
            typeof(PrivateMediaUploadMetadataState),
        }
        .SelectMany(type => type.GetProperties())
        .Select(property => property.Name)
        .ToArray();

        Assert.DoesNotContain(clientCommandProperties, forbidden.Contains);
        Assert.DoesNotContain(contractProperties, name =>
            name.Contains("Path", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Url", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("ObjectKey", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(facts.ReservationId.ToString(), facts.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(
            facts.DurationMilliseconds.ToString(CultureInfo.InvariantCulture),
            facts.ToString(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            facts.WidthPixels!.Value.ToString(CultureInfo.InvariantCulture),
            state.ToString(),
            StringComparison.Ordinal);
    }

    private static PrivateMediaUploadMetadataState PendingState(MediaAssetType assetType)
    {
        var ownerId = Guid.NewGuid();
        var isAudio = assetType == MediaAssetType.SoundClip;
        var intent = new PrivateMediaUploadIntent(
            1,
            Guid.NewGuid(),
            ownerId,
            assetType,
            ContentVisibility.Private,
            100,
            isAudio ? "audio/mpeg" : "video/mp4",
            isAudio ? ".mp3" : ".mp4",
            Now);
        var reservation = new PrivateMediaUploadReservation(
            1,
            Guid.NewGuid(),
            intent,
            PrivateMediaUploadReservationStatus.Active,
            1,
            Now,
            Now,
            Now.AddMinutes(10));
        var pendingCompletion = new PrivateMediaUploadReservationAggregate(1, reservation, null);
        var receipt = new PrivateMediaUploadQuarantineCompletionReceipt(
            1,
            reservation.ReservationId,
            ownerId,
            1,
            Guid.NewGuid(),
            100,
            new string('a', 64),
            Now.AddMinutes(1));
        var completion = PrivateMediaUploadQuarantineCompletionTransition.Complete(pendingCompletion, receipt);
        var pendingInspection = new PrivateMediaUploadQuarantineInspectionState(1, completion.Aggregate!, null);
        var inspectionFacts = new PrivateMediaUploadQuarantineInspectionFacts(
            1,
            reservation.ReservationId,
            ownerId,
            2,
            receipt.QuarantineObjectId,
            intent.DeclaredMimeType,
            true,
            PrivateMediaMalwareInspectionOutcome.Clean,
            PrivateMediaDecodeInspectionOutcome.Valid,
            Now.AddMinutes(2));
        var inspection = PrivateMediaUploadQuarantineInspectionTransition.Inspect(
            pendingInspection,
            inspectionFacts);
        return new(1, inspection.State!, MetadataFacts: null);
    }

    private static PrivateMediaUploadMetadataFacts ValidFacts(
        PrivateMediaUploadMetadataState state,
        MediaAssetType assetType)
    {
        var reservation = state.Inspection.Completion.Reservation;
        var inspection = state.Inspection.InspectionFacts!;
        var isAudio = assetType == MediaAssetType.SoundClip;
        return new(
            1,
            reservation.ReservationId,
            reservation.Intent.UserAccountId,
            reservation.Revision,
            state.Inspection.Completion.QuarantineCompletion!.QuarantineObjectId,
            inspection.InspectedAt,
            isAudio ? 60_000 : 30_000,
            1,
            isAudio ? 0 : 1,
            isAudio ? null : 1920,
            isAudio ? null : 1080,
            Now.AddMinutes(3));
    }
}
