namespace KeyDeckStudio.Identity.Tests;

public sealed class EmailAuthenticationContractsTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("User.Name+tag@Example.COM", "user.name+tag@example.com")]
    [InlineData("a@sub.example.com", "a@sub.example.com")]
    public void CanonicalAddressIsBoundedLowercaseAscii(
        string input,
        string expected)
    {
        var result = Assert.IsType<CanonicalEmailAddress>(
            EmailAuthenticationContractPolicy.TryCanonicalize(input));

        Assert.Equal(expected, result.Value);
        EmailAuthenticationContractPolicy.Validate(result);
        Assert.DoesNotContain(expected, result.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" user@example.com")]
    [InlineData("user@example.com ")]
    [InlineData("user")]
    [InlineData("user@@example.com")]
    [InlineData(".user@example.com")]
    [InlineData("user..name@example.com")]
    [InlineData("user@-example.com")]
    [InlineData("user@example")]
    [InlineData("کاربر@example.com")]
    public void InvalidAddressIsRejected(string input)
    {
        Assert.Null(EmailAuthenticationContractPolicy.TryCanonicalize(input));
    }

    [Fact]
    public void CredentialContainsOnlyOpaquePasswordReference()
    {
        var state = Credential();

        EmailAuthenticationContractPolicy.Validate(state);

        Assert.DoesNotContain(state.Address.Value, state.ToString(), StringComparison.Ordinal);
        var properties = typeof(EmailCredentialState).GetProperties();
        Assert.DoesNotContain(properties, property =>
            property.Name.Contains("PasswordHash", StringComparison.OrdinalIgnoreCase) ||
            property.Name.Contains("Plaintext", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(typeof(EmailPasswordCredentialReference),
            Assert.Single(properties, property =>
                property.Name == nameof(EmailCredentialState.PasswordReference)).PropertyType);
    }

    [Fact]
    public void RecoveryStateIsHashedOwnedBoundedAndRedacted()
    {
        var state = Recovery();

        EmailAuthenticationContractPolicy.Validate(state);

        Assert.DoesNotContain(state.TokenHash, state.ToString(), StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(
            () => EmailAuthenticationContractPolicy.Validate(
                state with { ExpiresAt = state.CreatedAt.AddMinutes(31) }));
        Assert.Throws<ArgumentException>(
            () => EmailAuthenticationContractPolicy.Validate(
                state with { TokenHash = "plaintext-token" }));
        Assert.Throws<ArgumentException>(
            () => EmailAuthenticationContractPolicy.Validate(
                state with { ConsumedAt = state.ExpiresAt.AddTicks(1) }));
    }

    [Fact]
    public void DisabledPrerequisitesRejectEveryOperation()
    {
        foreach (var operation in Enum.GetValues<EmailAuthenticationOperation>())
        {
            var decision = EmailAuthenticationContractPolicy.Evaluate(
                EmailAuthenticationPrerequisites.Disabled,
                operation);

            Assert.False(decision.Allowed);
            Assert.Equal(
                EmailAuthenticationStopReason.AccountsDisabled,
                decision.StopReason);
        }
    }

    [Theory]
    [InlineData(EmailAuthenticationOperation.Register)]
    [InlineData(EmailAuthenticationOperation.BeginVerification)]
    [InlineData(EmailAuthenticationOperation.CompleteVerification)]
    [InlineData(EmailAuthenticationOperation.BeginRecovery)]
    [InlineData(EmailAuthenticationOperation.CompleteRecovery)]
    public void DeliveryOperationsRequireIndependentReadiness(
        EmailAuthenticationOperation operation)
    {
        var prerequisites = Enabled() with { RecoveryDeliveryReady = false };

        var decision = EmailAuthenticationContractPolicy.Evaluate(
            prerequisites,
            operation);

        Assert.False(decision.Allowed);
        Assert.Equal(
            EmailAuthenticationStopReason.RecoveryDeliveryUnavailable,
            decision.StopReason);
    }

    [Fact]
    public void SignInDoesNotRequireRecoveryDelivery()
    {
        var decision = EmailAuthenticationContractPolicy.Evaluate(
            Enabled() with { RecoveryDeliveryReady = false },
            EmailAuthenticationOperation.SignIn);

        Assert.True(decision.Allowed);
    }

    [Theory]
    [InlineData(EmailAuthenticationOperation.BeginVerification)]
    [InlineData(EmailAuthenticationOperation.BeginRecovery)]
    public void DeliveryStartNeverRevealsWhetherAddressExists(
        EmailAuthenticationOperation operation)
    {
        var context = Context();

        var exists = EmailAuthenticationContractPolicy.CreatePublicResult(
            context,
            operation,
            internalSucceeded: true);
        var missing = EmailAuthenticationContractPolicy.CreatePublicResult(
            context,
            operation,
            internalSucceeded: false);

        Assert.Equal(exists, missing);
        Assert.Equal(IdentityPublicOutcome.Accepted, missing.Outcome);
        Assert.Null(missing.ErrorCode);
    }

    [Fact]
    public void SignInFailureIsGeneric()
    {
        var result = EmailAuthenticationContractPolicy.CreatePublicResult(
            Context(),
            EmailAuthenticationOperation.SignIn,
            internalSucceeded: false);

        Assert.Equal(IdentityPublicOutcome.Rejected, result.Outcome);
        Assert.Equal(IdentityPublicErrorCode.AuthenticationFailed, result.ErrorCode);
    }

    [Fact]
    public void PasswordPortsAcceptOnlyOwnedSecretAndOpaqueReference()
    {
        var hasherMethod = Assert.Single(typeof(IEmailPasswordHasher).GetMethods());
        var verifierMethod = Assert.Single(typeof(IEmailPasswordVerifier).GetMethods());

        Assert.Equal(typeof(IEmailPasswordSecret), hasherMethod.GetParameters()[0].ParameterType);
        Assert.Equal(
            typeof(EmailPasswordCredentialReference),
            verifierMethod.GetParameters()[0].ParameterType);
        Assert.Equal(typeof(IEmailPasswordSecret), verifierMethod.GetParameters()[1].ParameterType);
        Assert.DoesNotContain(
            hasherMethod.GetParameters().Concat(verifierMethod.GetParameters()),
            parameter => parameter.ParameterType == typeof(string) ||
                parameter.ParameterType == typeof(byte[]));
    }

    [Fact]
    public void PasswordSecretPolicyChecksOnlyOwnershipAndBounds()
    {
        using var valid = new TestPasswordSecret(12);
        using var shortValue = new TestPasswordSecret(11);

        EmailAuthenticationContractPolicy.Validate(valid);
        Assert.Throws<ArgumentException>(
            () => EmailAuthenticationContractPolicy.Validate(shortValue));
        valid.Dispose();
        Assert.Throws<ArgumentException>(
            () => EmailAuthenticationContractPolicy.Validate(valid));
    }

    [Fact]
    public void GenericDeliveryResultStillRequiresRequestIdentity()
    {
        Assert.Throws<ArgumentException>(
            () => EmailAuthenticationContractPolicy.CreatePublicResult(
                Context() with { RequestId = Guid.Empty },
                EmailAuthenticationOperation.BeginRecovery,
                internalSucceeded: false));
    }

    private static EmailAuthenticationPrerequisites Enabled() =>
        new(1, true, true, true, true, true);

    private static EmailCredentialState Credential() =>
        new(
            1,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new CanonicalEmailAddress(1, "user@example.com"),
            Now.AddMinutes(1),
            new EmailPasswordCredentialReference(1, Guid.NewGuid()),
            Now,
            Now.AddMinutes(1));

    private static EmailRecoveryTokenState Recovery() =>
        new(
            1,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Encode(0x44),
            Now,
            Now.AddMinutes(30),
            null);

    private static IdentityApiRequestContext Context() =>
        new(1, Guid.NewGuid(), Now, Now.AddMinutes(1), Guid.NewGuid());

    private static string Encode(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private sealed class TestPasswordSecret(int length) : IEmailPasswordSecret
    {
        private int disposed;

        public int Length => IsDisposed ? 0 : length;

        public bool IsDisposed => Volatile.Read(ref disposed) != 0;

        public void CopyTo(Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            if (destination.Length < length)
            {
                throw new ArgumentException("Destination too small.", nameof(destination));
            }
        }

        public void Dispose() => Interlocked.Exchange(ref disposed, 1);
    }
}
