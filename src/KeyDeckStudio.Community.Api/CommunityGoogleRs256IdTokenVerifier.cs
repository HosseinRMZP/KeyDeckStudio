using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>Immutable bounded public-key snapshot parsed from one Google JWKS document.</summary>
internal sealed class CommunityGoogleJwksSnapshot
{
    private const int MaximumDocumentBytes = 65_536;
    private const int MaximumKeys = 16;
    private readonly GoogleRsaKey[] keys;

    private CommunityGoogleJwksSnapshot(GoogleRsaKey[] keys)
    {
        this.keys = keys;
    }

    internal int Count => keys.Length;

    internal static bool TryParse(
        ReadOnlySpan<byte> document,
        out CommunityGoogleJwksSnapshot? snapshot)
    {
        snapshot = null;
        if (document.Length is < 1 or > MaximumDocumentBytes)
        {
            return false;
        }

        try
        {
            using var parsed = JsonDocument.Parse(document.ToArray(), JsonOptions);
            var root = parsed.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !TryGetSingleProperty(root, "keys", out var keyArray) ||
                keyArray.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            var parsedKeys = new List<GoogleRsaKey>();
            var keyIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var element in keyArray.EnumerateArray())
            {
                if (parsedKeys.Count == MaximumKeys ||
                    !TryParseKey(element, out var key) ||
                    !keyIds.Add(key.KeyId))
                {
                    return false;
                }

                parsedKeys.Add(key);
            }

            if (parsedKeys.Count == 0)
            {
                return false;
            }

            snapshot = new CommunityGoogleJwksSnapshot(parsedKeys.ToArray());
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    internal bool TryCreateVerificationKey(string keyId, out RSA? key)
    {
        key = null;
        var match = keys.SingleOrDefault(
            candidate => string.Equals(candidate.KeyId, keyId, StringComparison.Ordinal));
        if (match is null)
        {
            return false;
        }

        try
        {
            key = RSA.Create();
            key.ImportParameters(new RSAParameters
            {
                Modulus = match.Modulus.ToArray(),
                Exponent = match.Exponent.ToArray(),
            });
            return true;
        }
        catch (CryptographicException)
        {
            key?.Dispose();
            key = null;
            return false;
        }
    }

    public override string ToString() =>
        $"{nameof(CommunityGoogleJwksSnapshot)} {{ Keys = [REDACTED], Count = {Count} }}";

    private static bool TryParseKey(JsonElement element, out GoogleRsaKey key)
    {
        key = null!;
        if (element.ValueKind != JsonValueKind.Object ||
            !TryGetExactString(element, "kty", out var keyType) ||
            !TryGetExactString(element, "use", out var use) ||
            !TryGetExactString(element, "alg", out var algorithm) ||
            !TryGetExactString(element, "kid", out var keyId) ||
            !TryGetExactString(element, "n", out var modulusText) ||
            !TryGetExactString(element, "e", out var exponentText) ||
            !string.Equals(keyType, "RSA", StringComparison.Ordinal) ||
            !string.Equals(use, "sig", StringComparison.Ordinal) ||
            !string.Equals(algorithm, "RS256", StringComparison.Ordinal) ||
            !IsBoundedVisibleAscii(keyId, 1, 128) ||
            !TryDecodeBase64Url(modulusText, 512, out var modulus) ||
            modulus.Length is not 256 and not 384 and not 512 ||
            modulus[0] < 0x80 ||
            !TryDecodeBase64Url(exponentText, 4, out var exponent) ||
            exponent.Length is < 1 or > 4 ||
            exponent[0] == 0 ||
            !IsValidExponent(exponent))
        {
            return false;
        }

        key = new GoogleRsaKey(keyId, modulus, exponent);
        return true;
    }

    private static bool IsValidExponent(ReadOnlySpan<byte> value)
    {
        uint exponent = 0;
        foreach (var part in value)
        {
            exponent = exponent << 8 | part;
        }

        return exponent >= 3 && (exponent & 1) == 1;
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

    private static bool TryDecodeBase64Url(
        string encoded,
        int maximumBytes,
        out byte[] bytes)
    {
        bytes = [];
        if (string.IsNullOrEmpty(encoded) ||
            encoded.Contains('=') ||
            encoded.Any(character =>
                !char.IsAsciiLetterOrDigit(character) &&
                character is not '-' and not '_'))
        {
            return false;
        }

        var padding = (4 - encoded.Length % 4) % 4;
        var base64 = encoded.Replace('-', '+').Replace('_', '/') +
            new string('=', padding);
        var buffer = new byte[base64.Length / 4 * 3];
        if (!Convert.TryFromBase64String(base64, buffer, out var written) ||
            written is < 1 ||
            written > maximumBytes)
        {
            return false;
        }

        bytes = buffer[..written];
        return string.Equals(EncodeBase64Url(bytes), encoded, StringComparison.Ordinal);
    }

    private static bool IsBoundedVisibleAscii(string value, int minimum, int maximum) =>
        value.Length >= minimum &&
        value.Length <= maximum &&
        value.All(character => character is >= '\x21' and <= '\x7e');

    private static string EncodeBase64Url(ReadOnlySpan<byte> value) =>
        Convert.ToBase64String(value)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private static readonly JsonDocumentOptions JsonOptions = new()
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
        MaxDepth = 8,
    };

    private sealed record GoogleRsaKey(
        string KeyId,
        ReadOnlyMemory<byte> Modulus,
        ReadOnlyMemory<byte> Exponent);
}

/// <summary>
/// Local RS256 and exact-claim verifier over an already parsed immutable JWKS snapshot.
/// </summary>
internal sealed class CommunityGoogleRs256IdTokenVerifier
    : ICommunityGoogleJwksIdTokenVerifier
{
    private const int MaximumHeaderBytes = 1024;
    private const int MaximumPayloadBytes = 3072;
    private const int MaximumAudienceCount = 4;
    private static readonly TimeSpan AllowedClockSkew = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan MaximumTokenLifetime = TimeSpan.FromHours(2);
    private readonly CommunityGoogleJwksSnapshot snapshot;

    internal CommunityGoogleRs256IdTokenVerifier(CommunityGoogleJwksSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        this.snapshot = snapshot;
    }

    public ValueTask<CommunityGoogleIdTokenVerificationResult> VerifyAsync(
        CommunityGoogleIdTokenVerificationRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            CommunityGoogleTokenVerificationPolicy.Validate(request);
        }
        catch (ArgumentException)
        {
            return ValueTask.FromResult(Rejected());
        }

        var compact = new byte[request.IdToken.Length];
        try
        {
            request.IdToken.CopyTo(compact);
            var firstDot = compact.AsSpan().IndexOf((byte)'.');
            var secondRelative = firstDot < 0
                ? -1
                : compact.AsSpan(firstDot + 1).IndexOf((byte)'.');
            var secondDot = secondRelative < 0 ? -1 : firstDot + 1 + secondRelative;
            if (firstDot < 1 ||
                secondDot <= firstDot + 1 ||
                secondDot >= compact.Length - 1 ||
                compact.AsSpan(secondDot + 1).Contains((byte)'.') ||
                !TryDecodeBase64Url(
                    compact.AsSpan(0, firstDot),
                    MaximumHeaderBytes,
                    out var header) ||
                !TryReadHeader(header, out var keyId) ||
                !TryDecodeBase64Url(
                    compact.AsSpan(secondDot + 1),
                    512,
                    out var signature) ||
                !snapshot.TryCreateVerificationKey(keyId, out var verificationKey))
            {
                return ValueTask.FromResult(Rejected());
            }

            using var key = verificationKey!;
            {
                if (!key.VerifyData(
                        compact.AsSpan(0, secondDot),
                        signature,
                        HashAlgorithmName.SHA256,
                        RSASignaturePadding.Pkcs1))
                {
                    return ValueTask.FromResult(Rejected());
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (!TryDecodeBase64Url(
                    compact.AsSpan(firstDot + 1, secondDot - firstDot - 1),
                    MaximumPayloadBytes,
                    out var payload) ||
                !TryReadVerifiedClaims(
                    payload,
                    request.ExpectedClientId,
                    request.ExpectedNonceHash,
                    request.ObservedAt,
                    out var subject))
            {
                return ValueTask.FromResult(Rejected());
            }

            return ValueTask.FromResult(
                new CommunityGoogleIdTokenVerificationResult(
                    CommunityGoogleIdTokenVerificationStatus.Verified,
                    new ExternalIdentityKey(
                        IdentityContractValidator.CurrentVersion,
                        CommunityGoogleAuthorizationCallbackPolicy.CanonicalGoogleIssuer,
                        subject)));
        }
        catch (Exception exception) when (
            exception is ArgumentException or
                CryptographicException or
                JsonException or
                ObjectDisposedException)
        {
            return ValueTask.FromResult(Rejected());
        }
        finally
        {
            CryptographicOperations.ZeroMemory(compact);
        }
    }

    private static bool TryReadHeader(ReadOnlySpan<byte> bytes, out string keyId)
    {
        keyId = string.Empty;
        var reader = new Utf8JsonReader(bytes, JsonOptions);
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            return false;
        }

        var algorithmSeen = false;
        var keyIdSeen = false;
        var typeSeen = false;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            if (reader.TokenType != JsonTokenType.PropertyName ||
                reader.ValueIsEscaped)
            {
                return false;
            }

            var isAlgorithm = reader.ValueTextEquals("alg"u8);
            var isKeyId = reader.ValueTextEquals("kid"u8);
            var isType = reader.ValueTextEquals("typ"u8);
            if (!isAlgorithm && !isKeyId && !isType || !reader.Read())
            {
                return false;
            }

            if (reader.TokenType != JsonTokenType.String || reader.ValueIsEscaped)
            {
                return false;
            }

            if (isAlgorithm)
            {
                if (algorithmSeen || !reader.ValueTextEquals("RS256"u8))
                {
                    return false;
                }

                algorithmSeen = true;
            }
            else if (isType)
            {
                if (typeSeen || !reader.ValueTextEquals("JWT"u8))
                {
                    return false;
                }

                typeSeen = true;
            }
            else
            {
                if (keyIdSeen ||
                    reader.ValueSpan.Length is < 1 or > 128 ||
                    ContainsNonVisibleAscii(reader.ValueSpan))
                {
                    return false;
                }

                keyId = Encoding.ASCII.GetString(reader.ValueSpan);
                keyIdSeen = true;
            }
        }

        return reader.TokenType == JsonTokenType.EndObject &&
            !reader.Read() &&
            algorithmSeen &&
            keyIdSeen &&
            typeSeen;
    }

