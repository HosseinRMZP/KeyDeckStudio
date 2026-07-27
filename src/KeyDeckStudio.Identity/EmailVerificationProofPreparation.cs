namespace KeyDeckStudio.Identity;

internal interface IEmailVerificationToken : IDisposable
{
    int Length { get; }
    bool IsDisposed { get; }
    void CopyTo(Span<byte> destination);
}

internal sealed record EmailVerificationProofMaterial(
    Guid ProofId,
    IEmailVerificationToken Token)
{
    public override string ToString() =>
        $"{nameof(EmailVerificationProofMaterial)} {{ ProofId = [REDACTED], Token = [REDACTED] }}";
}

internal interface IEmailVerificationProofSource
{
    EmailVerificationProofMaterial Create();
}

internal interface IEmailVerificationProofHasher
{
    ValueTask<string?> HashAsync(
        IEmailVerificationToken token,
        CancellationToken cancellationToken);
}

internal interface IEmailVerificationProofReservation : IAsyncDisposable
{
    ValueTask<bool> CommitAsync(CancellationToken cancellationToken);
}

internal interface IEmailVerificationProofReservationStore
{
    ValueTask<IEmailVerificationProofReservation?> TryReserveAsync(
        EmailAuthenticationProofState proof,
        CancellationToken cancellationToken);
}

internal enum EmailVerificationDeliveryStatus
{
    Accepted = 0,
    Unavailable = 1,
}

internal interface IEmailVerificationDelivery
{
    ValueTask<EmailVerificationDeliveryStatus> DeliverAsync(
        CanonicalEmailAddress address,
        IEmailVerificationToken token,
        CancellationToken cancellationToken);
}

internal enum EmailVerificationPreparationStatus
{
    Prepared = 0,
    NoAction = 1,
    Unavailable = 2,
}

internal sealed record EmailVerificationPreparationResult(
    EmailVerificationPreparationStatus Status,
    IdentityPublicResult PublicResult);

/// <summary>
/// Unregistered fake-port boundary that keeps only a digest after delivery preparation.
/// </summary>
internal sealed class EmailVerificationProofPreparationCoordinator
{
    private static readonly TimeSpan ProofLifetime = TimeSpan.FromMinutes(30);
    private const int MinimumTokenBytes = 32;
    private const int MaximumTokenBytes = 128;

    private readonly IEmailCredentialRepository credentialRepository;
    private readonly IEmailVerificationProofSource proofSource;
    private readonly IEmailVerificationProofHasher proofHasher;
    private readonly IEmailVerificationProofReservationStore reservationStore;
    private readonly IEmailVerificationDelivery delivery;

    internal EmailVerificationProofPreparationCoordinator(
        IEmailCredentialRepository credentialRepository,
        IEmailVerificationProofSource proofSource,
        IEmailVerificationProofHasher proofHasher,
        IEmailVerificationProofReservationStore reservationStore,
        IEmailVerificationDelivery delivery)
    {
        ArgumentNullException.ThrowIfNull(credentialRepository);
        ArgumentNullException.ThrowIfNull(proofSource);
        ArgumentNullException.ThrowIfNull(proofHasher);
        ArgumentNullException.ThrowIfNull(reservationStore);
        ArgumentNullException.ThrowIfNull(delivery);
        this.credentialRepository = credentialRepository;
        this.proofSource = proofSource;
        this.proofHasher = proofHasher;
        this.reservationStore = reservationStore;
        this.delivery = delivery;
    }

