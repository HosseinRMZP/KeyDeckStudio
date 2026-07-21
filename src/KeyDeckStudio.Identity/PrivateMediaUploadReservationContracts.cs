namespace KeyDeckStudio.Identity;

/// <summary>Lifecycle states of a future private-upload quota reservation.</summary>
public enum PrivateMediaUploadReservationStatus
{
    /// <summary>The reservation currently consumes owner quota.</summary>
    Active = 0,
    /// <summary>The owner cancelled before transfer completion.</summary>
    Cancelled = 1,
    /// <summary>The reservation expired before transfer completion.</summary>
    Expired = 2,
    /// <summary>The server recorded transfer completion into private quarantine.</summary>
    Quarantined = 3,
}

/// <summary>Server-defined per-owner active reservation limits.</summary>
/// <param name="Version">The policy version.</param>
/// <param name="MaximumActiveReservations">The maximum simultaneous active reservations.</param>
/// <param name="MaximumReservedBytes">The maximum sum of declared active bytes.</param>
public sealed record PrivateMediaUploadReservationLimits(
    int Version,
    int MaximumActiveReservations,
    long MaximumReservedBytes);

/// <summary>Versioned per-owner reservation usage.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="UserAccountId">The quota owner ID.</param>
/// <param name="ActiveReservationCount">The number of active reservations.</param>
/// <param name="ReservedBytes">The active declared-byte total.</param>
/// <param name="Revision">The monotonic quota revision.</param>
/// <param name="UpdatedAt">The UTC last-update time.</param>
public sealed record PrivateMediaUploadQuotaSnapshot(
    int Version,
    Guid UserAccountId,
    int ActiveReservationCount,
    long ReservedBytes,
    long Revision,
    DateTimeOffset UpdatedAt);

/// <summary>A future private-upload reservation containing no transfer location.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="ReservationId">The opaque reservation ID.</param>
/// <param name="Intent">The snapshotted admitted declaration.</param>
/// <param name="Status">The reservation lifecycle status.</param>
/// <param name="Revision">The optimistic reservation revision.</param>
/// <param name="CreatedAt">The UTC creation time.</param>
/// <param name="UpdatedAt">The UTC last-update time.</param>
/// <param name="ExpiresAt">The UTC active expiry.</param>
public sealed record PrivateMediaUploadReservation(
    int Version,
    Guid ReservationId,
    PrivateMediaUploadIntent Intent,
    PrivateMediaUploadReservationStatus Status,
    long Revision,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset ExpiresAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateMediaUploadReservation)} {{ Status = {Status}, Revision = {Revision}, Reservation = [REDACTED], Intent = [REDACTED] }}";
}

/// <summary>Creates one quota-consuming reservation after private-upload admission.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="ReservationId">The server-generated opaque reservation ID.</param>
/// <param name="Intent">The admitted declared metadata.</param>
/// <param name="ExpiresAt">The short UTC reservation expiry.</param>
public sealed record ReservePrivateMediaUploadCommand(
    int Version,
    Guid ReservationId,
    PrivateMediaUploadIntent Intent,
    DateTimeOffset ExpiresAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(ReservePrivateMediaUploadCommand)} {{ Reservation = [REDACTED], Intent = [REDACTED] }}";
}

/// <summary>Owner-authenticated cancellation of an active reservation.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="ReservationId">The reservation ID.</param>
/// <param name="UserAccountId">The authenticated owner ID.</param>
/// <param name="ExpectedRevision">The exact reservation revision.</param>
/// <param name="CancelledAt">The UTC cancellation time.</param>
public sealed record CancelPrivateMediaUploadReservationCommand(
    int Version,
    Guid ReservationId,
    Guid UserAccountId,
    long ExpectedRevision,
    DateTimeOffset CancelledAt);

/// <summary>Server-owned expiry of an active reservation.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="ReservationId">The reservation ID.</param>
/// <param name="ExpectedRevision">The exact reservation revision.</param>
/// <param name="ObservedAt">The UTC time at or after expiry.</param>
public sealed record ExpirePrivateMediaUploadReservationCommand(
    int Version,
    Guid ReservationId,
    long ExpectedRevision,
    DateTimeOffset ObservedAt);

