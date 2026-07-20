using System.Security.Cryptography;
using System.Text;

namespace KeyDeckStudio.Identity;

/// <summary>Generic public outcomes that do not disclose internal identity state.</summary>
public enum IdentityPublicOutcome
{
    /// <summary>The transport-neutral request was accepted.</summary>
    Accepted = 0,
    /// <summary>The request was rejected with a generic public error.</summary>
    Rejected = 1,
}

/// <summary>Generic public errors safe to return without an account-existence oracle.</summary>
public enum IdentityPublicErrorCode
{
    /// <summary>The request was malformed or unsupported.</summary>
    InvalidRequest = 0,
    /// <summary>The request deadline elapsed.</summary>
    RequestExpired = 1,
    /// <summary>Authentication could not be completed.</summary>
    AuthenticationFailed = 2,
    /// <summary>Policy rejected the operation without further detail.</summary>
    RequestRejected = 3,
    /// <summary>The operation is temporarily unavailable.</summary>
    TemporarilyUnavailable = 4,
}

/// <summary>Common bounded metadata for a future transport adapter.</summary>
/// <param name="Version">The protocol version.</param>
/// <param name="RequestId">The unique request ID.</param>
/// <param name="RequestedAt">The UTC creation time.</param>
/// <param name="DeadlineAt">The UTC deadline, at most two minutes later.</param>
/// <param name="CancellationReferenceId">An opaque ID used only to correlate cancellation.</param>
public sealed record IdentityApiRequestContext(
    int Version,
    Guid RequestId,
    DateTimeOffset RequestedAt,
    DateTimeOffset DeadlineAt,
    Guid CancellationReferenceId);

/// <summary>A transport-neutral authorization-start request containing no verifier.</summary>
/// <param name="Context">The bounded request metadata.</param>
/// <param name="RedirectUri">The exact loopback redirect URI.</param>
/// <param name="PkceChallenge">The S256 proof-key challenge.</param>
/// <param name="StateHash">A keyed hash of client state.</param>
/// <param name="NonceHash">A keyed hash of the OpenID nonce.</param>
public sealed record AuthorizationStartApiRequest(
    IdentityApiRequestContext Context,
    Uri RedirectUri,
    PkceChallenge PkceChallenge,
    string StateHash,
    string NonceHash)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(AuthorizationStartApiRequest)} {{ RequestId = {Context.RequestId}, ProofValues = [REDACTED] }}";
}

/// <summary>A provider-callback completion after provider validation outside this contract.</summary>
/// <param name="Context">The bounded request metadata.</param>
/// <param name="AuthorizationAttemptId">The opaque authorization-attempt ID.</param>
/// <param name="StateHash">The keyed state hash.</param>
/// <param name="NonceHash">The keyed nonce hash.</param>
/// <param name="VerifiedIdentity">The already verified issuer and subject.</param>
public sealed record ProviderCallbackCompletionApiRequest(
    IdentityApiRequestContext Context,
    Guid AuthorizationAttemptId,
    string StateHash,
    string NonceHash,
    ExternalIdentityKey VerifiedIdentity)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(ProviderCallbackCompletionApiRequest)} {{ RequestId = {Context.RequestId}, CallbackValues = [REDACTED] }}";
}

/// <summary>A transport-neutral authorization-code redemption request using pre-hashed values.</summary>
/// <param name="Context">The bounded request metadata.</param>
/// <param name="Redemption">The pre-hashed redemption.</param>
public sealed record AuthorizationCodeRedeemApiRequest(
    IdentityApiRequestContext Context,
    AuthorizationCodeRedemption Redemption)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(AuthorizationCodeRedeemApiRequest)} {{ RequestId = {Context.RequestId}, Redemption = [REDACTED] }}";
}

