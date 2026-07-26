using System.Security.Cryptography;

namespace KeyDeckStudio.Identity;

/// <summary>External providers admitted by the current authorization-attempt contract.</summary>
public enum ExternalAuthorizationProvider
{
    /// <summary>Google OpenID Connect.</summary>
    Google = 0,
}

/// <summary>Purposes allowed for an opaque transient secret lease.</summary>
public enum TransientSecretPurpose
{
    /// <summary>A server-owned provider PKCE verifier.</summary>
    ProviderPkceVerifier = 0,
}

/// <summary>Closed outcomes for atomic authorization-attempt consumption.</summary>
public enum ProviderAuthorizationAttemptConsumeStatus
{
    /// <summary>The exact live attempt was consumed.</summary>
    Consumed = 0,
    /// <summary>No attempt matched the opaque ID and state hash.</summary>
    NotFound = 1,
    /// <summary>The attempt reached its exclusive expiry.</summary>
    Expired = 2,
    /// <summary>The attempt was already consumed.</summary>
    AlreadyConsumed = 3,
}

/// <summary>
/// Opaque ownership metadata for a transient secret; it never contains secret bytes.
/// </summary>
/// <param name="Version">The contract version.</param>
/// <param name="ReferenceId">The opaque transient-store reference.</param>
/// <param name="OwnerId">The exact authorization-attempt owner.</param>
/// <param name="Purpose">The only permitted use.</param>
/// <param name="CreatedAt">The UTC lease creation time.</param>
/// <param name="ExpiresAt">The UTC lease expiry.</param>
public sealed record TransientSecretLease(
    int Version,
    Guid ReferenceId,
    Guid OwnerId,
    TransientSecretPurpose Purpose,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(TransientSecretLease)} {{ Version = {Version}, " +
        $"ReferenceId = [REDACTED], OwnerId = [REDACTED], Purpose = {Purpose}, " +
        $"CreatedAt = {CreatedAt:O}, ExpiresAt = {ExpiresAt:O} }}";
}

/// <summary>Server-side state for one short-lived external authorization attempt.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="Id">The opaque attempt ID.</param>
/// <param name="Provider">The exact provider.</param>
/// <param name="DesktopRedirectUri">The exact future desktop loopback callback.</param>
/// <param name="DesktopPkceChallenge">The client-owned S256 challenge.</param>
/// <param name="StateHash">The canonical SHA-256 base64url hash of state.</param>
/// <param name="NonceHash">The canonical SHA-256 base64url hash of the OpenID nonce.</param>
/// <param name="ProviderSecretLease">Ownership of the provider PKCE verifier.</param>
/// <param name="CreatedAt">The UTC creation time.</param>
/// <param name="ExpiresAt">The exclusive UTC expiry.</param>
/// <param name="ConsumedAt">The one successful consume time.</param>
/// <param name="Revision">The optimistic-concurrency revision.</param>
public sealed record ProviderAuthorizationAttemptState(
    int Version,
    Guid Id,
    ExternalAuthorizationProvider Provider,
    Uri DesktopRedirectUri,
    PkceChallenge DesktopPkceChallenge,
    string StateHash,
    string NonceHash,
    TransientSecretLease ProviderSecretLease,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? ConsumedAt,
    long Revision)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(ProviderAuthorizationAttemptState)} {{ Version = {Version}, " +
        $"Id = [REDACTED], Provider = {Provider}, DesktopRedirectUri = [REDACTED], " +
        $"DesktopPkceChallenge = [REDACTED], StateHash = [REDACTED], " +
        $"NonceHash = [REDACTED], ProviderSecretLease = [REDACTED], " +
        $"CreatedAt = {CreatedAt:O}, ExpiresAt = {ExpiresAt:O}, " +
        $"ConsumedAt = {(ConsumedAt is null ? "[MISSING]" : "[PRESENT]")}, Revision = {Revision} }}";
}

/// <summary>Pre-hashed request to atomically consume one provider attempt.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="AttemptId">The opaque attempt ID.</param>
/// <param name="StateHash">The canonical SHA-256 base64url hash of returned state.</param>
/// <param name="ConsumedAt">The UTC callback time.</param>
public sealed record ProviderAuthorizationAttemptConsumeRequest(
    int Version,
    Guid AttemptId,
    string StateHash,
    DateTimeOffset ConsumedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(ProviderAuthorizationAttemptConsumeRequest)} {{ Version = {Version}, " +
        $"AttemptId = [REDACTED], StateHash = [REDACTED], ConsumedAt = {ConsumedAt:O} }}";
}

/// <summary>Result of one pure or atomic consume attempt.</summary>
public sealed record ProviderAuthorizationAttemptConsumeResult(
    ProviderAuthorizationAttemptConsumeStatus Status,
    ProviderAuthorizationAttemptState? ConsumedState);

/// <summary>
/// Requires a future store to compare and consume an attempt atomically.
/// </summary>
public interface IProviderAuthorizationAttemptConsumer
{
    /// <summary>Consumes the exact live attempt at most once.</summary>
    ValueTask<ProviderAuthorizationAttemptConsumeResult> TryConsumeAsync(
        ProviderAuthorizationAttemptConsumeRequest request,
        CancellationToken cancellationToken);
}

/// <summary>Pure validation and one-use transition policy for provider attempts.</summary>
public static class ProviderAuthorizationAttemptPolicy
{
    /// <summary>The maximum lifetime of provider authorization state.</summary>
    public static readonly TimeSpan MaximumLifetime = TimeSpan.FromMinutes(10);

    /// <summary>Validates persisted authorization-attempt state.</summary>
    public static void Validate(ProviderAuthorizationAttemptState value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.Id, nameof(value.Id));
        ValidateEnum(value.Provider, nameof(value.Provider));
        AuthorizationContractValidator.ValidateLoopbackRedirectUri(value.DesktopRedirectUri);
        AuthorizationContractValidator.Validate(value.DesktopPkceChallenge);
        ValidateHash(value.StateHash, nameof(value.StateHash));
        ValidateHash(value.NonceHash, nameof(value.NonceHash));
        if (FixedTimeEquals(value.StateHash, value.NonceHash))
        {
            throw new ArgumentException("State and nonce hashes must be independent.", nameof(value));
        }

        Validate(value.ProviderSecretLease);
        ValidateUtc(value.CreatedAt, nameof(value.CreatedAt));
        ValidateUtc(value.ExpiresAt, nameof(value.ExpiresAt));
        if (value.ExpiresAt <= value.CreatedAt ||
            value.ExpiresAt - value.CreatedAt > MaximumLifetime)
        {
            throw new ArgumentException(
                "Authorization-attempt lifetime must be positive and at most ten minutes.",
                nameof(value));
        }

        if (value.ProviderSecretLease.OwnerId != value.Id ||
            value.ProviderSecretLease.CreatedAt != value.CreatedAt ||
            value.ProviderSecretLease.ExpiresAt != value.ExpiresAt)
        {
            throw new ArgumentException(
                "Transient secret ownership must match the authorization attempt.",
                nameof(value));
        }

        if (value.ConsumedAt is not null)
        {
            ValidateUtc(value.ConsumedAt.Value, nameof(value.ConsumedAt));
            if (value.ConsumedAt < value.CreatedAt || value.ConsumedAt >= value.ExpiresAt)
            {
                throw new ArgumentException(
                    "Consume time must fall inside the attempt lifetime.",
                    nameof(value));
            }
        }

        if (value.Revision < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Revision must be positive.");
        }
    }

    /// <summary>Validates an attempt-consumption request.</summary>
    public static void Validate(ProviderAuthorizationAttemptConsumeRequest value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.AttemptId, nameof(value.AttemptId));
        ValidateHash(value.StateHash, nameof(value.StateHash));
        ValidateUtc(value.ConsumedAt, nameof(value.ConsumedAt));
    }

    /// <summary>Applies the deterministic one-use transition to a snapshot.</summary>
    public static ProviderAuthorizationAttemptConsumeResult Consume(
        ProviderAuthorizationAttemptState? state,
        ProviderAuthorizationAttemptConsumeRequest request)
    {
        Validate(request);
        if (state is null)
        {
            return Result(ProviderAuthorizationAttemptConsumeStatus.NotFound);
        }

        Validate(state);
        if (state.Id != request.AttemptId ||
            !FixedTimeEquals(state.StateHash, request.StateHash))
        {
            return Result(ProviderAuthorizationAttemptConsumeStatus.NotFound);
        }

        if (state.ConsumedAt is not null)
        {
            return Result(ProviderAuthorizationAttemptConsumeStatus.AlreadyConsumed);
        }

        if (request.ConsumedAt < state.CreatedAt)
        {
            throw new ArgumentException(
                "Consume time cannot precede attempt creation.",
                nameof(request));
        }

        if (request.ConsumedAt >= state.ExpiresAt)
        {
            return Result(ProviderAuthorizationAttemptConsumeStatus.Expired);
        }

        if (state.Revision == long.MaxValue)
        {
            throw new InvalidOperationException("Authorization-attempt revision cannot advance safely.");
        }

        var consumed = state with
        {
            ConsumedAt = request.ConsumedAt,
            Revision = state.Revision + 1,
        };
        Validate(consumed);
        return new ProviderAuthorizationAttemptConsumeResult(
            ProviderAuthorizationAttemptConsumeStatus.Consumed,
            consumed);
    }

    private static void Validate(TransientSecretLease value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.ReferenceId, nameof(value.ReferenceId));
        ValidateId(value.OwnerId, nameof(value.OwnerId));
        ValidateEnum(value.Purpose, nameof(value.Purpose));
        if (value.Purpose != TransientSecretPurpose.ProviderPkceVerifier)
        {
            throw new ArgumentException("Transient secret purpose is not permitted.", nameof(value));
        }

        ValidateUtc(value.CreatedAt, nameof(value.CreatedAt));
        ValidateUtc(value.ExpiresAt, nameof(value.ExpiresAt));
        if (value.ExpiresAt <= value.CreatedAt)
        {
            throw new ArgumentException("Transient secret lease must have a positive lifetime.", nameof(value));
        }
    }

    private static void ValidateHash(string value, string parameterName)
    {
        if (string.IsNullOrEmpty(value) ||
            value.Length != 43 ||
            value.Any(character =>
                !char.IsAsciiLetterOrDigit(character) &&
                character is not '-' and not '_') ||
            !HasCanonicalSha256Encoding(value))
        {
            throw new ArgumentException(
                "Hash must be one canonical SHA-256 base64url value.",
                parameterName);
        }
    }

    private static bool HasCanonicalSha256Encoding(string value)
    {
        Span<byte> decoded = stackalloc byte[32];
        var padded = value.Replace('-', '+').Replace('_', '/') + "=";
        if (!Convert.TryFromBase64String(padded, decoded, out var written) ||
            written != decoded.Length)
        {
            return false;
        }

        return string.Equals(Encode(decoded), value, StringComparison.Ordinal);
    }

    private static bool FixedTimeEquals(string first, string second)
    {
        Span<byte> firstBytes = stackalloc byte[43];
        Span<byte> secondBytes = stackalloc byte[43];
        for (var index = 0; index < firstBytes.Length; index++)
        {
            firstBytes[index] = (byte)first[index];
            secondBytes[index] = (byte)second[index];
        }

        return CryptographicOperations.FixedTimeEquals(firstBytes, secondBytes);
    }

    private static string Encode(ReadOnlySpan<byte> value) =>
        Convert.ToBase64String(value)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(
                nameof(version),
                version,
                "Unsupported provider-attempt contract version.");
        }
    }

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An opaque ID cannot be empty.", parameterName);
        }
    }

    private static void ValidateEnum<T>(T value, string parameterName)
        where T : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new ArgumentOutOfRangeException(parameterName, value, "Unknown enum value.");
        }
    }

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be represented in UTC.", parameterName);
        }
    }

    private static ProviderAuthorizationAttemptConsumeResult Result(
        ProviderAuthorizationAttemptConsumeStatus status) =>
        new(status, null);
}