/// <summary>Outcomes of atomic reservation creation.</summary>
public enum PrivateMediaUploadReserveStatus
{
    /// <summary>A new reservation was created and quota consumed.</summary>
    Reserved = 0,
    /// <summary>The exact request replay returned its prior reservation.</summary>
    Replayed = 1,
    /// <summary>The request ID was reused with different reservation input.</summary>
    ReplayConflict = 2,
    /// <summary>The active reservation-count limit would be exceeded.</summary>
    ActiveCountExceeded = 3,
    /// <summary>The active declared-byte limit would be exceeded.</summary>
    ByteQuotaExceeded = 4,
}

/// <summary>Outcomes of atomic reservation cancellation or expiry.</summary>
public enum PrivateMediaUploadReservationMutationStatus
{
    /// <summary>The reservation changed to the requested terminal state.</summary>
    Applied = 0,
    /// <summary>The exact terminal transition was already applied.</summary>
    Replayed = 1,
    /// <summary>No reservation exists.</summary>
    NotFound = 2,
    /// <summary>The authenticated account does not own the reservation.</summary>
    NotOwner = 3,
    /// <summary>The expected reservation revision is stale.</summary>
    RevisionConflict = 4,
    /// <summary>The requested transition is invalid for the current state or time.</summary>
    InvalidState = 5,
}

/// <summary>An atomic reservation-create result.</summary>
/// <param name="Status">The generic create status.</param>
/// <param name="Reservation">The reservation on success or exact replay.</param>
/// <param name="Quota">The resulting owner quota snapshot on success or exact replay.</param>
public sealed record PrivateMediaUploadReserveResult(
    PrivateMediaUploadReserveStatus Status,
    PrivateMediaUploadReservation? Reservation,
    PrivateMediaUploadQuotaSnapshot? Quota);

/// <summary>An atomic reservation terminal-transition result.</summary>
/// <param name="Status">The generic mutation status.</param>
/// <param name="Reservation">The terminal reservation on success or exact replay.</param>
/// <param name="Quota">The resulting owner quota on success or exact replay.</param>
public sealed record PrivateMediaUploadReservationMutationResult(
    PrivateMediaUploadReservationMutationStatus Status,
    PrivateMediaUploadReservation? Reservation,
    PrivateMediaUploadQuotaSnapshot? Quota);

/// <summary>Atomic persistence boundary for future private-upload quota reservations.</summary>
public interface IPrivateMediaUploadReservationRepository
{
    /// <summary>Atomically checks owner quota and creates or replays one reservation.</summary>
    /// <param name="command">The validated reservation command.</param>
    /// <param name="limits">The server-defined owner limits.</param>
    /// <param name="cancellationToken">Cancellation observed before mutation.</param>
    /// <returns>The generic reservation result.</returns>
    ValueTask<PrivateMediaUploadReserveResult> ReserveAsync(
        ReservePrivateMediaUploadCommand command,
        PrivateMediaUploadReservationLimits limits,
        CancellationToken cancellationToken);

    /// <summary>Atomically cancels an owner reservation and releases quota.</summary>
    /// <param name="command">The validated owner cancellation.</param>
    /// <param name="cancellationToken">Cancellation observed before mutation.</param>
    /// <returns>The generic mutation result.</returns>
    ValueTask<PrivateMediaUploadReservationMutationResult> CancelAsync(
        CancelPrivateMediaUploadReservationCommand command,
        CancellationToken cancellationToken);

    /// <summary>Atomically expires a reservation and releases quota.</summary>
    /// <param name="command">The validated server expiry command.</param>
    /// <param name="cancellationToken">Cancellation observed before mutation.</param>
    /// <returns>The generic mutation result.</returns>
    ValueTask<PrivateMediaUploadReservationMutationResult> ExpireAsync(
        ExpirePrivateMediaUploadReservationCommand command,
        CancellationToken cancellationToken);
}

/// <summary>Pure validation for private-upload reservation contracts.</summary>
public static class PrivateMediaUploadReservationContractValidator
{
    /// <summary>The maximum lifetime of an active reservation.</summary>
    public static readonly TimeSpan MaximumReservationLifetime = TimeSpan.FromMinutes(15);

    /// <summary>Validates server-defined reservation limits.</summary>
    /// <param name="value">The untrusted limits.</param>
    public static void Validate(PrivateMediaUploadReservationLimits value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        if (value.MaximumActiveReservations is < 1 or > 100 ||
            value.MaximumReservedBytes is < 1 or > 10L * 1024 * 1024 * 1024)
        {
            throw new ArgumentException("Private-upload reservation limits are invalid.", nameof(value));
        }
    }

