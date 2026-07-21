using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed class PrivateMediaUploadQuarantineCompletionTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 21, 23, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ValidCompletionTransitionsOnceAndReleasesExactReservedQuota()
    {
        var aggregate = ActiveAggregate(size: 321);
        var receipt = Receipt(aggregate);

        var result = PrivateMediaUploadQuarantineCompletionTransition.Complete(aggregate, receipt);

        Assert.Equal(PrivateMediaUploadQuarantineCompletionStatus.Applied, result.Status);
        Assert.Equal(PrivateMediaUploadReservationStatus.Quarantined, result.Aggregate!.Reservation.Status);
        Assert.Equal(2, result.Aggregate.Reservation.Revision);
        Assert.Equal(receipt, result.Aggregate.QuarantineCompletion);
        Assert.Equal(321, result.QuotaRelease!.ReservedBytes);
        Assert.Equal(2, result.QuotaRelease.ReservationRevision);
    }

    [Fact]
    public void ExactReplayIsIdempotentAndDoesNotReleaseQuotaTwice()
    {
        var aggregate = ActiveAggregate();
        var receipt = Receipt(aggregate);
        var first = PrivateMediaUploadQuarantineCompletionTransition.Complete(aggregate, receipt);

        var replay = PrivateMediaUploadQuarantineCompletionTransition.Complete(first.Aggregate!, receipt);

        Assert.Equal(PrivateMediaUploadQuarantineCompletionStatus.Replayed, replay.Status);
        Assert.Equal(first.Aggregate, replay.Aggregate);
        Assert.Null(replay.QuotaRelease);
    }

    [Fact]
    public void ConflictingReplayFailsClosed()
    {
        var aggregate = ActiveAggregate();
        var receipt = Receipt(aggregate);
        var first = PrivateMediaUploadQuarantineCompletionTransition.Complete(aggregate, receipt);

        var conflict = PrivateMediaUploadQuarantineCompletionTransition.Complete(
            first.Aggregate!, receipt with { QuarantineObjectId = Guid.NewGuid() });

        Assert.Equal(PrivateMediaUploadQuarantineCompletionStatus.ReplayConflict, conflict.Status);
        Assert.Null(conflict.Aggregate);
        Assert.Null(conflict.QuotaRelease);
    }

    [Fact]
    public void MismatchedOwnerOrReservationFailsClosed()
    {
        var aggregate = ActiveAggregate();

        var wrongOwner = PrivateMediaUploadQuarantineCompletionTransition.Complete(
            aggregate, Receipt(aggregate) with { UserAccountId = Guid.NewGuid() });
        var wrongReservation = PrivateMediaUploadQuarantineCompletionTransition.Complete(
            aggregate, Receipt(aggregate) with { ReservationId = Guid.NewGuid() });

        Assert.Equal(PrivateMediaUploadQuarantineCompletionStatus.ReservationMismatch, wrongOwner.Status);
        Assert.Equal(PrivateMediaUploadQuarantineCompletionStatus.ReservationMismatch, wrongReservation.Status);
        Assert.Null(wrongOwner.QuotaRelease);
        Assert.Null(wrongReservation.QuotaRelease);
    }

    [Fact]
    public void StaleRevisionAndLateCompletionFailClosed()
    {
        var aggregate = ActiveAggregate();

        var stale = PrivateMediaUploadQuarantineCompletionTransition.Complete(
            aggregate, Receipt(aggregate) with { ExpectedReservationRevision = 2 });
        var late = PrivateMediaUploadQuarantineCompletionTransition.Complete(
            aggregate, Receipt(aggregate) with { CompletedAt = aggregate.Reservation.ExpiresAt });

        Assert.Equal(PrivateMediaUploadQuarantineCompletionStatus.RevisionConflict, stale.Status);
        Assert.Equal(PrivateMediaUploadQuarantineCompletionStatus.InvalidState, late.Status);
        Assert.Null(stale.QuotaRelease);
        Assert.Null(late.QuotaRelease);
    }

    [Fact]
    public void ObservedSizeMustExactlyMatchReservedDeclaration()
    {
        var aggregate = ActiveAggregate(size: 100);

        var result = PrivateMediaUploadQuarantineCompletionTransition.Complete(
            aggregate, Receipt(aggregate) with { ObservedSizeBytes = 99 });

        Assert.Equal(PrivateMediaUploadQuarantineCompletionStatus.ObservedSizeMismatch, result.Status);
        Assert.Null(result.QuotaRelease);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789")]
    [InlineData("not-a-sha256")]
    public void ReceiptRejectsInvalidServerHash(string hash)
    {
        var aggregate = ActiveAggregate();

        Assert.Throws<ArgumentException>(() =>
            PrivateMediaUploadQuarantineCompletionContractValidator.Validate(
                Receipt(aggregate) with { ServerContentSha256 = hash }));
    }

    [Fact]
    public void AggregateRejectsReceiptOnActiveReservationAndMissingReceiptOnQuarantinedReservation()
    {
        var aggregate = ActiveAggregate();
        var receipt = Receipt(aggregate);

        Assert.Throws<ArgumentException>(() =>
            PrivateMediaUploadQuarantineCompletionContractValidator.Validate(
                aggregate with { QuarantineCompletion = receipt }));
        Assert.Throws<ArgumentException>(() =>
            PrivateMediaUploadQuarantineCompletionContractValidator.Validate(
                aggregate with
                {
                    Reservation = aggregate.Reservation with
                    {
                        Status = PrivateMediaUploadReservationStatus.Quarantined,
                        Revision = 2,
                        UpdatedAt = receipt.CompletedAt,
                    },
                }));
    }

    [Fact]
    public void ContractsExposeNoClientSecurityClaimsOrStorageLocationAndRedactDiagnostics()
    {
        var aggregate = ActiveAggregate();
        var receipt = Receipt(aggregate);
        var propertyNames = new[]
        {
            typeof(PrivateMediaUploadQuarantineCompletionReceipt),
            typeof(PrivateMediaUploadReservationAggregate),
        }
        .SelectMany(type => type.GetProperties())
        .Select(property => property.Name)
        .ToArray();

        Assert.DoesNotContain(propertyNames, name =>
            name.Contains("DetectedMime", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Malware", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("ScanResult", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Path", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Url", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("ObjectKey", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(receipt.ServerContentSha256, receipt.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(receipt.QuarantineObjectId.ToString(), receipt.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(receipt.ReservationId.ToString(), aggregate.ToString(), StringComparison.Ordinal);
    }

    private static PrivateMediaUploadReservationAggregate ActiveAggregate(long size = 100)
    {
        var ownerId = Guid.NewGuid();
        var intent = new PrivateMediaUploadIntent(
            1,
            Guid.NewGuid(),
            ownerId,
            MediaAssetType.SoundClip,
            ContentVisibility.Private,
            size,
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
        return new(1, reservation, QuarantineCompletion: null);
    }

    private static PrivateMediaUploadQuarantineCompletionReceipt Receipt(
        PrivateMediaUploadReservationAggregate aggregate) =>
        new(
            1,
            aggregate.Reservation.ReservationId,
            aggregate.Reservation.Intent.UserAccountId,
            aggregate.Reservation.Revision,
            Guid.NewGuid(),
            aggregate.Reservation.Intent.DeclaredSizeBytes,
            new string('a', 64),
            Now.AddMinutes(1));
}
