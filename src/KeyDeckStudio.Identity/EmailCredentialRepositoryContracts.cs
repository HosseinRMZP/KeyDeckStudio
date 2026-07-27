namespace KeyDeckStudio.Identity;

/// <summary>
/// Atomic disabled email-credential boundary; implementations store no password or plaintext proof.
/// </summary>
internal interface IEmailCredentialRepository
{
    ValueTask<EmailCredentialAggregate?> FindByAddressAsync(
        CanonicalEmailAddress address,
        CancellationToken cancellationToken);

    ValueTask<EmailCredentialTransitionResult> RegisterAsync(
        RegisterEmailCredentialCommand command,
        CancellationToken cancellationToken);

    ValueTask<bool> TryAddProofAsync(
        EmailAuthenticationProofState proof,
        CancellationToken cancellationToken);

    ValueTask<EmailCredentialTransitionResult> VerifyAddressAsync(
        ConsumeEmailProofCommand command,
        CancellationToken cancellationToken);

    ValueTask<EmailCredentialTransitionResult> RecoverPasswordAsync(
        ConsumeEmailProofCommand command,
        CancellationToken cancellationToken);
}