    internal async ValueTask<EmailVerificationPreparationResult> PrepareAsync(
        EmailAuthenticationPrerequisites prerequisites,
        IdentityApiRequestContext context,
        CanonicalEmailAddress address,
        CancellationToken cancellationToken)
    {
        EmailAuthenticationContractPolicy.Validate(address);
        var publicResult = EmailAuthenticationContractPolicy.CreatePublicResult(
            context,
            EmailAuthenticationOperation.BeginVerification,
            internalSucceeded: false);
        var admission = EmailAuthenticationContractPolicy.Evaluate(
            prerequisites,
            EmailAuthenticationOperation.BeginVerification);
        ValidateUtc(context.RequestedAt);
        cancellationToken.ThrowIfCancellationRequested();
        if (!admission.Allowed)
        {
            return Result(EmailVerificationPreparationStatus.Unavailable, publicResult);
        }

        EmailCredentialAggregate? aggregate;
        try
        {
            aggregate = await credentialRepository.FindByAddressAsync(
                address,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return Result(EmailVerificationPreparationStatus.Unavailable, publicResult);
        }

        if (aggregate is null)
        {
            return Result(EmailVerificationPreparationStatus.NoAction, publicResult);
        }

        try
        {
            EmailAuthenticationTransitions.Validate(aggregate);
        }
        catch (ArgumentException)
        {
            return Result(EmailVerificationPreparationStatus.Unavailable, publicResult);
        }

        if (aggregate.Credential.Address != address ||
            aggregate.Credential.AddressVerifiedAt.HasValue)
        {
            return Result(EmailVerificationPreparationStatus.NoAction, publicResult);
        }

        EmailVerificationProofMaterial material;
        try
        {
            material = proofSource.Create();
        }
        catch
        {
            return Result(EmailVerificationPreparationStatus.Unavailable, publicResult);
        }

        if (material is null || material.Token is null)
        {
            return Result(EmailVerificationPreparationStatus.Unavailable, publicResult);
        }

        using var token = material.Token;
        if (material.ProofId == Guid.Empty ||
            token.IsDisposed ||
            token.Length is < MinimumTokenBytes or > MaximumTokenBytes)
        {
            return Result(EmailVerificationPreparationStatus.Unavailable, publicResult);
        }

        string? digest;
        try
        {
            digest = await proofHasher.HashAsync(
                token,
                cancellationToken).ConfigureAwait(false);
            EmailAuthenticationContractPolicy.ValidateCanonicalHash(digest!);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return Result(EmailVerificationPreparationStatus.Unavailable, publicResult);
        }

        var proof = new EmailAuthenticationProofState(
            IdentityContractValidator.CurrentVersion,
            EmailAuthenticationProofPurpose.VerifyAddress,
            new EmailRecoveryTokenState(
                IdentityContractValidator.CurrentVersion,
                material.ProofId,
                aggregate.Credential.Id,
                digest!,
                context.RequestedAt,
                context.RequestedAt.Add(ProofLifetime),
                null));
        EmailAuthenticationTransitions.Validate(proof);

        IEmailVerificationProofReservation? reservation;
        try
        {
            reservation = await reservationStore.TryReserveAsync(
                proof,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return Result(EmailVerificationPreparationStatus.Unavailable, publicResult);
        }

        if (reservation is null)
        {
            return Result(EmailVerificationPreparationStatus.NoAction, publicResult);
        }

        await using (reservation.ConfigureAwait(false))
        {
            EmailVerificationDeliveryStatus deliveryStatus;
            try
            {
                deliveryStatus = await delivery.DeliverAsync(
                    address,
                    token,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return Result(
                    EmailVerificationPreparationStatus.Unavailable,
                    publicResult);
            }

            if (deliveryStatus != EmailVerificationDeliveryStatus.Accepted)
            {
                return Result(
                    EmailVerificationPreparationStatus.Unavailable,
                    publicResult);
            }

            try
            {
                return await reservation.CommitAsync(cancellationToken)
                    .ConfigureAwait(false)
                    ? Result(EmailVerificationPreparationStatus.Prepared, publicResult)
                    : Result(EmailVerificationPreparationStatus.Unavailable, publicResult);
            }
            catch (OperationCanceledException) when (
                cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return Result(
                    EmailVerificationPreparationStatus.Unavailable,
                    publicResult);
            }
        }
    }

    private static void ValidateUtc(DateTimeOffset value)
    {
        if (value.Offset != TimeSpan.Zero ||
            value > DateTimeOffset.MaxValue.Subtract(ProofLifetime))
        {
            throw new ArgumentException(
                "Request time must be bounded UTC.",
                nameof(value));
        }
    }

    private static EmailVerificationPreparationResult Result(
        EmailVerificationPreparationStatus status,
        IdentityPublicResult publicResult) =>
        new(status, publicResult);
}
