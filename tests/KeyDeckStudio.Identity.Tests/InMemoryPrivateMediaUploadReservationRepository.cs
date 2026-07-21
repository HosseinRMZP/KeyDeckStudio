namespace KeyDeckStudio.Identity.Tests;

internal sealed class InMemoryPrivateMediaUploadReservationRepository :
    IPrivateMediaUploadReservationRepository
{
    private readonly object sync = new();
    private Dictionary<Guid, PrivateMediaUploadReservation> reservations = [];
    private Dictionary<Guid, Guid> requestReservations = [];
    private Dictionary<Guid, PrivateMediaUploadQuotaSnapshot> quotas = [];
    private bool failNextCommit;

    public void InjectNextCommitFailure()
    {
        lock (sync)
        {
            failNextCommit = true;
        }
    }

    public PrivateMediaUploadReservation? Find(Guid reservationId)
    {
        lock (sync)
        {
            reservations.TryGetValue(reservationId, out var value);
            return value;
        }
    }

    public PrivateMediaUploadQuotaSnapshot Quota(Guid ownerId, DateTimeOffset observedAt)
    {
        lock (sync)
        {
            return quotas.TryGetValue(ownerId, out var value)
                ? value
                : new(1, ownerId, 0, 0, 0, observedAt);
        }
    }

    public ValueTask<PrivateMediaUploadReserveResult> ReserveAsync(
        ReservePrivateMediaUploadCommand command,
        PrivateMediaUploadReservationLimits limits,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        PrivateMediaUploadReservationContractValidator.Validate(command);
        PrivateMediaUploadReservationContractValidator.Validate(limits);
        lock (sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (requestReservations.TryGetValue(command.Intent.RequestId, out var existingId))
            {
                var existing = reservations[existingId];
                var exact = existing.ReservationId == command.ReservationId &&
                    existing.Intent == command.Intent &&
                    existing.ExpiresAt == command.ExpiresAt;
                return exact
                    ? ReserveResult(
                        PrivateMediaUploadReserveStatus.Replayed,
                        existing,
                        QuotaUnsafe(existing.Intent.UserAccountId, command.Intent.RequestedAt))
                    : ReserveResult(PrivateMediaUploadReserveStatus.ReplayConflict);
            }

            if (reservations.ContainsKey(command.ReservationId))
            {
                return ReserveResult(PrivateMediaUploadReserveStatus.ReplayConflict);
            }

            var ownerId = command.Intent.UserAccountId;
            var quota = QuotaUnsafe(ownerId, command.Intent.RequestedAt);
            if (command.Intent.RequestedAt < quota.UpdatedAt)
            {
                throw new ArgumentException("Reservation time cannot precede the owner quota snapshot.", nameof(command));
            }
            if (quota.ActiveReservationCount >= limits.MaximumActiveReservations)
            {
                return ReserveResult(PrivateMediaUploadReserveStatus.ActiveCountExceeded);
            }

            if (command.Intent.DeclaredSizeBytes > limits.MaximumReservedBytes - quota.ReservedBytes)
            {
                return ReserveResult(PrivateMediaUploadReserveStatus.ByteQuotaExceeded);
            }

            var reservation = new PrivateMediaUploadReservation(
                command.Version,
                command.ReservationId,
                command.Intent,
                PrivateMediaUploadReservationStatus.Active,
                Revision: 1,
                command.Intent.RequestedAt,
                command.Intent.RequestedAt,
                command.ExpiresAt);
            var updatedQuota = quota with
            {
                ActiveReservationCount = checked(quota.ActiveReservationCount + 1),
                ReservedBytes = checked(quota.ReservedBytes + command.Intent.DeclaredSizeBytes),
                Revision = checked(quota.Revision + 1),
                UpdatedAt = command.Intent.RequestedAt,
            };
            PrivateMediaUploadReservationContractValidator.Validate(reservation);
            PrivateMediaUploadReservationContractValidator.Validate(updatedQuota);
            var nextReservations = new Dictionary<Guid, PrivateMediaUploadReservation>(reservations)
            {
                [reservation.ReservationId] = reservation,
            };
            var nextRequests = new Dictionary<Guid, Guid>(requestReservations)
            {
                [command.Intent.RequestId] = reservation.ReservationId,
            };
            var nextQuotas = new Dictionary<Guid, PrivateMediaUploadQuotaSnapshot>(quotas)
            {
                [ownerId] = updatedQuota,
            };
            Commit(nextReservations, nextRequests, nextQuotas);
            return ReserveResult(PrivateMediaUploadReserveStatus.Reserved, reservation, updatedQuota);
        }
    }

    public ValueTask<PrivateMediaUploadReservationMutationResult> CancelAsync(
        CancelPrivateMediaUploadReservationCommand command,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        PrivateMediaUploadReservationContractValidator.Validate(command);
        lock (sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!reservations.TryGetValue(command.ReservationId, out var existing))
            {
                return MutationResult(PrivateMediaUploadReservationMutationStatus.NotFound);
            }

            if (existing.Intent.UserAccountId != command.UserAccountId)
            {
                return MutationResult(PrivateMediaUploadReservationMutationStatus.NotOwner);
            }

            if (existing.Status == PrivateMediaUploadReservationStatus.Cancelled &&
                existing.Revision == command.ExpectedRevision + 1 &&
                existing.UpdatedAt == command.CancelledAt)
            {
                return MutationResult(
                    PrivateMediaUploadReservationMutationStatus.Replayed,
                    existing,
                    QuotaUnsafe(command.UserAccountId, command.CancelledAt));
            }

            if (existing.Revision != command.ExpectedRevision)
            {
                return MutationResult(PrivateMediaUploadReservationMutationStatus.RevisionConflict);
            }

            if (existing.Status != PrivateMediaUploadReservationStatus.Active ||
                command.CancelledAt < existing.UpdatedAt ||
                command.CancelledAt >= existing.ExpiresAt)
            {
                return MutationResult(PrivateMediaUploadReservationMutationStatus.InvalidState);
            }

            return Terminal(existing, PrivateMediaUploadReservationStatus.Cancelled, command.CancelledAt);
        }
    }

    public ValueTask<PrivateMediaUploadReservationMutationResult> ExpireAsync(
        ExpirePrivateMediaUploadReservationCommand command,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        PrivateMediaUploadReservationContractValidator.Validate(command);
        lock (sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!reservations.TryGetValue(command.ReservationId, out var existing))
            {
                return MutationResult(PrivateMediaUploadReservationMutationStatus.NotFound);
            }

            if (existing.Status == PrivateMediaUploadReservationStatus.Expired &&
                existing.Revision == command.ExpectedRevision + 1 &&
                existing.UpdatedAt == command.ObservedAt)
            {
                return MutationResult(
                    PrivateMediaUploadReservationMutationStatus.Replayed,
                    existing,
                    QuotaUnsafe(existing.Intent.UserAccountId, command.ObservedAt));
            }

            if (existing.Revision != command.ExpectedRevision)
            {
                return MutationResult(PrivateMediaUploadReservationMutationStatus.RevisionConflict);
            }

            if (existing.Status != PrivateMediaUploadReservationStatus.Active ||
                command.ObservedAt < existing.ExpiresAt)
            {
                return MutationResult(PrivateMediaUploadReservationMutationStatus.InvalidState);
            }

            return Terminal(existing, PrivateMediaUploadReservationStatus.Expired, command.ObservedAt);
        }
    }

    private ValueTask<PrivateMediaUploadReservationMutationResult> Terminal(
        PrivateMediaUploadReservation existing,
        PrivateMediaUploadReservationStatus status,
        DateTimeOffset occurredAt)
    {
        var quota = QuotaUnsafe(existing.Intent.UserAccountId, occurredAt);
        var terminal = existing with
        {
            Status = status,
            Revision = checked(existing.Revision + 1),
            UpdatedAt = occurredAt,
        };
        var updatedQuota = quota with
        {
            ActiveReservationCount = checked(quota.ActiveReservationCount - 1),
            ReservedBytes = checked(quota.ReservedBytes - existing.Intent.DeclaredSizeBytes),
            Revision = checked(quota.Revision + 1),
            UpdatedAt = occurredAt,
        };
        PrivateMediaUploadReservationContractValidator.Validate(terminal);
        PrivateMediaUploadReservationContractValidator.Validate(updatedQuota);
        var nextReservations = new Dictionary<Guid, PrivateMediaUploadReservation>(reservations)
        {
            [terminal.ReservationId] = terminal,
        };
        var nextQuotas = new Dictionary<Guid, PrivateMediaUploadQuotaSnapshot>(quotas)
        {
            [terminal.Intent.UserAccountId] = updatedQuota,
        };
        Commit(nextReservations, new Dictionary<Guid, Guid>(requestReservations), nextQuotas);
        return MutationResult(PrivateMediaUploadReservationMutationStatus.Applied, terminal, updatedQuota);
    }

    private PrivateMediaUploadQuotaSnapshot QuotaUnsafe(Guid ownerId, DateTimeOffset observedAt) =>
        quotas.TryGetValue(ownerId, out var value)
            ? value
            : new(1, ownerId, 0, 0, 0, observedAt);

    private void Commit(
        Dictionary<Guid, PrivateMediaUploadReservation> nextReservations,
        Dictionary<Guid, Guid> nextRequests,
        Dictionary<Guid, PrivateMediaUploadQuotaSnapshot> nextQuotas)
    {
        if (failNextCommit)
        {
            failNextCommit = false;
            throw new InvalidOperationException("Injected upload-reservation commit failure.");
        }

        reservations = nextReservations;
        requestReservations = nextRequests;
        quotas = nextQuotas;
    }

    private static ValueTask<PrivateMediaUploadReserveResult> ReserveResult(
        PrivateMediaUploadReserveStatus status,
        PrivateMediaUploadReservation? reservation = null,
        PrivateMediaUploadQuotaSnapshot? quota = null) =>
        ValueTask.FromResult(new PrivateMediaUploadReserveResult(status, reservation, quota));

    private static ValueTask<PrivateMediaUploadReservationMutationResult> MutationResult(
        PrivateMediaUploadReservationMutationStatus status,
        PrivateMediaUploadReservation? reservation = null,
        PrivateMediaUploadQuotaSnapshot? quota = null) =>
        ValueTask.FromResult(new PrivateMediaUploadReservationMutationResult(status, reservation, quota));
}
