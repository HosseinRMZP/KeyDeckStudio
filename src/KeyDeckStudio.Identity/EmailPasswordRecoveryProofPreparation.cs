namespace KeyDeckStudio.Identity;

internal interface IEmailPasswordRecoveryDelivery
{
    ValueTask<EmailVerificationDeliveryStatus> DeliverAsync(
        CanonicalEmailAddress address,
        IEmailVerificationToken token,
        CancellationToken cancellationToken);
}

internal enum EmailPasswordRecoveryPreparationStatus
{
    Prepared = 0,
    NoAction = 1,
    Unavailable = 2,
}

internal sealed record EmailPasswordRecoveryPreparationResult(
    EmailPasswordRecoveryPreparationStatus Status,
    IdentityPublicResult PublicResult);

/// <summary>
/// Unregistered recovery preparation that retains only a purpose-bound digest.
/// </summary>
internal sealed class EmailPasswordRecoveryProofPreparationCoordinator
{
    private static readonly TimeSpan ProofLifetime = TimeSpan.FromMinutes(30);
    private readonly IEmailCredentialRepository credentialRepository;
    private readonly IEmailVerificationProofSource proofSource;
    private readonly IEmailVerificationProofHasher proofHasher;
    private readonly IEmailVerificationProofReservationStore reservationStore;
    private readonly IEmailPasswordRecoveryDelivery delivery;

    internal EmailPasswordRecoveryProofPreparationCoordinator(
        IEmailCredentialRepository credentialRepository,
        IEmailVerificationProofSource proofSource,
        IEmailVerificationProofHasher proofHasher,
        IEmailVerificationProofReservationStore reservationStore,
        IEmailPasswordRecoveryDelivery delivery)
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

    internal async ValueTask<EmailPasswordRecoveryPreparationResult> PrepareAsync(
        EmailAuthenticationPrerequisites prerequisites,
        IdentityApiRequestContext context,
        CanonicalEmailAddress address,
        CancellationToken cancellationToken)
    {
        EmailAuthenticationContractPolicy.Validate(address);
        var publicResult = EmailAuthenticationContractPolicy.CreatePublicResult(
            context,
            EmailAuthenticationOperation.BeginRecovery,
            internalSucceeded: false);
        var admission = EmailAuthenticationContractPolicy.Evaluate(
            prerequisites,
            EmailAuthenticationOperation.BeginRecovery);
        ValidateRequestedAt(context.RequestedAt);
        cancellationToken.ThrowIfCancellationRequested();
        if (!admission.Allowed)
        {
            return Result(
                EmailPasswordRecoveryPreparationStatus.Unavailable,
                publicResult);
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
            return Result(
                EmailPasswordRecoveryPreparationStatus.Unavailable,
                publicResult);
        }

        if (aggregate is null)
        {
            return Result(
                EmailPasswordRecoveryPreparationStatus.NoAction,
                publicResult);
        }

        try
        {
            EmailAuthenticationTransitions.Validate(aggregate);
        }
        catch (ArgumentException)
        {
            return Result(
                EmailPasswordRecoveryPreparationStatus.Unavailable,
                publicResult);
        }

        if (aggregate.Credential.Address != address ||
            !aggregate.Credential.AddressVerifiedAt.HasValue)
        {
            return Result(
                EmailPasswordRecoveryPreparationStatus.NoAction,
                publicResult);
        }

        EmailVerificationProofMaterial material;
        try
        {
            material = proofSource.Create();
        }
        catch
        {
            return Result(
                EmailPasswordRecoveryPreparationStatus.Unavailable,
                publicResult);
        }

        if (material is null || material.Token is null)
        {
            return Result(
                EmailPasswordRecoveryPreparationStatus.Unavailable,
                publicResult);
        }

        using var token = material.Token;
        if (material.ProofId == Guid.Empty ||
            token.IsDisposed ||
            token.Length is < 32 or > 128)
        {
            return Result(
                EmailPasswordRecoveryPreparationStatus.Unavailable,
                publicResult);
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
            return Result(
                EmailPasswordRecoveryPreparationStatus.Unavailable,
                publicResult);
        }

        var proof = new EmailAuthenticationProofState(
            IdentityContractValidator.CurrentVersion,
            EmailAuthenticationProofPurpose.RecoverPassword,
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
            return Result(
                EmailPasswordRecoveryPreparationStatus.Unavailable,
                publicResult);
        }

        if (reservation is null)
        {
            return Result(
                EmailPasswordRecoveryPreparationStatus.NoAction,
                publicResult);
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
                    EmailPasswordRecoveryPreparationStatus.Unavailable,
                    publicResult);
            }

            if (deliveryStatus != EmailVerificationDeliveryStatus.Accepted)
            {
                return Result(
                    EmailPasswordRecoveryPreparationStatus.Unavailable,
                    publicResult);
            }

            try
            {
                return await reservation.CommitAsync(cancellationToken)
                    .ConfigureAwait(false)
                    ? Result(
                        EmailPasswordRecoveryPreparationStatus.Prepared,
                        publicResult)
                    : Result(
                        EmailPasswordRecoveryPreparationStatus.Unavailable,
                        publicResult);
            }
            catch (OperationCanceledException) when (
                cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return Result(
                    EmailPasswordRecoveryPreparationStatus.Unavailable,
                    publicResult);
            }
        }
    }

    private static void ValidateRequestedAt(DateTimeOffset value)
    {
        if (value.Offset != TimeSpan.Zero ||
            value > DateTimeOffset.MaxValue.Subtract(ProofLifetime))
        {
            throw new ArgumentException(
                "Request time must be bounded UTC.",
                nameof(value));
        }
    }

    private static EmailPasswordRecoveryPreparationResult Result(
        EmailPasswordRecoveryPreparationStatus status,
        IdentityPublicResult publicResult) =>
        new(status, publicResult);
}
