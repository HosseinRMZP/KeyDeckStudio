namespace KeyDeckStudio.Identity.Tests;

internal sealed class InMemoryEmailCredentialRepository :
    IEmailCredentialRepository
{
    private readonly object sync = new();
    private readonly Dictionary<string, EmailCredentialAggregate> byAddress =
        new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, string> addressByCredential = [];
    private readonly Dictionary<Guid, EmailAuthenticationProofState> proofs = [];

    public ValueTask<EmailCredentialAggregate?> FindByAddressAsync(
        CanonicalEmailAddress address,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EmailAuthenticationContractPolicy.Validate(address);
        lock (sync)
        {
            return ValueTask.FromResult(
                byAddress.TryGetValue(address.Value, out var aggregate)
                    ? aggregate
                    : null);
        }
    }

    public ValueTask<EmailCredentialTransitionResult> RegisterAsync(
        RegisterEmailCredentialCommand command,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EmailAuthenticationTransitions.Validate(command);
        lock (sync)
        {
            byAddress.TryGetValue(command.Address.Value, out var existing);
            var result = EmailAuthenticationTransitions.Register(
                command,
                existing);
            if (result.Status == EmailCredentialTransitionStatus.Registered)
            {
                var aggregate = result.Aggregate!;
                byAddress.Add(command.Address.Value, aggregate);
                addressByCredential.Add(
                    aggregate.Credential.Id,
                    command.Address.Value);
            }

            return ValueTask.FromResult(result);
        }
    }

    public ValueTask<bool> TryAddProofAsync(
        EmailAuthenticationProofState proof,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EmailAuthenticationTransitions.Validate(proof);
        lock (sync)
        {
            if (!addressByCredential.TryGetValue(
                    proof.Token.EmailCredentialId,
                    out var address) ||
                proofs.ContainsKey(proof.Token.Id) ||
                proofs.Values.Any(existing =>
                    existing.Token.EmailCredentialId ==
                        proof.Token.EmailCredentialId &&
                    existing.Purpose == proof.Purpose &&
                    !existing.Token.ConsumedAt.HasValue))
            {
                return ValueTask.FromResult(false);
            }

            var aggregate = byAddress[address];
            if (proof.Token.CreatedAt < aggregate.Credential.UpdatedAt)
            {
                return ValueTask.FromResult(false);
            }

            proofs.Add(proof.Token.Id, proof);
            return ValueTask.FromResult(true);
        }
    }

    public ValueTask<EmailCredentialTransitionResult> VerifyAddressAsync(
        ConsumeEmailProofCommand command,
        CancellationToken cancellationToken) =>
        ConsumeAsync(
            command,
            EmailAuthenticationProofPurpose.VerifyAddress,
            cancellationToken);

    public ValueTask<EmailCredentialTransitionResult> RecoverPasswordAsync(
        ConsumeEmailProofCommand command,
        CancellationToken cancellationToken) =>
        ConsumeAsync(
            command,
            EmailAuthenticationProofPurpose.RecoverPassword,
            cancellationToken);

    private ValueTask<EmailCredentialTransitionResult> ConsumeAsync(
        ConsumeEmailProofCommand command,
        EmailAuthenticationProofPurpose purpose,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EmailAuthenticationTransitions.Validate(command);
        lock (sync)
        {
            if (!addressByCredential.TryGetValue(
                    command.CredentialId,
                    out var address) ||
                !proofs.TryGetValue(command.ProofId, out var proof))
            {
                return ValueTask.FromResult(
                    new EmailCredentialTransitionResult(
                        EmailCredentialTransitionStatus.ProofRejected,
                        null,
                        null));
            }

            var aggregate = byAddress[address];
            var result = purpose ==
                EmailAuthenticationProofPurpose.VerifyAddress
                ? EmailAuthenticationTransitions.VerifyAddress(
                    aggregate,
                    proof,
                    command)
                : EmailAuthenticationTransitions.RecoverPassword(
                    aggregate,
                    proof,
                    command);
            if (result.Aggregate is not null &&
                result.Proof is not null &&
                result.Status is
                    EmailCredentialTransitionStatus.AddressVerified or
                    EmailCredentialTransitionStatus.PasswordReplaced)
            {
                byAddress[address] = result.Aggregate;
                proofs[command.ProofId] = result.Proof;
            }

            return ValueTask.FromResult(result);
        }
    }
}
