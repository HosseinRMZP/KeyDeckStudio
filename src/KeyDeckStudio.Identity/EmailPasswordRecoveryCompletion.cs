namespace KeyDeckStudio.Identity;

internal sealed record CompleteEmailPasswordRecoveryRequest(
    int Version,
    IdentityApiRequestContext Context,
    Guid CredentialId,
    Guid ProofId,
    long ExpectedRevision,
    DateTimeOffset ConsumedAt,
    EmailPasswordCredentialReference ReplacementPasswordReference);

internal enum EmailPasswordRecoveryCompletionStatus
{
    PasswordReplaced = 0,
    AlreadyApplied = 1,
    Rejected = 2,
    Unavailable = 3,
}

internal sealed record EmailPasswordRecoveryCompletionResult(
    EmailPasswordRecoveryCompletionStatus Status,
    IdentityPublicResult PublicResult);

/// <summary>
/// Unregistered recovery completion over a digest and replacement opaque reference.
/// </summary>
internal sealed class EmailPasswordRecoveryCompletionCoordinator
{
    private readonly IEmailVerificationProofHasher proofHasher;
    private readonly IEmailCredentialRepository credentialRepository;

    internal EmailPasswordRecoveryCompletionCoordinator(
        IEmailVerificationProofHasher proofHasher,
        IEmailCredentialRepository credentialRepository)
    {
        ArgumentNullException.ThrowIfNull(proofHasher);
        ArgumentNullException.ThrowIfNull(credentialRepository);
        this.proofHasher = proofHasher;
        this.credentialRepository = credentialRepository;
    }

    internal async ValueTask<EmailPasswordRecoveryCompletionResult> CompleteAsync(
        EmailAuthenticationPrerequisites prerequisites,
        CompleteEmailPasswordRecoveryRequest request,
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
                EmailAuthenticationOperation.CompleteRecovery);
            var failure = EmailAuthenticationContractPolicy.CreatePublicResult(
                request.Context,
                EmailAuthenticationOperation.CompleteRecovery,
                internalSucceeded: false);
            cancellationToken.ThrowIfCancellationRequested();
            if (!admission.Allowed)
            {
                return new(
                    EmailPasswordRecoveryCompletionStatus.Unavailable,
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
                    EmailPasswordRecoveryCompletionStatus.Unavailable,
                    failure);
            }

            EmailCredentialTransitionResult transition;
            try
            {
                transition = await credentialRepository.RecoverPasswordAsync(
                    new ConsumeEmailProofCommand(
                        IdentityContractValidator.CurrentVersion,
                        request.CredentialId,
                        request.ProofId,
                        request.ExpectedRevision,
                        digest!,
                        request.ConsumedAt,
                        request.ReplacementPasswordReference),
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
                    EmailPasswordRecoveryCompletionStatus.Unavailable,
                    failure);
            }

            return transition.Status switch
            {
                EmailCredentialTransitionStatus.PasswordReplaced =>
                    new(
                        EmailPasswordRecoveryCompletionStatus.PasswordReplaced,
                        transition.ToPublicResult(request.Context.RequestId)),
                EmailCredentialTransitionStatus.AlreadyApplied =>
                    new(
                        EmailPasswordRecoveryCompletionStatus.AlreadyApplied,
                        transition.ToPublicResult(request.Context.RequestId)),
                _ => new(
                    EmailPasswordRecoveryCompletionStatus.Rejected,
                    failure),
            };
        }
    }

    private static void Validate(CompleteEmailPasswordRecoveryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentOutOfRangeException.ThrowIfNotEqual(
            request.Version,
            IdentityContractValidator.CurrentVersion);
        EmailAuthenticationContractPolicy.CreatePublicResult(
            request.Context,
            EmailAuthenticationOperation.CompleteRecovery,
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

        EmailAuthenticationContractPolicy.Validate(
            request.ReplacementPasswordReference);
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