/// <summary>A refresh request after a transport adapter hashes the presented credential.</summary>
/// <param name="Context">The bounded request metadata.</param>
/// <param name="SessionId">The opaque session ID.</param>
/// <param name="RefreshCredentialHash">The keyed hash, never a plaintext refresh token.</param>
public sealed record RefreshSessionApiRequest(
    IdentityApiRequestContext Context,
    Guid SessionId,
    string RefreshCredentialHash)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(RefreshSessionApiRequest)} {{ RequestId = {Context.RequestId}, SessionId = {SessionId}, RefreshCredentialHash = [REDACTED] }}";
}

/// <summary>A transport-neutral single-session logout request.</summary>
/// <param name="Context">The bounded request metadata.</param>
/// <param name="SessionId">The authenticated session ID.</param>
public sealed record LogoutApiRequest(IdentityApiRequestContext Context, Guid SessionId);

/// <summary>A transport-neutral account-wide logout request.</summary>
/// <param name="Context">The bounded request metadata.</param>
/// <param name="UserAccountId">The authenticated account ID.</param>
public sealed record LogoutAllApiRequest(IdentityApiRequestContext Context, Guid UserAccountId);

/// <summary>A minimal public result with no provider, account, or credential details.</summary>
/// <param name="Version">The protocol version.</param>
/// <param name="RequestId">The correlated request ID.</param>
/// <param name="Outcome">The generic outcome.</param>
/// <param name="ErrorCode">A generic error only when rejected.</param>
public sealed record IdentityPublicResult(
    int Version,
    Guid RequestId,
    IdentityPublicOutcome Outcome,
    IdentityPublicErrorCode? ErrorCode);

/// <summary>Pure validation policy for future transport adapters.</summary>
public static class IdentityApiContractValidator
{
    private static readonly TimeSpan MaximumRequestLifetime = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan MaximumFutureClockSkew = TimeSpan.FromSeconds(30);

    /// <summary>Validates authorization-start input.</summary>
    /// <param name="value">The untrusted request.</param>
    /// <param name="observedAt">The current UTC time.</param>
    public static void Validate(AuthorizationStartApiRequest value, DateTimeOffset observedAt)
    {
        ArgumentNullException.ThrowIfNull(value);
        Validate(value.Context, observedAt);
        AuthorizationContractValidator.ValidateLoopbackRedirectUri(value.RedirectUri);
        AuthorizationContractValidator.Validate(value.PkceChallenge);
        ValidateEncodedHash(value.StateHash, nameof(value.StateHash));
        ValidateEncodedHash(value.NonceHash, nameof(value.NonceHash));
        ValidateIndependentProofs(value.StateHash, value.NonceHash);
    }

    /// <summary>Validates provider-callback completion input.</summary>
    /// <param name="value">The untrusted request.</param>
    /// <param name="observedAt">The current UTC time.</param>
    public static void Validate(ProviderCallbackCompletionApiRequest value, DateTimeOffset observedAt)
    {
        ArgumentNullException.ThrowIfNull(value);
        Validate(value.Context, observedAt);
        ValidateId(value.AuthorizationAttemptId, nameof(value.AuthorizationAttemptId));
        ValidateEncodedHash(value.StateHash, nameof(value.StateHash));
        ValidateEncodedHash(value.NonceHash, nameof(value.NonceHash));
        ValidateIndependentProofs(value.StateHash, value.NonceHash);
        AccountSessionContractValidator.Validate(value.VerifiedIdentity);
    }

    /// <summary>Validates authorization-code redemption input.</summary>
    /// <param name="value">The untrusted request.</param>
    /// <param name="observedAt">The current UTC time.</param>
    public static void Validate(AuthorizationCodeRedeemApiRequest value, DateTimeOffset observedAt)
    {
        ArgumentNullException.ThrowIfNull(value);
        Validate(value.Context, observedAt);
        AuthorizationContractValidator.Validate(value.Redemption);
        if (value.Redemption.RedeemedAt != value.Context.RequestedAt)
        {
            throw new ArgumentException("Redemption and request timestamps must match.", nameof(value));
        }
    }

