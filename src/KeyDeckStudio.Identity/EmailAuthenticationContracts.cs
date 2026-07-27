namespace KeyDeckStudio.Identity;

/// <summary>Disabled future email-authentication operations with independent admission.</summary>
public enum EmailAuthenticationOperation
{
    /// <summary>Creates an unverified email credential.</summary>
    Register = 0,
    /// <summary>Attempts authentication with an existing credential.</summary>
    SignIn = 1,
    /// <summary>Requests an address-verification message.</summary>
    BeginVerification = 2,
    /// <summary>Consumes one address-verification proof.</summary>
    CompleteVerification = 3,
    /// <summary>Requests a generic password-recovery message.</summary>
    BeginRecovery = 4,
    /// <summary>Consumes one recovery proof and replaces a credential.</summary>
    CompleteRecovery = 5,
}

/// <summary>A canonical bounded ASCII email identifier whose diagnostics are redacted.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="Value">The canonical lowercase address.</param>
public sealed record CanonicalEmailAddress(int Version, string Value)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CanonicalEmailAddress)} {{ Value = [REDACTED] }}";
}

/// <summary>An opaque reference to password material owned by a reviewed hasher adapter.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="ReferenceId">The opaque credential reference.</param>
public sealed record EmailPasswordCredentialReference(int Version, Guid ReferenceId)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(EmailPasswordCredentialReference)} {{ ReferenceId = [REDACTED] }}";
}

/// <summary>Caller-owned transient password bytes; implementations must clear them on disposal.</summary>
public interface IEmailPasswordSecret : IDisposable
{
    /// <summary>Gets the bounded UTF-8 byte length, or zero after disposal.</summary>
    int Length { get; }

    /// <summary>Gets whether the owned buffer has been cleared.</summary>
    bool IsDisposed { get; }

    /// <summary>Copies bytes into caller-owned memory without exposing the internal buffer.</summary>
    /// <param name="destination">A destination at least <see cref="Length"/> bytes long.</param>
    void CopyTo(Span<byte> destination);
}

/// <summary>Port for a deployment-selected modern password hasher and credential store.</summary>
public interface IEmailPasswordHasher
{
    /// <summary>Creates an opaque credential reference without returning a password hash.</summary>
    /// <param name="password">Caller-owned transient password bytes.</param>
    /// <param name="cancellationToken">Cancellation observed before mutation.</param>
    /// <returns>An opaque reference, or null on closed failure.</returns>
    ValueTask<EmailPasswordCredentialReference?> CreateAsync(
        IEmailPasswordSecret password,
        CancellationToken cancellationToken);
}

/// <summary>Closed password-verification outcomes with no account detail.</summary>
public enum EmailPasswordVerificationStatus
{
    /// <summary>The candidate matched the referenced credential.</summary>
    Verified = 0,
    /// <summary>The candidate did not match.</summary>
    Rejected = 1,
    /// <summary>The credential service could not complete verification.</summary>
    Unavailable = 2,
}

/// <summary>Port for verification by opaque reference; it never accepts a stored hash.</summary>
public interface IEmailPasswordVerifier
{
    /// <summary>Verifies one caller-owned candidate against an opaque credential reference.</summary>
    /// <param name="reference">The opaque stored-credential reference.</param>
    /// <param name="candidate">Caller-owned transient password bytes.</param>
    /// <param name="cancellationToken">Caller cancellation.</param>
    /// <returns>Only a closed verification status.</returns>
    ValueTask<EmailPasswordVerificationStatus> VerifyAsync(
        EmailPasswordCredentialReference reference,
        IEmailPasswordSecret candidate,
        CancellationToken cancellationToken);
}