    private static bool TryReadVerifiedClaims(
        ReadOnlySpan<byte> bytes,
        string expectedClientId,
        string expectedNonceHash,
        DateTimeOffset observedAt,
        out string subject)
    {
        subject = string.Empty;
        var reader = new Utf8JsonReader(bytes, JsonOptions);
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            return false;
        }

        var issuerSeen = false;
        var subjectSeen = false;
        var audienceSeen = false;
        var issuedAtSeen = false;
        var expiresAtSeen = false;
        var nonceSeen = false;
        var presenterSeen = false;
        var presenterMatches = false;
        var audienceCount = 0;
        var audienceMatches = false;
        long issuedAt = 0;
        long expiresAt = 0;

        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            if (reader.TokenType != JsonTokenType.PropertyName ||
                reader.ValueIsEscaped)
            {
                return false;
            }

            var field = IdentifyClaim(ref reader);
            if (!reader.Read())
            {
                return false;
            }

            switch (field)
            {
                case GoogleClaim.Issuer:
                    if (issuerSeen || !IsAcceptedIssuer(ref reader))
                    {
                        return false;
                    }

                    issuerSeen = true;
                    break;
                case GoogleClaim.Subject:
                    if (subjectSeen || !TryReadSubject(ref reader, out subject))
                    {
                        return false;
                    }

                    subjectSeen = true;
                    break;
                case GoogleClaim.Audience:
                    if (audienceSeen ||
                        !TryReadAudience(
                            ref reader,
                            expectedClientId,
                            out audienceCount,
                            out audienceMatches))
                    {
                        return false;
                    }

                    audienceSeen = true;
                    break;
                case GoogleClaim.AuthorizedPresenter:
                    if (presenterSeen ||
                        !TryCompareAsciiString(ref reader, expectedClientId, out presenterMatches))
                    {
                        return false;
                    }

                    presenterSeen = true;
                    break;
                case GoogleClaim.IssuedAt:
                    if (issuedAtSeen ||
                        reader.TokenType != JsonTokenType.Number ||
                        !reader.TryGetInt64(out issuedAt))
                    {
                        return false;
                    }

                    issuedAtSeen = true;
                    break;
                case GoogleClaim.ExpiresAt:
                    if (expiresAtSeen ||
                        reader.TokenType != JsonTokenType.Number ||
                        !reader.TryGetInt64(out expiresAt))
                    {
                        return false;
                    }

                    expiresAtSeen = true;
                    break;
                case GoogleClaim.Nonce:
                    if (nonceSeen ||
                        !NonceMatches(ref reader, expectedNonceHash))
                    {
                        return false;
                    }

                    nonceSeen = true;
                    break;
                default:
                    reader.Skip();
                    break;
            }
        }

        if (reader.TokenType != JsonTokenType.EndObject ||
            reader.Read() ||
            !issuerSeen ||
            !subjectSeen ||
            !audienceSeen ||
            !audienceMatches ||
            !issuedAtSeen ||
            !expiresAtSeen ||
            !nonceSeen ||
            audienceCount > 1 && (!presenterSeen || !presenterMatches) ||
            presenterSeen && !presenterMatches)
        {
            return false;
        }

        try
        {
            var issued = DateTimeOffset.FromUnixTimeSeconds(issuedAt);
            var expires = DateTimeOffset.FromUnixTimeSeconds(expiresAt);
            return issued <= observedAt + AllowedClockSkew &&
                expires > observedAt &&
                expires > issued &&
                expires - issued <= MaximumTokenLifetime;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    private static GoogleClaim IdentifyClaim(ref Utf8JsonReader reader)
    {
        if (reader.ValueTextEquals("iss"u8))
        {
            return GoogleClaim.Issuer;
        }

        if (reader.ValueTextEquals("sub"u8))
        {
            return GoogleClaim.Subject;
        }

        if (reader.ValueTextEquals("aud"u8))
        {
            return GoogleClaim.Audience;
        }

        if (reader.ValueTextEquals("azp"u8))
        {
            return GoogleClaim.AuthorizedPresenter;
        }

        if (reader.ValueTextEquals("iat"u8))
        {
            return GoogleClaim.IssuedAt;
        }

        if (reader.ValueTextEquals("exp"u8))
        {
            return GoogleClaim.ExpiresAt;
        }

        return reader.ValueTextEquals("nonce"u8)
            ? GoogleClaim.Nonce
            : GoogleClaim.Other;
    }

    private static bool IsAcceptedIssuer(ref Utf8JsonReader reader) =>
        reader.TokenType == JsonTokenType.String &&
        !reader.ValueIsEscaped &&
        (reader.ValueTextEquals("https://accounts.google.com"u8) ||
            reader.ValueTextEquals("accounts.google.com"u8));

    private static bool TryReadSubject(ref Utf8JsonReader reader, out string subject)
    {
        subject = string.Empty;
        if (reader.TokenType != JsonTokenType.String ||
            reader.ValueIsEscaped ||
            reader.ValueSpan.Length is < 1 or > 255 ||
            ContainsNonVisibleAscii(reader.ValueSpan))
        {
            return false;
        }

        subject = Encoding.ASCII.GetString(reader.ValueSpan);
        return true;
    }

    private static bool TryReadAudience(
        ref Utf8JsonReader reader,
        string expectedClientId,
        out int count,
        out bool matches)
    {
        count = 0;
        matches = false;
        var unique = new HashSet<string>(StringComparer.Ordinal);
        if (reader.TokenType == JsonTokenType.String)
        {
            return TryAddAudience(ref reader, expectedClientId, unique, ref count, ref matches);
        }

        if (reader.TokenType != JsonTokenType.StartArray)
        {
            return false;
        }

        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (!TryAddAudience(
                    ref reader,
                    expectedClientId,
                    unique,
                    ref count,
                    ref matches) ||
                count > MaximumAudienceCount)
            {
                return false;
            }
        }

        return reader.TokenType == JsonTokenType.EndArray && count > 0;
    }

    private static bool TryAddAudience(
        ref Utf8JsonReader reader,
        string expectedClientId,
        HashSet<string> unique,
        ref int count,
        ref bool matches)
    {
        if (reader.TokenType != JsonTokenType.String ||
            reader.ValueIsEscaped ||
            reader.ValueSpan.Length is < 1 or > 256 ||
            ContainsNonVisibleAscii(reader.ValueSpan))
        {
            return false;
        }

        var audience = Encoding.ASCII.GetString(reader.ValueSpan);
        if (!unique.Add(audience))
        {
            return false;
        }

        count++;
        matches |= string.Equals(audience, expectedClientId, StringComparison.Ordinal);
        return true;
    }

    private static bool TryCompareAsciiString(
        ref Utf8JsonReader reader,
        string expected,
        out bool matches)
    {
        matches = false;
        if (reader.TokenType != JsonTokenType.String ||
            reader.ValueIsEscaped ||
            reader.ValueSpan.Length is < 1 or > 256 ||
            ContainsNonVisibleAscii(reader.ValueSpan))
        {
            return false;
        }

        matches = reader.ValueSpan.SequenceEqual(Encoding.ASCII.GetBytes(expected));
        return true;
    }

    private static bool NonceMatches(
        ref Utf8JsonReader reader,
        string expectedNonceHash)
    {
        if (reader.TokenType != JsonTokenType.String ||
            reader.ValueIsEscaped ||
            reader.ValueSpan.Length != 43 ||
            ContainsNonBase64Url(reader.ValueSpan))
        {
            return false;
        }

        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(reader.ValueSpan, hash);
        Span<byte> encoded = stackalloc byte[43];
        if (!TryWriteBase64Url(hash, encoded, out var encodedLength) ||
            encodedLength != encoded.Length)
        {
            return false;
        }

        Span<byte> expected = stackalloc byte[43];
        for (var index = 0; index < expected.Length; index++)
        {
            expected[index] = (byte)expectedNonceHash[index];
        }

        return CryptographicOperations.FixedTimeEquals(encoded, expected);
    }

    private static bool TryDecodeBase64Url(
        ReadOnlySpan<byte> encoded,
        int maximumBytes,
        out byte[] bytes)
    {
        bytes = [];
        if (encoded.Length == 0 ||
            encoded.Contains((byte)'=') ||
            ContainsNonBase64Url(encoded))
        {
            return false;
        }

        var padding = (4 - encoded.Length % 4) % 4;
        var base64 = new char[encoded.Length + padding];
        for (var index = 0; index < encoded.Length; index++)
        {
            base64[index] = encoded[index] switch
            {
                (byte)'-' => '+',
                (byte)'_' => '/',
                _ => (char)encoded[index],
            };
        }

        base64.AsSpan(encoded.Length).Fill('=');
        var buffer = new byte[base64.Length / 4 * 3];
        if (!Convert.TryFromBase64Chars(base64, buffer, out var written) ||
            written is < 1 ||
            written > maximumBytes)
        {
            return false;
        }

        bytes = buffer[..written];
        return HasCanonicalEncoding(bytes, encoded);
    }

    private static bool HasCanonicalEncoding(
        ReadOnlySpan<byte> decoded,
        ReadOnlySpan<byte> expected)
    {
        Span<byte> canonical = stackalloc byte[(decoded.Length * 4 + 2) / 3];
        return TryWriteBase64Url(decoded, canonical, out var written) &&
            canonical[..written].SequenceEqual(expected);
    }

    private static bool TryWriteBase64Url(
        ReadOnlySpan<byte> value,
        Span<byte> destination,
        out int written)
    {
        written = 0;
        Span<char> base64 = stackalloc char[((value.Length + 2) / 3) * 4];
        if (!Convert.TryToBase64Chars(value, base64, out var base64Length))
        {
            return false;
        }

        while (base64Length > 0 && base64[base64Length - 1] == '=')
        {
            base64Length--;
        }

        if (destination.Length < base64Length)
        {
            return false;
        }

        for (var index = 0; index < base64Length; index++)
        {
            destination[index] = base64[index] switch
            {
                '+' => (byte)'-',
                '/' => (byte)'_',
                _ => checked((byte)base64[index]),
            };
        }

        written = base64Length;
        return true;
    }

    private static bool IsBase64Url(byte value) =>
        value is >= (byte)'A' and <= (byte)'Z' ||
        value is >= (byte)'a' and <= (byte)'z' ||
        value is >= (byte)'0' and <= (byte)'9' ||
        value is (byte)'-' or (byte)'_';

    private static bool ContainsNonVisibleAscii(ReadOnlySpan<byte> value)
    {
        foreach (var character in value)
        {
            if (character is < 0x21 or > 0x7e)
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsNonBase64Url(ReadOnlySpan<byte> value)
    {
        foreach (var character in value)
        {
            if (!IsBase64Url(character))
            {
                return true;
            }
        }

        return false;
    }

    private static CommunityGoogleIdTokenVerificationResult Rejected() =>
        new(CommunityGoogleIdTokenVerificationStatus.Rejected, null);

    private static readonly JsonReaderOptions JsonOptions = new()
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
        MaxDepth = 8,
    };

    private enum GoogleClaim
    {
        Other = 0,
        Issuer = 1,
        Subject = 2,
        Audience = 3,
        AuthorizedPresenter = 4,
        IssuedAt = 5,
        ExpiresAt = 6,
        Nonce = 7,
    }
}