    /// <summary>Validates refresh input.</summary>
    /// <param name="value">The untrusted request.</param>
    /// <param name="observedAt">The current UTC time.</param>
    public static void Validate(RefreshSessionApiRequest value, DateTimeOffset observedAt)
    {
        ArgumentNullException.ThrowIfNull(value);
        Validate(value.Context, observedAt);
        ValidateId(value.SessionId, nameof(value.SessionId));
        ValidateEncodedHash(value.RefreshCredentialHash, nameof(value.RefreshCredentialHash));
    }

    /// <summary>Validates single-session logout input.</summary>
    /// <param name="value">The untrusted request.</param>
    /// <param name="observedAt">The current UTC time.</param>
    public static void Validate(LogoutApiRequest value, DateTimeOffset observedAt)
    {
        ArgumentNullException.ThrowIfNull(value);
        Validate(value.Context, observedAt);
        ValidateId(value.SessionId, nameof(value.SessionId));
    }

    /// <summary>Validates account-wide logout input.</summary>
    /// <param name="value">The untrusted request.</param>
    /// <param name="observedAt">The current UTC time.</param>
    public static void Validate(LogoutAllApiRequest value, DateTimeOffset observedAt)
    {
        ArgumentNullException.ThrowIfNull(value);
        Validate(value.Context, observedAt);
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
    }

    /// <summary>Creates a generic public failure with no internal details.</summary>
    /// <param name="context">The correlated request context.</param>
    /// <param name="errorCode">The generic public error.</param>
    /// <returns>The safe public result.</returns>
    public static IdentityPublicResult CreatePublicFailure(
        IdentityApiRequestContext context,
        IdentityPublicErrorCode errorCode)
    {
        ArgumentNullException.ThrowIfNull(context);
        ValidateVersion(context.Version);
        ValidateId(context.RequestId, nameof(context.RequestId));
        if (!Enum.IsDefined(errorCode))
        {
            throw new ArgumentOutOfRangeException(nameof(errorCode), errorCode, "Unknown public error.");
        }

        return new IdentityPublicResult(
            IdentityContractValidator.CurrentVersion,
            context.RequestId,
            IdentityPublicOutcome.Rejected,
            errorCode);
    }

    private static void Validate(IdentityApiRequestContext context, DateTimeOffset observedAt)
    {
        ArgumentNullException.ThrowIfNull(context);
        ValidateVersion(context.Version);
        ValidateId(context.RequestId, nameof(context.RequestId));
        ValidateId(context.CancellationReferenceId, nameof(context.CancellationReferenceId));
        ValidateUtc(context.RequestedAt, nameof(context.RequestedAt));
        ValidateUtc(context.DeadlineAt, nameof(context.DeadlineAt));
        ValidateUtc(observedAt, nameof(observedAt));
        if (context.DeadlineAt <= context.RequestedAt ||
            context.DeadlineAt - context.RequestedAt > MaximumRequestLifetime ||
            context.RequestedAt - observedAt > MaximumFutureClockSkew ||
            observedAt >= context.DeadlineAt)
        {
            throw new ArgumentException("Request timestamps are stale, future-dated, or outside the bounded lifetime.", nameof(context));
        }
    }

    private static void ValidateEncodedHash(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length is < 32 or > 512 ||
            value.Any(character =>
                !char.IsAsciiLetterOrDigit(character) && character is not '-' and not '_'))
        {
            throw new ArgumentException("Hash must be bounded, unpadded Base64url text.", parameterName);
        }
    }

    private static void ValidateIndependentProofs(string stateHash, string nonceHash)
    {
        var stateBytes = Encoding.ASCII.GetBytes(stateHash);
        var nonceBytes = Encoding.ASCII.GetBytes(nonceHash);
        if (CryptographicOperations.FixedTimeEquals(stateBytes, nonceBytes))
        {
            throw new ArgumentException("State and nonce proofs must be independently generated.");
        }
    }

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An opaque ID cannot be empty.", parameterName);
        }
    }

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported Identity API protocol version.");
        }
    }

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be represented in UTC.", parameterName);
        }
    }
}
