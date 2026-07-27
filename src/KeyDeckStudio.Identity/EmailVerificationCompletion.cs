namespace KeyDeckStudio.Identity;

internal sealed record CompleteEmailVerificationRequest(
    int Version,
    IdentityApiRequestContext Context,
    Guid CredentialId,
    Guid ProofId,
    long ExpectedRevision,
    DateTimeOffset ConsumedAt);

internal enum EmailVerificationCompletionStatus
{
    Verified = 0,
    AlreadyApplied = 1,
    Rejected = 2,
    Unavailable = 3,
}

internal sealed record EmailVerificationCompletionResult(
    EmailVerificationCompletionStatus Status,
    IdentityPublicResult PublicResult);

/// <summary>
/// Unregistered completion boundary that hashes and disposes one presented token.
/// </summary>
internal sealed class EmailVerificationCompletionCoordinator
{
    private readonly IEmailVerificationProofHasher proofHasher;
    private readonly IEmailCredentialRepository credentialRepository;

    internal EmailVerificationCompletionCoordinator(
        IEmailVerificationProofHasher proofHasher,
        IEmailCredentialRepository credentialRepository)
    {
        ArgumentNullException.ThrowIfNull(proofHasher);
        ArgumentNullException.ThrowIfNull(credentialRepository);
        this.proofHasher = proofHasher;
        this.credentialRepository = credentialRepository;
    }

    internal async ValueTask<EmailVerificationCompletionResult> CompleteAsync(
        EmailAuthenticationPrerequisites prerequisites,
        CompleteEmailVerificationRequest request,
        IEmailVerificationToken ownedToken,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ownedToken);
        using (ownedToken)
        {
            Validate(request);
            Validate(ownedToken);
            var admission = EmailAuthenticationContractPolicy.Evaluate(
                prerequisites,
                EmailAuthenticationOperation.CompleteVerification);
            var failure = EmailAuthenticationContractPolicy.CreatePublicResult(
                request.Context,
                EmailAuthenticationOperation.CompleteVerification,
                internalSucceeded: false);
            cancellationToken.ThrowIfCancellationRequested();
            if (!admission.Allowed)
            {
                return new(
                    EmailVerificationCompletionStatus.Unavailable,
                    failure);
            }

            string? digest;
            try
            {
                digest = await proofHasher.HashAsync(
                    ownedToken,
                    cancellationToken).ConfigureAwait(false);
                EmailAuthenticationContractPolicy.ValidateCanonicalHash(digest!);
            }
            catch (OperationCanceledException) when (
                cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return new(
                    EmailVerificationCompletionStatus.Unavailable,
                    failure);
            }

            EmailCredentialTransitionResult transition;
            try
            {
                transition = await credentialRepository.VerifyAddressAsync(
                    new ConsumeEmailProofCommand(
                        IdentityContractValidator.CurrentVersion,
                        request.CredentialId,
                        request.ProofId,
                        request.ExpectedRevision,
                        digest!,
                        request.ConsumedAt,
                        null),
                    cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (
                cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return new(
                    EmailVerificationCompletionStatus.Unavailable,
                    failure);
            }

            return transition.Status switch
            {
                EmailCredentialTransitionStatus.AddressVerified =>
                    new(
                        EmailVerificationCompletionStatus.Verified,
                        transition.ToPublicResult(request.Context.RequestId)),
                EmailCredentialTransitionStatus.AlreadyApplied =>
                    new(
                        EmailVerificationCompletionStatus.AlreadyApplied,
                        transition.ToPublicResult(request.Context.RequestId)),
                _ => new(
                    EmailVerificationCompletionStatus.Rejected,
                    failure),
            };
        }
    }

    private static void Validate(CompleteEmailVerificationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentOutOfRangeException.ThrowIfNotEqual(
            request.Version,
            IdentityContractValidator.CurrentVersion);
        EmailAuthenticationContractPolicy.CreatePublicResult(
            request.Context,
            EmailAuthenticationOperation.CompleteVerification,
            internalSucceeded: false);
        if (request.CredentialId == Guid.Empty ||
            request.ProofId == Guid.Empty)
        {
            throw new ArgumentException(
                "Credential and proof IDs cannot be empty.",
                nameof(request));
        }

        if (request.ExpectedRevision < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request),
                "Expected revision must be positive.");
        }

        if (request.ConsumedAt.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException(
                "Consumption time must be UTC.",
                nameof(request));
        }
    }

    private static void Validate(IEmailVerificationToken token)
    {
        if (token.IsDisposed || token.Length is < 32 or > 128)
        {
            throw new ArgumentException(
                "Presented token must be bounded and owned.",
                nameof(token));
        }
    }
}
