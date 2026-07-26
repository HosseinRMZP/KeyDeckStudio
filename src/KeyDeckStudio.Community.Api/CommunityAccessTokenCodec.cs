using System.Buffers;
using System.Text;
using System.Text.Json;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>Closed access-token issuance failures.</summary>
public enum CommunityAccessTokenIssueFailure
{
    /// <summary>The token was issued.</summary>
    None = 0,
    /// <summary>The supplied envelope violated the fixed claim policy.</summary>
    InvalidEnvelope = 1,
    /// <summary>The signing key was unavailable.</summary>
    SigningUnavailable = 2,
}

/// <summary>Redacted result of issuing one compact access token.</summary>
public sealed record CommunityAccessTokenIssueResult(
    bool IsIssued,
    CommunityAccessTokenIssueFailure Failure,
    string? Token)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CommunityAccessTokenIssueResult)} {{ IsIssued = {IsIssued}, " +
        $"Failure = {Failure}, Token = {(Token is null ? "[MISSING]" : "[REDACTED]")} }}";
}

/// <summary>Closed access-token validation outcomes.</summary>
public enum CommunityAccessTokenValidationStatus
{
    /// <summary>The signature and envelope are valid for the supplied context.</summary>
    Valid = 0,
    /// <summary>The compact token or exact JOSE/claim shape is malformed.</summary>
    Malformed = 1,
    /// <summary>The ES256 signature is not valid under the selected key.</summary>
    InvalidSignature = 2,
    /// <summary>The envelope itself violates the fixed contract.</summary>
    InvalidEnvelope = 3,
    /// <summary>The issuer does not match.</summary>
    WrongIssuer = 4,
    /// <summary>The audience does not match.</summary>
    WrongAudience = 5,
    /// <summary>The protected key ID does not match.</summary>
    WrongKey = 6,
    /// <summary>The token is not valid yet.</summary>
    NotYetValid = 7,
    /// <summary>The token has expired.</summary>
    Expired = 8,
    /// <summary>The account security version has been invalidated.</summary>
    SecurityVersionMismatch = 9,
}

/// <summary>Redacted validation result containing claims only after signature verification.</summary>
public sealed record CommunityAccessTokenValidationResult(
    CommunityAccessTokenValidationStatus Status,
    AccessTokenEnvelope? Envelope)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CommunityAccessTokenValidationResult)} {{ Status = {Status}, " +
        $"Envelope = {(Envelope is null ? "[MISSING]" : "[REDACTED]")} }}";
}

/// <summary>
/// Exact compact-JWT issuance and validation over the owned ES256 handle.
/// </summary>
public static class CommunityAccessTokenCodec
{
    /// <summary>The maximum accepted compact-token length.</summary>
    public const int MaximumCompactTokenCharacters = 4096;

    private const int HeaderPropertyCount = 3;
    private const int PayloadPropertyCount = 10;

    /// <summary>Issues one canonical compact access token.</summary>
    public static CommunityAccessTokenIssueResult Issue(
        AccessTokenEnvelope envelope,
        CommunityEs256SigningKeyHandle signingKey)
    {
        ArgumentNullException.ThrowIfNull(signingKey);
        try
        {
            AccessTokenEnvelopePolicy.Validate(envelope);
        }
        catch (ArgumentException)
        {
            return new CommunityAccessTokenIssueResult(
                false,
                CommunityAccessTokenIssueFailure.InvalidEnvelope,
                null);
        }

        var header = WriteHeader(envelope.KeyId);
        var payload = WritePayload(envelope);
        var encodedHeader = EncodeBase64Url(header);
        var encodedPayload = EncodeBase64Url(payload);
        var signingInput = Encoding.ASCII.GetBytes($"{encodedHeader}.{encodedPayload}");
        Span<byte> signature = stackalloc byte[CommunityEs256SigningKeyHandle.SignatureSizeBytes];

        try
        {
            signingKey.Sign(signingInput, signature);
        }
        catch (ObjectDisposedException)
        {
            return new CommunityAccessTokenIssueResult(
                false,
                CommunityAccessTokenIssueFailure.SigningUnavailable,
                null);
        }

        var token = $"{encodedHeader}.{encodedPayload}.{EncodeBase64Url(signature)}";
        if (token.Length > MaximumCompactTokenCharacters)
        {
            return new CommunityAccessTokenIssueResult(
                false,
                CommunityAccessTokenIssueFailure.InvalidEnvelope,
                null);
        }

        return new CommunityAccessTokenIssueResult(
            true,
            CommunityAccessTokenIssueFailure.None,
            token);
    }

    /// <summary>
    /// Verifies the signature before parsing and evaluating the exact claim set.
    /// </summary>
    public static CommunityAccessTokenValidationResult Validate(
        string token,
        CommunityEs256SigningKeyHandle verificationKey,
        AccessTokenValidationContext context)
    {
        ArgumentNullException.ThrowIfNull(verificationKey);
        try
        {
            AccessTokenEnvelopePolicy.Validate(context);
        }
        catch (ArgumentException)
        {
            return Result(CommunityAccessTokenValidationStatus.InvalidEnvelope);
        }

        if (!TrySplit(token, out var encodedHeader, out var encodedPayload, out var encodedSignature) ||
            !TryDecodeBase64Url(encodedHeader, 1024, out var header) ||
            !TryDecodeBase64Url(encodedSignature, CommunityEs256SigningKeyHandle.SignatureSizeBytes, out var signature) ||
            signature.Length != CommunityEs256SigningKeyHandle.SignatureSizeBytes ||
            !TryReadHeader(header, out var keyId))
        {
            return Result(CommunityAccessTokenValidationStatus.Malformed);
        }

        var signingInput = Encoding.ASCII.GetBytes($"{encodedHeader}.{encodedPayload}");
        bool signatureValid;
        try
        {
            signatureValid = verificationKey.Verify(signingInput, signature);
        }
        catch (ObjectDisposedException)
        {
            return Result(CommunityAccessTokenValidationStatus.InvalidSignature);
        }

        if (!signatureValid)
        {
            return Result(CommunityAccessTokenValidationStatus.InvalidSignature);
        }

        if (!TryDecodeBase64Url(encodedPayload, 2048, out var payload) ||
            !TryReadPayload(payload, keyId, out var envelope))
        {
            return Result(CommunityAccessTokenValidationStatus.Malformed);
        }

        var status = AccessTokenEnvelopePolicy.Evaluate(envelope, context);
        return new CommunityAccessTokenValidationResult(Map(status), envelope);
    }

    private static CommunityAccessTokenValidationResult Result(
        CommunityAccessTokenValidationStatus status) =>
        new(status, null);

    private static CommunityAccessTokenValidationStatus Map(
        AccessTokenEnvelopeValidationStatus status) =>
        status switch
        {
            AccessTokenEnvelopeValidationStatus.Valid => CommunityAccessTokenValidationStatus.Valid,
            AccessTokenEnvelopeValidationStatus.InvalidEnvelope => CommunityAccessTokenValidationStatus.InvalidEnvelope,
            AccessTokenEnvelopeValidationStatus.WrongIssuer => CommunityAccessTokenValidationStatus.WrongIssuer,
            AccessTokenEnvelopeValidationStatus.WrongAudience => CommunityAccessTokenValidationStatus.WrongAudience,
            AccessTokenEnvelopeValidationStatus.WrongKey => CommunityAccessTokenValidationStatus.WrongKey,
            AccessTokenEnvelopeValidationStatus.NotYetValid => CommunityAccessTokenValidationStatus.NotYetValid,
            AccessTokenEnvelopeValidationStatus.Expired => CommunityAccessTokenValidationStatus.Expired,
            AccessTokenEnvelopeValidationStatus.SecurityVersionMismatch =>
                CommunityAccessTokenValidationStatus.SecurityVersionMismatch,
            _ => CommunityAccessTokenValidationStatus.InvalidEnvelope,
        };

    private static byte[] WriteHeader(string keyId)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(buffer);
        writer.WriteStartObject();
        writer.WriteString("alg", "ES256");
        writer.WriteString("kid", keyId);
        writer.WriteString("typ", "JWT");
        writer.WriteEndObject();
        writer.Flush();
        return buffer.WrittenSpan.ToArray();
    }

    private static byte[] WritePayload(AccessTokenEnvelope envelope)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(buffer);
        writer.WriteStartObject();
        writer.WriteNumber("ver", envelope.Version);
        writer.WriteString("iss", envelope.Issuer.AbsoluteUri);
        writer.WriteString("aud", envelope.Audience.AbsoluteUri);
        writer.WriteString("sub", envelope.Subject.ToString("D"));
        writer.WriteString("sid", envelope.SessionId.ToString("D"));
        writer.WriteNumber("sv", envelope.SecurityVersion);
        writer.WriteString("jti", envelope.TokenId.ToString("D"));
        writer.WriteNumber("iat", envelope.IssuedAt.ToUnixTimeSeconds());
        writer.WriteNumber("nbf", envelope.NotBefore.ToUnixTimeSeconds());
        writer.WriteNumber("exp", envelope.ExpiresAt.ToUnixTimeSeconds());
        writer.WriteEndObject();
        writer.Flush();
        return buffer.WrittenSpan.ToArray();
    }

    private static bool TryReadHeader(byte[] bytes, out string keyId)
    {
        keyId = string.Empty;
        try
        {
            using var document = JsonDocument.Parse(bytes, JsonOptions);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                root.EnumerateObject().Count() != HeaderPropertyCount ||
                !TryGetExactString(root, "alg", out var algorithm) ||
                !TryGetExactString(root, "kid", out keyId) ||
                !TryGetExactString(root, "typ", out var type) ||
                !string.Equals(algorithm, "ES256", StringComparison.Ordinal) ||
                !string.Equals(type, "JWT", StringComparison.Ordinal))
            {
                return false;
            }

            return bytes.AsSpan().SequenceEqual(WriteHeader(keyId));
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryReadPayload(
        byte[] bytes,
        string keyId,
        out AccessTokenEnvelope envelope)
    {
        envelope = null!;
        try
        {
            using var document = JsonDocument.Parse(bytes, JsonOptions);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                root.EnumerateObject().Count() != PayloadPropertyCount ||
                !TryGetExactInt32(root, "ver", out var version) ||
                !TryGetExactString(root, "iss", out var issuerText) ||
                !Uri.TryCreate(issuerText, UriKind.Absolute, out var issuer) ||
                !TryGetExactString(root, "aud", out var audienceText) ||
                !Uri.TryCreate(audienceText, UriKind.Absolute, out var audience) ||
                !TryGetExactGuid(root, "sub", out var subject) ||
                !TryGetExactGuid(root, "sid", out var sessionId) ||
                !TryGetExactInt64(root, "sv", out var securityVersion) ||
                !TryGetExactGuid(root, "jti", out var tokenId) ||
                !TryGetExactInt64(root, "iat", out var issuedAtSeconds) ||
                !TryGetExactInt64(root, "nbf", out var notBeforeSeconds) ||
                !TryGetExactInt64(root, "exp", out var expiresAtSeconds))
            {
                return false;
            }

            envelope = new AccessTokenEnvelope(
                version,
                issuer,
                audience,
                subject,
                sessionId,
                securityVersion,
                tokenId,
                DateTimeOffset.FromUnixTimeSeconds(issuedAtSeconds),
                DateTimeOffset.FromUnixTimeSeconds(notBeforeSeconds),
                DateTimeOffset.FromUnixTimeSeconds(expiresAtSeconds),
                keyId);
            return bytes.AsSpan().SequenceEqual(WritePayload(envelope));
        }
        catch (Exception exception) when (
            exception is JsonException or ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    private static bool TryGetExactString(
        JsonElement root,
        string name,
        out string value)
    {
        value = string.Empty;
        if (!TryGetSingleProperty(root, name, out var property) ||
            property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = property.GetString() ?? string.Empty;
        return true;
    }

    private static bool TryGetExactGuid(
        JsonElement root,
        string name,
        out Guid value)
    {
        value = Guid.Empty;
        return TryGetExactString(root, name, out var text) &&
            Guid.TryParseExact(text, "D", out value);
    }

    private static bool TryGetExactInt32(
        JsonElement root,
        string name,
        out int value)
    {
        value = 0;
        return TryGetSingleProperty(root, name, out var property) &&
            property.ValueKind == JsonValueKind.Number &&
            property.TryGetInt32(out value);
    }

    private static bool TryGetExactInt64(
        JsonElement root,
        string name,
        out long value)
    {
        value = 0;
        return TryGetSingleProperty(root, name, out var property) &&
            property.ValueKind == JsonValueKind.Number &&
            property.TryGetInt64(out value);
    }

    private static bool TryGetSingleProperty(
        JsonElement root,
        string name,
        out JsonElement value)
    {
        value = default;
        var count = 0;
        foreach (var property in root.EnumerateObject())
        {
            if (!string.Equals(property.Name, name, StringComparison.Ordinal))
            {
                continue;
            }

            value = property.Value;
            count++;
        }

        return count == 1;
    }

    private static bool TrySplit(
        string token,
        out string header,
        out string payload,
        out string signature)
    {
        header = string.Empty;
        payload = string.Empty;
        signature = string.Empty;
        if (string.IsNullOrEmpty(token) ||
            token.Length > MaximumCompactTokenCharacters)
        {
            return false;
        }

        var first = token.IndexOf('.');
        var second = first < 0 ? -1 : token.IndexOf('.', first + 1);
        if (first < 1 ||
            second <= first + 1 ||
            second >= token.Length - 1 ||
            token.IndexOf('.', second + 1) >= 0)
        {
            return false;
        }

        header = token[..first];
        payload = token[(first + 1)..second];
        signature = token[(second + 1)..];
        return true;
    }

    private static string EncodeBase64Url(ReadOnlySpan<byte> bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static bool TryDecodeBase64Url(
        string encoded,
        int maximumBytes,
        out byte[] bytes)
    {
        bytes = [];
        if (encoded.Length == 0 ||
            encoded.Contains('=') ||
            encoded.Any(character =>
                !char.IsAsciiLetterOrDigit(character) &&
                character is not '-' and not '_'))
        {
            return false;
        }

        var padding = (4 - encoded.Length % 4) % 4;
        var base64 = encoded.Replace('-', '+').Replace('_', '/') + new string('=', padding);
        var buffer = new byte[base64.Length / 4 * 3];
        if (!Convert.TryFromBase64String(base64, buffer, out var written) ||
            written > maximumBytes)
        {
            return false;
        }

        bytes = buffer[..written];
        return string.Equals(EncodeBase64Url(bytes), encoded, StringComparison.Ordinal);
    }

    private static readonly JsonDocumentOptions JsonOptions = new()
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
        MaxDepth = 4,
    };
}
