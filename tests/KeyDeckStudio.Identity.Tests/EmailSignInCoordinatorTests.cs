namespace KeyDeckStudio.Identity.Tests;

public sealed class EmailSignInCoordinatorTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task VerifiedPasswordAndActiveAccountAuthenticate()
    {
        var aggregate = VerifiedCredential();
        var repository = new CredentialRepository(aggregate);
        var accountReader = new AccountReader(Account(aggregate));
        var verifier = new PasswordVerifier(EmailPasswordVerificationStatus.Verified);
        var secret = new PasswordSecret();

        var result = await Coordinator(repository, accountReader, verifier).SignInAsync(
            Enabled(),
            Context(),
            aggregate.Credential.Address,
            secret,
            CancellationToken.None);

        Assert.Equal(EmailSignInStatus.Authenticated, result.Status);
        Assert.Equal(aggregate.Credential.UserAccountId, result.UserAccountId);
        Assert.Equal(IdentityPublicOutcome.Accepted, result.PublicResult.Outcome);
        Assert.True(secret.IsDisposed);
        Assert.Equal(1, repository.FindCalls);
        Assert.Equal(1, verifier.VerifyCalls);
        Assert.Equal(1, accountReader.FindCalls);
        Assert.DoesNotContain(
            aggregate.Credential.UserAccountId.ToString(),
            result.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task MissingAddressAndWrongPasswordHaveSamePublicResult()
    {
        var aggregate = VerifiedCredential();
        var context = Context();
        var missing = await Coordinator(
            new CredentialRepository(null),
            new AccountReader(null),
            new PasswordVerifier(EmailPasswordVerificationStatus.Verified)).SignInAsync(
                Enabled(),
                context,
                aggregate.Credential.Address,
                new PasswordSecret(),
                CancellationToken.None);
        var wrong = await Coordinator(
            new CredentialRepository(aggregate),
            new AccountReader(Account(aggregate)),
            new PasswordVerifier(EmailPasswordVerificationStatus.Rejected)).SignInAsync(
                Enabled(),
                context,
                aggregate.Credential.Address,
                new PasswordSecret(),
                CancellationToken.None);

        Assert.Equal(EmailSignInStatus.Rejected, missing.Status);
        Assert.Equal(EmailSignInStatus.Rejected, wrong.Status);
        Assert.Equal(missing.PublicResult, wrong.PublicResult);
        Assert.Equal(
            IdentityPublicErrorCode.AuthenticationFailed,
            missing.PublicResult.ErrorCode);
    }

    [Fact]
    public async Task UnverifiedCredentialSkipsPasswordAndAccountLookup()
    {
        var verified = VerifiedCredential();
        var aggregate = verified with
        {
            Credential = verified.Credential with
            {
                AddressVerifiedAt = null,
                UpdatedAt = Now,
            },
            Revision = 1,
        };
        var verifier = new PasswordVerifier(EmailPasswordVerificationStatus.Verified);
        var accounts = new AccountReader(Account(aggregate));

        var result = await Coordinator(
            new CredentialRepository(aggregate),
            accounts,
            verifier).SignInAsync(
                Enabled(),
                Context(),
                aggregate.Credential.Address,
                new PasswordSecret(),
                CancellationToken.None);

        Assert.Equal(EmailSignInStatus.Rejected, result.Status);
        Assert.Equal(0, verifier.VerifyCalls);
        Assert.Equal(0, accounts.FindCalls);
    }

    [Theory]
    [InlineData(UserAccountStatus.Suspended)]
    [InlineData(UserAccountStatus.DeletionPending)]
    [InlineData(UserAccountStatus.Deleted)]
    public async Task NonActiveAccountIsRejected(UserAccountStatus status)
    {
        var aggregate = VerifiedCredential();

        var result = await Coordinator(
            new CredentialRepository(aggregate),
            new AccountReader(Account(aggregate) with { Status = status }),
            new PasswordVerifier(EmailPasswordVerificationStatus.Verified)).SignInAsync(
                Enabled(),
                Context(),
                aggregate.Credential.Address,
                new PasswordSecret(),
                CancellationToken.None);

        Assert.Equal(EmailSignInStatus.Rejected, result.Status);
        Assert.Null(result.UserAccountId);
    }

    [Fact]
    public async Task MismatchedAccountOwnershipIsRejected()
    {
        var aggregate = VerifiedCredential();

        var result = await Coordinator(
            new CredentialRepository(aggregate),
            new AccountReader(Account(aggregate) with { Id = Guid.NewGuid() }),
            new PasswordVerifier(EmailPasswordVerificationStatus.Verified)).SignInAsync(
                Enabled(),
                Context(),
                aggregate.Credential.Address,
                new PasswordSecret(),
                CancellationToken.None);

        Assert.Equal(EmailSignInStatus.Rejected, result.Status);
        Assert.Null(result.UserAccountId);
    }

    [Fact]
    public async Task DisabledPrerequisiteMakesNoDependencyCall()
    {
        var aggregate = VerifiedCredential();
        var repository = new CredentialRepository(aggregate);
        var accounts = new AccountReader(Account(aggregate));
        var verifier = new PasswordVerifier(EmailPasswordVerificationStatus.Verified);

        var result = await Coordinator(repository, accounts, verifier).SignInAsync(
            EmailAuthenticationPrerequisites.Disabled,
            Context(),
            aggregate.Credential.Address,
            new PasswordSecret(),
            CancellationToken.None);

        Assert.Equal(EmailSignInStatus.Unavailable, result.Status);
        Assert.Equal(0, repository.FindCalls);
        Assert.Equal(0, verifier.VerifyCalls);
        Assert.Equal(0, accounts.FindCalls);
        Assert.Equal(
            IdentityPublicErrorCode.AuthenticationFailed,
            result.PublicResult.ErrorCode);
    }

    [Fact]
    public async Task VerifierUnavailableRemainsGenericAndSkipsAccountLookup()
    {
        var aggregate = VerifiedCredential();
        var accounts = new AccountReader(Account(aggregate));

        var result = await Coordinator(
            new CredentialRepository(aggregate),
            accounts,
            new PasswordVerifier(EmailPasswordVerificationStatus.Unavailable)).SignInAsync(
                Enabled(),
                Context(),
                aggregate.Credential.Address,
                new PasswordSecret(),
                CancellationToken.None);

        Assert.Equal(EmailSignInStatus.Unavailable, result.Status);
        Assert.Equal(
            IdentityPublicErrorCode.AuthenticationFailed,
            result.PublicResult.ErrorCode);
        Assert.Equal(0, accounts.FindCalls);
    }

    [Fact]
    public async Task RepositoryFailureIsClosedAndDisposesSecret()
    {
        var aggregate = VerifiedCredential();
        var secret = new PasswordSecret();
        var repository = new CredentialRepository(aggregate)
        {
            Failure = new InvalidOperationException("storage unavailable"),
        };

        var result = await Coordinator(
            repository,
            new AccountReader(Account(aggregate)),
            new PasswordVerifier(EmailPasswordVerificationStatus.Verified)).SignInAsync(
                Enabled(),
                Context(),
                aggregate.Credential.Address,
                secret,
                CancellationToken.None);

        Assert.Equal(EmailSignInStatus.Unavailable, result.Status);
        Assert.True(secret.IsDisposed);
    }

    [Fact]
    public async Task MalformedPersistedCredentialFailsClosed()
    {
        var aggregate = VerifiedCredential() with { Revision = 0 };

        var result = await Coordinator(
            new CredentialRepository(aggregate),
            new AccountReader(null),
            new PasswordVerifier(EmailPasswordVerificationStatus.Verified)).SignInAsync(
                Enabled(),
                Context(),
                aggregate.Credential.Address,
                new PasswordSecret(),
                CancellationToken.None);

        Assert.Equal(EmailSignInStatus.Unavailable, result.Status);
    }

    [Fact]
    public async Task PreCancellationDisposesSecretBeforeLookup()
    {
        var aggregate = VerifiedCredential();
        var repository = new CredentialRepository(aggregate);
        var secret = new PasswordSecret();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await Coordinator(
                repository,
                new AccountReader(Account(aggregate)),
                new PasswordVerifier(EmailPasswordVerificationStatus.Verified)).SignInAsync(
                    Enabled(),
                    Context(),
                    aggregate.Credential.Address,
                    secret,
                    cancellation.Token));

        Assert.True(secret.IsDisposed);
        Assert.Equal(0, repository.FindCalls);
    }

    [Fact]
    public async Task VerifierCancellationPropagatesAndDisposesSecret()
    {
        var aggregate = VerifiedCredential();
        var secret = new PasswordSecret();
        using var cancellation = new CancellationTokenSource();
        var verifier = new PasswordVerifier(EmailPasswordVerificationStatus.Verified)
        {
            BeforeReturn = cancellation.Cancel,
        };

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await Coordinator(
                new CredentialRepository(aggregate),
                new AccountReader(Account(aggregate)),
                verifier).SignInAsync(
                    Enabled(),
                    Context(),
                    aggregate.Credential.Address,
                    secret,
                    cancellation.Token));

        Assert.True(secret.IsDisposed);
    }

    private static EmailSignInCoordinator Coordinator(
        IEmailCredentialRepository repository,
        IEmailSignInAccountReader accounts,
        IEmailPasswordVerifier verifier) =>
        new(repository, accounts, verifier);

    private static EmailAuthenticationPrerequisites Enabled() =>
        new(1, true, true, true, true, false);

    private static IdentityApiRequestContext Context() =>
        new(1, Guid.NewGuid(), Now, Now.AddMinutes(1), Guid.NewGuid());

    private static EmailCredentialAggregate VerifiedCredential()
    {
        var credential = new EmailCredentialState(
            1,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new CanonicalEmailAddress(1, "user@example.com"),
            Now.AddMinutes(1),
            new EmailPasswordCredentialReference(1, Guid.NewGuid()),
            Now,
            Now.AddMinutes(1));
        return new EmailCredentialAggregate(credential, 2);
    }

    private static UserAccount Account(EmailCredentialAggregate aggregate) =>
        new(
            1,
            aggregate.Credential.UserAccountId,
            UserAccountStatus.Active,
            Now,
            Now.AddMinutes(1));

    private sealed class CredentialRepository(
        EmailCredentialAggregate? aggregate) : IEmailCredentialRepository
    {
        public int FindCalls { get; private set; }
        public Exception? Failure { get; init; }

        public ValueTask<EmailCredentialAggregate?> FindByAddressAsync(
            CanonicalEmailAddress address,
            CancellationToken cancellationToken)
        {
            FindCalls++;
            if (Failure is not null)
            {
                throw Failure;
            }

            return ValueTask.FromResult(aggregate);
        }

        public ValueTask<EmailCredentialTransitionResult> RegisterAsync(
            RegisterEmailCredentialCommand command,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<bool> TryAddProofAsync(
            EmailAuthenticationProofState proof,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<EmailCredentialTransitionResult> VerifyAddressAsync(
            ConsumeEmailProofCommand command,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<EmailCredentialTransitionResult> RecoverPasswordAsync(
            ConsumeEmailProofCommand command,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class AccountReader(UserAccount? account) : IEmailSignInAccountReader
    {
        public int FindCalls { get; private set; }

        public ValueTask<UserAccount?> FindByIdAsync(
            Guid userAccountId,
            CancellationToken cancellationToken)
        {
            FindCalls++;
            return ValueTask.FromResult(account);
        }
    }

    private sealed class PasswordVerifier(
        EmailPasswordVerificationStatus status) : IEmailPasswordVerifier
    {
        public int VerifyCalls { get; private set; }
        public Action? BeforeReturn { get; init; }

        public ValueTask<EmailPasswordVerificationStatus> VerifyAsync(
            EmailPasswordCredentialReference reference,
            IEmailPasswordSecret candidate,
            CancellationToken cancellationToken)
        {
            VerifyCalls++;
            BeforeReturn?.Invoke();
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(status);
        }
    }

    private sealed class PasswordSecret : IEmailPasswordSecret
    {
        private int disposed;

        public int Length => IsDisposed ? 0 : 16;
        public bool IsDisposed => Volatile.Read(ref disposed) != 0;

        public void CopyTo(Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            if (destination.Length < Length)
            {
                throw new ArgumentException(
                    "Destination is too small.",
                    nameof(destination));
            }
        }

        public void Dispose() => Interlocked.Exchange(ref disposed, 1);
    }
}
