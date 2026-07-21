using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed class PrivateMediaUploadQuarantineInspectionTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 21, 23, 30, 0, TimeSpan.Zero);

    [Fact]
    public void CompleteSafeFactsAreAcceptedForProcessing()
    {
        var state = PendingState();
        var facts = SafeFacts(state);

        var result = PrivateMediaUploadQuarantineInspectionTransition.Inspect(state, facts);

        Assert.Equal(PrivateMediaUploadQuarantineInspectionStatus.Applied, result.Status);
        Assert.Equal(
            PrivateMediaUploadQuarantineInspectionDisposition.AcceptedForProcessing,
            result.Disposition);
        Assert.Equal(facts, result.State!.InspectionFacts);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void AnyUnsafeInspectionFactIsRejected(int unsafeFact)
    {
        var state = PendingState();
        var facts = SafeFacts(state);
        facts = unsafeFact switch
        {
            0 => facts with { DetectedMimeType = "audio/ogg" },
            1 => facts with { SignatureMatchesDetectedMime = false },
            2 => facts with { MalwareOutcome = PrivateMediaMalwareInspectionOutcome.Detected },
            3 => facts with { MalwareOutcome = PrivateMediaMalwareInspectionOutcome.Failed },
            4 => facts with { DecodeOutcome = PrivateMediaDecodeInspectionOutcome.Invalid },
            _ => facts with { DecodeOutcome = PrivateMediaDecodeInspectionOutcome.Failed },
        };

        var result = PrivateMediaUploadQuarantineInspectionTransition.Inspect(state, facts);

        Assert.Equal(PrivateMediaUploadQuarantineInspectionStatus.Applied, result.Status);
        Assert.Equal(PrivateMediaUploadQuarantineInspectionDisposition.Rejected, result.Disposition);
        Assert.Equal(facts, result.State!.InspectionFacts);
    }

    [Fact]
    public void ExactReplayIsIdempotentAndConflictingReplayFailsClosed()
    {
        var state = PendingState();
        var facts = SafeFacts(state);
        var first = PrivateMediaUploadQuarantineInspectionTransition.Inspect(state, facts);

        var replay = PrivateMediaUploadQuarantineInspectionTransition.Inspect(first.State!, facts);
        var conflict = PrivateMediaUploadQuarantineInspectionTransition.Inspect(
            first.State!, facts with { SignatureMatchesDetectedMime = false });

        Assert.Equal(PrivateMediaUploadQuarantineInspectionStatus.Replayed, replay.Status);
        Assert.Equal(first.State, replay.State);
        Assert.Equal(
            PrivateMediaUploadQuarantineInspectionDisposition.AcceptedForProcessing,
            replay.Disposition);
        Assert.Equal(PrivateMediaUploadQuarantineInspectionStatus.ReplayConflict, conflict.Status);
        Assert.Null(conflict.State);
        Assert.Null(conflict.Disposition);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void MismatchedTargetFailsClosed(int mismatch)
    {
        var state = PendingState();
        var facts = SafeFacts(state);
        facts = mismatch switch
        {
            0 => facts with { ReservationId = Guid.NewGuid() },
            1 => facts with { UserAccountId = Guid.NewGuid() },
            _ => facts with { QuarantineObjectId = Guid.NewGuid() },
        };

        var result = PrivateMediaUploadQuarantineInspectionTransition.Inspect(state, facts);

        Assert.Equal(PrivateMediaUploadQuarantineInspectionStatus.TargetMismatch, result.Status);
        Assert.Null(result.State);
    }

    [Fact]
    public void StaleRevisionAndImpossibleTimelineFailClosed()
    {
        var state = PendingState();
        var facts = SafeFacts(state);

        var stale = PrivateMediaUploadQuarantineInspectionTransition.Inspect(
            state, facts with { ExpectedReservationRevision = facts.ExpectedReservationRevision + 1 });
        var early = PrivateMediaUploadQuarantineInspectionTransition.Inspect(
            state, facts with { InspectedAt = state.Completion.QuarantineCompletion!.CompletedAt.AddTicks(-1) });

        Assert.Equal(PrivateMediaUploadQuarantineInspectionStatus.RevisionConflict, stale.Status);
        Assert.Equal(PrivateMediaUploadQuarantineInspectionStatus.InvalidTimeline, early.Status);
        Assert.Null(stale.State);
        Assert.Null(early.State);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void MissingOrUnknownInspectionOutcomeIsInvalid(int invalidOutcome)
    {
        var state = PendingState();
        var facts = SafeFacts(state);
        facts = invalidOutcome switch
        {
            0 => facts with { MalwareOutcome = PrivateMediaMalwareInspectionOutcome.NotInspected },
            1 => facts with { MalwareOutcome = (PrivateMediaMalwareInspectionOutcome)99 },
            2 => facts with { DecodeOutcome = PrivateMediaDecodeInspectionOutcome.NotInspected },
            _ => facts with { DecodeOutcome = (PrivateMediaDecodeInspectionOutcome)99 },
        };

        Assert.Throws<ArgumentException>(() =>
            PrivateMediaUploadQuarantineInspectionContractValidator.Validate(facts));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Audio/Mpeg")]
    [InlineData("audio/mpeg;name=x")]
    public void DetectedMimeMustBeBoundedLowercaseAscii(string detectedMime)
    {
        var state = PendingState();

        Assert.Throws<ArgumentException>(() =>
            PrivateMediaUploadQuarantineInspectionContractValidator.Validate(
                SafeFacts(state) with { DetectedMimeType = detectedMime }));
    }

    [Fact]
    public void PersistedStateMustBindFactsToCompletion()
    {
        var state = PendingState();
        var facts = SafeFacts(state);

        Assert.Throws<ArgumentException>(() =>
            PrivateMediaUploadQuarantineInspectionContractValidator.Validate(
                state with { InspectionFacts = facts with { ExpectedReservationRevision = 99 } }));
    }

    [Fact]
    public void ClientCommandsExposeNoInspectionClaimsAndDiagnosticsAreRedacted()
    {
        var state = PendingState();
        var facts = SafeFacts(state);
        var clientCommandProperties = typeof(PrivateMediaUploadIntent).Assembly
            .GetTypes()
            .Where(type => type.Name.EndsWith("Command", StringComparison.Ordinal))
            .SelectMany(type => type.GetProperties())
            .Select(property => property.Name)
            .ToArray();
        var newContractProperties = new[]
        {
            typeof(PrivateMediaUploadQuarantineInspectionFacts),
            typeof(PrivateMediaUploadQuarantineInspectionState),
        }
        .SelectMany(type => type.GetProperties())
        .Select(property => property.Name)
        .ToArray();

        Assert.DoesNotContain(clientCommandProperties, IsInspectionClaim);
        Assert.DoesNotContain(newContractProperties, name =>
            name.Contains("Path", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Url", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("ObjectKey", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(facts.DetectedMimeType, facts.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(facts.ReservationId.ToString(), facts.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(facts.QuarantineObjectId.ToString(), state.ToString(), StringComparison.Ordinal);
    }

    private static bool IsInspectionClaim(string name) =>
        name.Contains("DetectedMime", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("SignatureMatches", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("Malware", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("DecodeOutcome", StringComparison.OrdinalIgnoreCase);

    private static PrivateMediaUploadQuarantineInspectionState PendingState()
    {
        var ownerId = Guid.NewGuid();
        var intent = new PrivateMediaUploadIntent(
            1,
            Guid.NewGuid(),
            ownerId,
            MediaAssetType.SoundClip,
            ContentVisibility.Private,
            100,
            "audio/mpeg",
            ".mp3",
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
        var pendingCompletion = new PrivateMediaUploadReservationAggregate(
            1,
            reservation,
            QuarantineCompletion: null);
        var receipt = new PrivateMediaUploadQuarantineCompletionReceipt(
            1,
            reservation.ReservationId,
            ownerId,
            1,
            Guid.NewGuid(),
            100,
            new string('a', 64),
            Now.AddMinutes(1));
        var completion = PrivateMediaUploadQuarantineCompletionTransition.Complete(
            pendingCompletion,
            receipt);
        return new(1, completion.Aggregate!, InspectionFacts: null);
    }

    private static PrivateMediaUploadQuarantineInspectionFacts SafeFacts(
        PrivateMediaUploadQuarantineInspectionState state)
    {
        var reservation = state.Completion.Reservation;
        return new(
            1,
            reservation.ReservationId,
            reservation.Intent.UserAccountId,
            reservation.Revision,
            state.Completion.QuarantineCompletion!.QuarantineObjectId,
            "audio/mpeg",
            SignatureMatchesDetectedMime: true,
            PrivateMediaMalwareInspectionOutcome.Clean,
            PrivateMediaDecodeInspectionOutcome.Valid,
            Now.AddMinutes(2));
    }
}