/// <summary>Future email credential state containing no plaintext password or password hash.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="Id">The opaque email-credential ID.</param>
/// <param name="UserAccountId">The owning account.</param>
/// <param name="Address">The canonical address.</param>
/// <param name="AddressVerifiedAt">The optional UTC verification time.</param>
/// <param name="PasswordReference">The opaque password-credential reference.</param>
/// <param name="CreatedAt">The UTC creation time.</param>
/// <param name="UpdatedAt">The UTC update time.</param>
public sealed record EmailCredentialState(
    int Version,
    Guid Id,
    Guid UserAccountId,
    CanonicalEmailAddress Address,
    DateTimeOffset? AddressVerifiedAt,
    EmailPasswordCredentialReference PasswordReference,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(EmailCredentialState)} {{ Credential = [REDACTED], " +
        $"AddressVerified = {AddressVerifiedAt.HasValue} }}";
}

/// <summary>Hashed, one-use ownership state for verification or recovery delivery.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="Id">The opaque token-record ID.</param>
/// <param name="EmailCredentialId">The owning email credential.</param>
/// <param name="TokenHash">A canonical SHA-256 base64url digest, never the token.</param>
/// <param name="CreatedAt">The UTC creation time.</param>
/// <param name="ExpiresAt">The bounded UTC expiry.</param>
/// <param name="ConsumedAt">The optional one-use consumption time.</param>
public sealed record EmailRecoveryTokenState(
    int Version,
    Guid Id,
    Guid EmailCredentialId,
    string TokenHash,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? ConsumedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(EmailRecoveryTokenState)} {{ Token = [REDACTED], " +
        $"Consumed = {ConsumedAt.HasValue} }}";
}

/// <summary>Independent readiness evidence required before email authentication is considered.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="AccountsEnabled">Whether accounts may be considered.</param>
/// <param name="EmailSignInEnabled">Whether email authentication is independently enabled.</param>
/// <param name="PasswordServiceReady">Whether a reviewed password service is ready.</param>
/// <param name="AbuseProtectionReady">Whether throttling and replay protection are ready.</param>
/// <param name="RecoveryDeliveryReady">Whether bounded verification/recovery delivery is ready.</param>
public sealed record EmailAuthenticationPrerequisites(
    int Version,
    bool AccountsEnabled,
    bool EmailSignInEnabled,
    bool PasswordServiceReady,
    bool AbuseProtectionReady,
    bool RecoveryDeliveryReady)
{
    /// <summary>Gets the default with email authentication fully disabled.</summary>
    public static EmailAuthenticationPrerequisites Disabled { get; } =
        new(IdentityContractValidator.CurrentVersion, false, false, false, false, false);
}

internal enum EmailAuthenticationStopReason
{
    None = 0,
    AccountsDisabled = 1,
    EmailSignInDisabled = 2,
    PasswordServiceUnavailable = 3,
    AbuseProtectionUnavailable = 4,
    RecoveryDeliveryUnavailable = 5,
}

internal sealed record EmailAuthenticationAdmissionDecision(
    bool Allowed,
    EmailAuthenticationStopReason StopReason);

/// <summary>Strict validation and fail-closed admission with no runtime implementation.</summary>
public static class EmailAuthenticationContractPolicy
{
    private static readonly TimeSpan MaximumRecoveryLifetime = TimeSpan.FromMinutes(30);
    private const int MinimumPasswordUtf8Bytes = 12;
    private const int MaximumPasswordUtf8Bytes = 1024;

    /// <summary>Canonicalizes one bounded ASCII address or returns null.</summary>
    /// <param name="value">The untrusted address.</param>
    /// <returns>The canonical lowercase address, or null when invalid.</returns>
    public static CanonicalEmailAddress? TryCanonicalize(string? value)
    {
        if (string.IsNullOrEmpty(value) ||
            value.Length > 254 ||
            value.Any(character => character > '\x7f' || char.IsWhiteSpace(character)))
        {
            return null;
        }

        var separator = value.IndexOf('@');
        if (separator is < 1 or > 64 ||
            separator != value.LastIndexOf('@') ||
            separator == value.Length - 1)
        {
            return null;
        }

        var local = value.AsSpan(0, separator);
        var domain = value.AsSpan(separator + 1);
        if (local[0] == '.' ||
            local[^1] == '.' ||
            local.IndexOf("..", StringComparison.Ordinal) >= 0 ||
            !IsLocalPart(local) ||
            !IsDomain(domain))
        {
            return null;
        }

        return new(
            IdentityContractValidator.CurrentVersion,
            value.ToLowerInvariant());
    }

    /// <summary>Validates a canonical address.</summary>
    /// <param name="value">The address contract.</param>
    public static void Validate(CanonicalEmailAddress value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var canonical = TryCanonicalize(value.Value);
        if (value.Version != IdentityContractValidator.CurrentVersion ||
            canonical is null ||
            !string.Equals(canonical.Value, value.Value, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Email address is not canonical bounded ASCII.",
                nameof(value));
        }
    }

    /// <summary>Validates only bounded ownership state, never password content.</summary>
    /// <param name="value">The caller-owned transient password.</param>
    public static void Validate(IEmailPasswordSecret value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.IsDisposed ||
            value.Length is < MinimumPasswordUtf8Bytes or > MaximumPasswordUtf8Bytes)
        {
            throw new ArgumentException(
                "Password input must be an available bounded owned secret.",
                nameof(value));
        }
    }

    /// <summary>Validates future credential state without resolving password material.</summary>
    /// <param name="value">The untrusted state.</param>
    public static void Validate(EmailCredentialState value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.Id, nameof(value.Id));
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        Validate(value.Address);
        Validate(value.PasswordReference);
        ValidateUtc(value.CreatedAt, nameof(value.CreatedAt));
        ValidateUtc(value.UpdatedAt, nameof(value.UpdatedAt));
        if (value.AddressVerifiedAt.HasValue)
        {
            ValidateUtc(value.AddressVerifiedAt.Value, nameof(value.AddressVerifiedAt));
        }

        if (value.UpdatedAt < value.CreatedAt ||
            value.AddressVerifiedAt < value.CreatedAt ||
            value.AddressVerifiedAt > value.UpdatedAt)
        {
            throw new ArgumentException(
                "Email credential timeline is inconsistent.",
                nameof(value));
        }
    }

    /// <summary>Validates a bounded hashed one-use recovery state.</summary>
    /// <param name="value">The untrusted state.</param>
    public static void Validate(EmailRecoveryTokenState value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.Id, nameof(value.Id));
        ValidateId(value.EmailCredentialId, nameof(value.EmailCredentialId));
        ValidateCanonicalHash(value.TokenHash);
        ValidateUtc(value.CreatedAt, nameof(value.CreatedAt));
        ValidateUtc(value.ExpiresAt, nameof(value.ExpiresAt));
        if (value.ConsumedAt.HasValue)
        {
            ValidateUtc(value.ConsumedAt.Value, nameof(value.ConsumedAt));
        }

        if (value.ExpiresAt <= value.CreatedAt ||
            value.ExpiresAt - value.CreatedAt > MaximumRecoveryLifetime ||
            value.ConsumedAt < value.CreatedAt ||
            value.ConsumedAt > value.ExpiresAt)
        {
            throw new ArgumentException(
                "Email recovery-token timeline is inconsistent.",
                nameof(value));
        }
    }

    internal static EmailAuthenticationAdmissionDecision Evaluate(
        EmailAuthenticationPrerequisites prerequisites,
        EmailAuthenticationOperation operation)
    {
        ArgumentNullException.ThrowIfNull(prerequisites);
        ValidateVersion(prerequisites.Version);
        if (!Enum.IsDefined(operation))
        {
            throw new ArgumentOutOfRangeException(nameof(operation));
        }

        if (!prerequisites.AccountsEnabled)
        {
            return Deny(EmailAuthenticationStopReason.AccountsDisabled);
        }

        if (!prerequisites.EmailSignInEnabled)
        {
            return Deny(EmailAuthenticationStopReason.EmailSignInDisabled);
        }

        if (!prerequisites.PasswordServiceReady)
        {
            return Deny(EmailAuthenticationStopReason.PasswordServiceUnavailable);
        }

        if (!prerequisites.AbuseProtectionReady)
        {
            return Deny(EmailAuthenticationStopReason.AbuseProtectionUnavailable);
        }

        if (RequiresDelivery(operation) && !prerequisites.RecoveryDeliveryReady)
        {
            return Deny(EmailAuthenticationStopReason.RecoveryDeliveryUnavailable);
        }

        return new(true, EmailAuthenticationStopReason.None);
    }

    /// <summary>Creates a generic result that never identifies an address or account.</summary>
    /// <param name="context">The validated transport context.</param>
    /// <param name="operation">The email operation.</param>
    /// <param name="internalSucceeded">Whether internal processing succeeded.</param>
    /// <returns>A generic non-enumerating public result.</returns>
    public static IdentityPublicResult CreatePublicResult(
        IdentityApiRequestContext context,
        EmailAuthenticationOperation operation,
        bool internalSucceeded)
    {
        ArgumentNullException.ThrowIfNull(context);
        ValidateVersion(context.Version);
        ValidateId(context.RequestId, nameof(context.RequestId));
        if (!Enum.IsDefined(operation))
        {
            throw new ArgumentOutOfRangeException(nameof(operation));
        }

        if (operation is EmailAuthenticationOperation.BeginVerification or
            EmailAuthenticationOperation.BeginRecovery)
        {
            return new(
                IdentityContractValidator.CurrentVersion,
                context.RequestId,
                IdentityPublicOutcome.Accepted,
                null);
        }

        return internalSucceeded
            ? new(
                IdentityContractValidator.CurrentVersion,
                context.RequestId,
                IdentityPublicOutcome.Accepted,
                null)
            : IdentityApiContractValidator.CreatePublicFailure(
                context,
                IdentityPublicErrorCode.AuthenticationFailed);
    }

    internal static void Validate(EmailPasswordCredentialReference value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.ReferenceId, nameof(value.ReferenceId));
    }

    private static bool RequiresDelivery(EmailAuthenticationOperation operation) =>
        operation is EmailAuthenticationOperation.Register or
            EmailAuthenticationOperation.BeginVerification or
            EmailAuthenticationOperation.CompleteVerification or
            EmailAuthenticationOperation.BeginRecovery or
            EmailAuthenticationOperation.CompleteRecovery;

    private static bool IsLocalCharacter(char character) =>
        char.IsAsciiLetterOrDigit(character) ||
        "!#$%&'*+-/=?^_`{|}~.".Contains(character, StringComparison.Ordinal);

    private static bool IsLocalPart(ReadOnlySpan<char> local)
    {
        foreach (var character in local)
        {
            if (!IsLocalCharacter(character))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsDomain(ReadOnlySpan<char> domain)
    {
        if (domain.Length is < 3 or > 189 ||
            domain[0] == '.' ||
            domain[^1] == '.' ||
            domain.IndexOf("..", StringComparison.Ordinal) >= 0)
        {
            return false;
        }

        foreach (var label in domain.ToString().Split('.'))
        {
            if (label.Length is < 1 or > 63 ||
                label[0] == '-' ||
                label[^1] == '-' ||
                label.Any(character =>
                    !char.IsAsciiLetterOrDigit(character) && character != '-'))
            {
                return false;
            }
        }

        return domain.Contains('.');
    }

    internal static void ValidateCanonicalHash(string value)
    {
        if (string.IsNullOrEmpty(value) ||
            value.Length != 43 ||
            value.Any(character =>
                !char.IsAsciiLetterOrDigit(character) &&
                character is not '-' and not '_'))
        {
            throw new ArgumentException(
                "Recovery token hash must be canonical SHA-256 base64url.",
                nameof(value));
        }

        Span<byte> decoded = stackalloc byte[32];
        var padded = value.Replace('-', '+').Replace('_', '/') + "=";
        if (!Convert.TryFromBase64String(padded, decoded, out var written) ||
            written != decoded.Length ||
            !string.Equals(
                Convert.ToBase64String(decoded)
                    .TrimEnd('=')
                    .Replace('+', '-')
                    .Replace('/', '_'),
                value,
                StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Recovery token hash must be canonical SHA-256 base64url.",
                nameof(value));
        }
    }

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(
                nameof(version),
                "Unsupported email-authentication contract version.");
        }
    }

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("Opaque ID cannot be empty.", parameterName);
        }
    }

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be UTC.", parameterName);
        }
    }

    private static EmailAuthenticationAdmissionDecision Deny(
        EmailAuthenticationStopReason reason) =>
        new(false, reason);
}
