using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity.Tests;

public sealed class PrivateMediaUploadReservationTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 21, 22, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ExactReplayIsIdempotentAndConflictConsumesNothing()
    {
        var repository = new InMemoryPrivateMediaUploadReservationRepository();
        var ownerId = Guid.NewGuid();
        var command = Reserve(ownerId, size: 100);

        var first = await repository.ReserveAsync(command, Limits(2, 1000), CancellationToken.None);
        var replay = await repository.ReserveAsync(command, Limits(2, 1000), CancellationToken.None);
        var conflict = await repository.ReserveAsync(
            command with { ReservationId = Guid.NewGuid() }, Limits(2, 1000), CancellationToken.None);

        Assert.Equal(PrivateMediaUploadReserveStatus.Reserved, first.Status);
        Assert.Equal(PrivateMediaUploadReserveStatus.Replayed, replay.Status);
        Assert.Equal(first.Reservation, replay.Reservation);
        Assert.Equal(PrivateMediaUploadReserveStatus.ReplayConflict, conflict.Status);
        Assert.Equal(1, repository.Quota(ownerId, Now).ActiveReservationCount);
        Assert.Equal(100, repository.Quota(ownerId, Now).ReservedBytes);
    }

    [Fact]
    public async Task ConcurrentReservationsCannotExceedActiveCount()
    {
        var repository = new InMemoryPrivateMediaUploadReservationRepository();
        var ownerId = Guid.NewGuid();

        var results = await Task.WhenAll(
            repository.ReserveAsync(Reserve(ownerId, 100), Limits(1, 1000), CancellationToken.None).AsTask(),
            repository.ReserveAsync(Reserve(ownerId, 100), Limits(1, 1000), CancellationToken.None).AsTask());

        Assert.Single(results, result => result.Status == PrivateMediaUploadReserveStatus.Reserved);
        Assert.Single(results, result => result.Status == PrivateMediaUploadReserveStatus.ActiveCountExceeded);
        Assert.Equal(1, repository.Quota(ownerId, Now).ActiveReservationCount);
    }

    [Fact]
    public async Task ConcurrentReservationsCannotExceedByteQuota()
    {
        var repository = new InMemoryPrivateMediaUploadReservationRepository();
        var ownerId = Guid.NewGuid();

        var results = await Task.WhenAll(
            repository.ReserveAsync(Reserve(ownerId, 600), Limits(5, 1000), CancellationToken.None).AsTask(),
            repository.ReserveAsync(Reserve(ownerId, 600), Limits(5, 1000), CancellationToken.None).AsTask());

        Assert.Single(results, result => result.Status == PrivateMediaUploadReserveStatus.Reserved);
        Assert.Single(results, result => result.Status == PrivateMediaUploadReserveStatus.ByteQuotaExceeded);
        Assert.Equal(600, repository.Quota(ownerId, Now).ReservedBytes);
    }

    [Fact]
    public async Task CancellationReleasesQuotaAndExactReplayDoesNotReleaseTwice()
    {
        var repository = new InMemoryPrivateMediaUploadReservationRepository();
        var ownerId = Guid.NewGuid();
        var reserved = await repository.ReserveAsync(
            Reserve(ownerId, 500), Limits(2, 1000), CancellationToken.None);
        var command = new CancelPrivateMediaUploadReservationCommand(
            1, reserved.Reservation!.ReservationId, ownerId, 1, Now.AddMinutes(1));

        var cancelled = await repository.CancelAsync(command, CancellationToken.None);
        var replay = await repository.CancelAsync(command, CancellationToken.None);

        Assert.Equal(PrivateMediaUploadReservationMutationStatus.Applied, cancelled.Status);
        Assert.Equal(PrivateMediaUploadReservationMutationStatus.Replayed, replay.Status);
        Assert.Equal(PrivateMediaUploadReservationStatus.Cancelled, cancelled.Reservation!.Status);
        Assert.Equal(0, replay.Quota!.ActiveReservationCount);
        Assert.Equal(0, replay.Quota.ReservedBytes);
    }

    [Fact]
    public async Task ExpiryRequiresDeadlineAndReleasesQuota()
    {
        var repository = new InMemoryPrivateMediaUploadReservationRepository();
        var ownerId = Guid.NewGuid();
        var command = Reserve(ownerId, 500);
        var reserved = await repository.ReserveAsync(command, Limits(2, 1000), CancellationToken.None);
        var early = await repository.ExpireAsync(
            new(1, command.ReservationId, 1, command.ExpiresAt.AddTicks(-1)), CancellationToken.None);
        var expired = await repository.ExpireAsync(
            new(1, command.ReservationId, 1, command.ExpiresAt), CancellationToken.None);

        Assert.Equal(PrivateMediaUploadReservationMutationStatus.InvalidState, early.Status);
        Assert.Equal(PrivateMediaUploadReservationMutationStatus.Applied, expired.Status);
        Assert.Equal(PrivateMediaUploadReservationStatus.Expired, expired.Reservation!.Status);
        Assert.Equal(0, expired.Quota!.ReservedBytes);
    }

    [Fact]
    public async Task NonOwnerAndStaleRevisionCannotReleaseQuota()
    {
        var repository = new InMemoryPrivateMediaUploadReservationRepository();
        var ownerId = Guid.NewGuid();
        var command = Reserve(ownerId, 500);
        await repository.ReserveAsync(command, Limits(2, 1000), CancellationToken.None);

        var nonOwner = await repository.CancelAsync(
            new(1, command.ReservationId, Guid.NewGuid(), 1, Now.AddMinutes(1)), CancellationToken.None);
        var stale = await repository.CancelAsync(
            new(1, command.ReservationId, ownerId, 2, Now.AddMinutes(1)), CancellationToken.None);

        Assert.Equal(PrivateMediaUploadReservationMutationStatus.NotOwner, nonOwner.Status);
        Assert.Equal(PrivateMediaUploadReservationMutationStatus.RevisionConflict, stale.Status);
        Assert.Equal(500, repository.Quota(ownerId, Now).ReservedBytes);
    }

    [Fact]
    public async Task CancellationAndInjectedFailuresRollBackReservationAndQuota()
    {
        var repository = new InMemoryPrivateMediaUploadReservationRepository();
        var ownerId = Guid.NewGuid();
        var command = Reserve(ownerId, 500);
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await repository.ReserveAsync(command, Limits(2, 1000), source.Token));
        Assert.Null(repository.Find(command.ReservationId));

        repository.InjectNextCommitFailure();
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await repository.ReserveAsync(command, Limits(2, 1000), CancellationToken.None));
        Assert.Null(repository.Find(command.ReservationId));
        Assert.Equal(0, repository.Quota(ownerId, Now).ReservedBytes);

        var reserved = await repository.ReserveAsync(command, Limits(2, 1000), CancellationToken.None);
        repository.InjectNextCommitFailure();
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await repository.CancelAsync(
                new(1, command.ReservationId, ownerId, 1, Now.AddMinutes(1)), CancellationToken.None));
        Assert.Equal(PrivateMediaUploadReservationStatus.Active, repository.Find(command.ReservationId)!.Status);
        Assert.Equal(reserved.Quota, repository.Quota(ownerId, Now));
    }

    [Fact]
    public void ContractsRejectUnadmittedIntentAndContainNoTransferLocation()
    {
        var ownerId = Guid.NewGuid();
        var command = Reserve(ownerId, 100);
        var names = new[]
        {
            typeof(PrivateMediaUploadReservation),
            typeof(ReservePrivateMediaUploadCommand),
        }
        .SelectMany(type => type.GetProperties())
        .Select(property => property.Name)
        .ToArray();

        Assert.Throws<ArgumentException>(() => PrivateMediaUploadReservationContractValidator.Validate(
            command with { Intent = command.Intent with { InitialVisibility = ContentVisibility.Public } }));
        Assert.Throws<ArgumentException>(() => PrivateMediaUploadReservationContractValidator.Validate(
            command with { ExpiresAt = Now.AddMinutes(16) }));
        Assert.DoesNotContain(names, name =>
            name.Contains("Path", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Url", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("ObjectKey", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void DiagnosticsRedactReservationOwnerAndIntent()
    {
        var command = Reserve(Guid.NewGuid(), 100);
        var reservation = new PrivateMediaUploadReservation(
            1,
            command.ReservationId,
            command.Intent,
            PrivateMediaUploadReservationStatus.Active,
            1,
            Now,
            Now,
            command.ExpiresAt);

        Assert.DoesNotContain(command.ReservationId.ToString(), reservation.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(command.Intent.UserAccountId.ToString(), reservation.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(command.Intent.DeclaredMimeType, reservation.ToString(), StringComparison.Ordinal);
    }

    private static PrivateMediaUploadReservationLimits Limits(int count, long bytes) =>
        new(1, count, bytes);

    private static ReservePrivateMediaUploadCommand Reserve(Guid ownerId, long size)
    {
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
        return new(1, Guid.NewGuid(), intent, Now.AddMinutes(10));
    }
}