    /// <summary>Validates an owner quota snapshot.</summary>
    /// <param name="value">The untrusted snapshot.</param>
    public static void Validate(PrivateMediaUploadQuotaSnapshot value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        if (value.ActiveReservationCount < 0 || value.ReservedBytes < 0 || value.Revision < 0)
        {
            throw new ArgumentException("Private-upload quota values cannot be negative.", nameof(value));
        }

        ValidateUtc(value.UpdatedAt, nameof(value.UpdatedAt));
    }

    /// <summary>Validates a reservation.</summary>
    /// <param name="value">The untrusted reservation.</param>
    public static void Validate(PrivateMediaUploadReservation value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.ReservationId, nameof(value.ReservationId));
        ValidateAdmissibleIntent(value.Intent);
        if (!Enum.IsDefined(value.Status) || value.Revision < 1)
        {
            throw new ArgumentException("Private-upload reservation status or revision is invalid.", nameof(value));
        }

        ValidateUtc(value.CreatedAt, nameof(value.CreatedAt));
        ValidateUtc(value.UpdatedAt, nameof(value.UpdatedAt));
        ValidateUtc(value.ExpiresAt, nameof(value.ExpiresAt));
        if (value.CreatedAt != value.Intent.RequestedAt ||
            value.UpdatedAt < value.CreatedAt ||
            value.ExpiresAt <= value.CreatedAt ||
            value.ExpiresAt - value.CreatedAt > MaximumReservationLifetime)
        {
            throw new ArgumentException("Private-upload reservation timeline is invalid.", nameof(value));
        }
    }

    /// <summary>Validates a reservation-create command.</summary>
    /// <param name="value">The untrusted command.</param>
    public static void Validate(ReservePrivateMediaUploadCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.ReservationId, nameof(value.ReservationId));
        ValidateAdmissibleIntent(value.Intent);
        ValidateUtc(value.ExpiresAt, nameof(value.ExpiresAt));
        if (value.ExpiresAt <= value.Intent.RequestedAt ||
            value.ExpiresAt - value.Intent.RequestedAt > MaximumReservationLifetime)
        {
            throw new ArgumentException("Private-upload reservation expiry is invalid.", nameof(value));
        }
    }

    /// <summary>Validates an owner cancellation command.</summary>
    /// <param name="value">The untrusted command.</param>
    public static void Validate(CancelPrivateMediaUploadReservationCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.ReservationId, nameof(value.ReservationId));
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        ValidateRevision(value.ExpectedRevision);
        ValidateUtc(value.CancelledAt, nameof(value.CancelledAt));
    }

    /// <summary>Validates a server expiry command.</summary>
    /// <param name="value">The untrusted command.</param>
    public static void Validate(ExpirePrivateMediaUploadReservationCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.ReservationId, nameof(value.ReservationId));
        ValidateRevision(value.ExpectedRevision);
        ValidateUtc(value.ObservedAt, nameof(value.ObservedAt));
    }

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported upload-reservation version.");
        }
    }

    private static void ValidateAdmissibleIntent(PrivateMediaUploadIntent intent)
    {
        PrivateMediaUploadAdmissionPolicy.ValidateIntent(intent);
        var account = new UserAccount(
            IdentityContractValidator.CurrentVersion,
            intent.UserAccountId,
            UserAccountStatus.Active,
            intent.RequestedAt,
            intent.RequestedAt);
        var context = new PrivateMediaUploadOwnerContext(
            IdentityContractValidator.CurrentVersion,
            CreatorProfileViewerKind.Authenticated,
            intent.UserAccountId);
        var decision = PrivateMediaUploadAdmissionPolicy.Evaluate(
            new PrivateMediaUploadCapabilities(
                IdentityContractValidator.CurrentVersion,
                AccountsEnabled: true,
                UploadsEnabled: true),
            context,
            account,
            intent);
        if (!decision.Allowed)
        {
            throw new ArgumentException("Reservation intent was not admitted by the private-upload policy.", nameof(intent));
        }
    }

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An opaque ID cannot be empty.", parameterName);
        }
    }

    private static void ValidateRevision(long revision)
    {
        if (revision < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(revision), "Expected revision must be positive.");
        }
    }

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be UTC.", parameterName);
        }
    }
}
