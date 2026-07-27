using System.Security.Cryptography;
using System.Text.Json;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>Closed outcomes from the future Google token endpoint transport.</summary>
public enum CommunityGoogleTokenEndpointStatus
{
    Succeeded = 0,
    Rejected = 1,
    Unavailable = 2,
}

/// <summary>Closed outcomes from cryptographic Google ID-token verification.</summary>
public enum CommunityGoogleIdTokenVerificationStatus
{
    Verified = 0,
    Rejected = 1,
    Unavailable = 2,
}

/// <summary>
/// Owned bounded token-endpoint response. Its body may exist only on success.
/// </summary>
public sealed class CommunityGoogleTokenEndpointResult : IDisposable
{
    /// <summary>Creates one owned transport result.</summary>
    public CommunityGoogleTokenEndpointResult(
        CommunityGoogleTokenEndpointStatus status,
        ProtectedConfigurationSecret? responseBody)
    {
        Status = status;
        ResponseBody = responseBody;
    }

    /// <summary>Gets the closed transport outcome.</summary>
    public CommunityGoogleTokenEndpointStatus Status { get; }

    /// <summary>Gets the owned response body; callers must never log or retain it.</summary>
    public ProtectedConfigurationSecret? ResponseBody { get; }

    /// <inheritdoc />
    public void Dispose()
    {
        ResponseBody?.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CommunityGoogleTokenEndpointResult)} {{ Status = {Status}, " +
        $"ResponseBody = {(ResponseBody is null ? "[MISSING]" : "[REDACTED]")} }}";
}

/// <summary>
/// Unregistered transport seam for one code exchange. A future implementation
/// must fix the endpoint, use HTTPS POST, and enforce timeout and redirect policy.
/// </summary>
internal interface ICommunityGoogleTokenEndpointTransport
{
    ValueTask<CommunityGoogleTokenEndpointResult> ExchangeAsync(
        CommunityGoogleAuthorizationCodeExchangeRequest request,
        CancellationToken cancellationToken);
}

/// <summary>Borrowed inputs for full Google ID-token and JWKS verification.</summary>
internal sealed record CommunityGoogleIdTokenVerificationRequest(
    int Version,
    ProtectedConfigurationSecret IdToken,
    string ExpectedClientId,
    string ExpectedNonceHash,
    DateTimeOffset ObservedAt)
{
    public override string ToString() =>
        $"{nameof(CommunityGoogleIdTokenVerificationRequest)} {{ Version = {Version}, " +
        $"IdToken = [REDACTED], ExpectedClientId = [REDACTED], " +
        $"ExpectedNonceHash = [REDACTED], ObservedAt = {ObservedAt:O} }}";
}

/// <summary>Token-free result from full Google ID-token verification.</summary>
internal sealed record CommunityGoogleIdTokenVerificationResult(
    CommunityGoogleIdTokenVerificationStatus Status,
    ExternalIdentityKey? VerifiedIdentity)
{
    public override string ToString() =>
        $"{nameof(CommunityGoogleIdTokenVerificationResult)} {{ Status = {Status}, " +
        $"VerifiedIdentity = {(VerifiedIdentity is null ? "[MISSING]" : "[REDACTED]")} }}";
}

/// <summary>
/// Unregistered JWKS verification seam. Implementations must verify signature,
/// algorithm/key ID, issuer, audience/authorized presenter, time, nonce and subject.
/// </summary>
internal interface ICommunityGoogleJwksIdTokenVerifier
{
    ValueTask<CommunityGoogleIdTokenVerificationResult> VerifyAsync(
        CommunityGoogleIdTokenVerificationRequest request,
        CancellationToken cancellationToken);
}

/// <summary>Strict validation and parsing for the unregistered Google token boundary.</summary>
internal static class CommunityGoogleTokenVerificationPolicy
{
    private const int MaximumCompactIdTokenLength = 4096;
    private const int MaximumAccessTokenLength = 4096;
    private static readonly JsonReaderOptions JsonOptions = new()
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
        MaxDepth = 8,
    };

    internal static void Validate(CommunityGoogleTokenEndpointResult value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!Enum.IsDefined(value.Status))
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Unknown token-endpoint status.");
        }

        var mustHaveBody = value.Status == CommunityGoogleTokenEndpointStatus.Succeeded;
        if (mustHaveBody != (value.ResponseBody is not null) ||
            value.ResponseBody?.IsDisposed == true)
        {
            throw new ArgumentException(
                "Only a successful token response may contain one live body.",
                nameof(value));
        }
    }

    internal static void Validate(CommunityGoogleIdTokenVerificationRequest value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Unsupported verification version.");
        }

        if (!CommunityGoogleProviderRegistrationPayloadValidator.IsValidClientId(
                value.ExpectedClientId))
        {
            throw new ArgumentException("Expected client ID is invalid.", nameof(value));
        }

        ValidateHash(value.ExpectedNonceHash);
        if (value.ObservedAt.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Observed time must be represented in UTC.", nameof(value));
        }

        ValidateCompactIdToken(value.IdToken);
    }

    internal static void Validate(CommunityGoogleIdTokenVerificationResult value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!Enum.IsDefined(value.Status))
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Unknown verification status.");
        }

        var mustHaveIdentity =
            value.Status == CommunityGoogleIdTokenVerificationStatus.Verified;
        if (mustHaveIdentity != (value.VerifiedIdentity is not null))
        {
            throw new ArgumentException(
                "Only verified ID-token status may contain identity.",
                nameof(value));
        }

        if (value.VerifiedIdentity is not null)
        {
            CommunityGoogleAuthorizationCallbackPolicy.Validate(
                new CommunityGoogleAuthorizationCodeExchangeResult(
                    CommunityGoogleCodeExchangeStatus.Verified,
                    value.VerifiedIdentity));
        }
    }

    internal static bool TryExtractIdToken(
        CommunityGoogleTokenEndpointResult response,
        out ProtectedConfigurationSecret? idToken)
    {
        idToken = null;
        try
        {
            Validate(response);
            if (response.Status != CommunityGoogleTokenEndpointStatus.Succeeded)
            {
                return false;
            }

            var body = response.ResponseBody!;
            var temporary = new byte[body.Length];
            try
            {
                body.CopyTo(temporary);
                return TryParseSuccess(temporary, out idToken);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(temporary);
            }
        }
        catch (ArgumentException)
        {
            idToken?.Dispose();
            idToken = null;
            return false;
        }
        catch (JsonException)
        {
            idToken?.Dispose();
            idToken = null;
            return false;
        }
        catch (ObjectDisposedException)
        {
            idToken?.Dispose();
            idToken = null;
            return false;
        }
    }

    private static bool TryParseSuccess(
        ReadOnlySpan<byte> body,
        out ProtectedConfigurationSecret? idToken)
    {
        idToken = null;
        var reader = new Utf8JsonReader(body, JsonOptions);
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            return false;
        }

        var accessTokenSeen = false;
        var expiresInSeen = false;
        var idTokenSeen = false;
        var tokenTypeSeen = false;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                return false;
            }

            var field = IdentifyField(ref reader);
            if (!reader.Read())
            {
                return false;
            }

            switch (field)
            {
                case TokenResponseField.AccessToken:
                    if (accessTokenSeen ||
                        !IsBoundedVisibleAsciiString(ref reader, MaximumAccessTokenLength))
                    {
                        return false;
                    }

                    accessTokenSeen = true;
                    break;
                case TokenResponseField.ExpiresIn:
                    if (expiresInSeen ||
                        reader.TokenType != JsonTokenType.Number ||
                        !reader.TryGetInt32(out var seconds) ||
                        seconds <= 0)
                    {
                        return false;
                    }

                    expiresInSeen = true;
                    break;
                case TokenResponseField.IdToken:
                    if (idTokenSeen ||
                        !TryCreateIdToken(ref reader, out idToken))
                    {
                        return false;
                    }

                    idTokenSeen = true;
                    break;
                case TokenResponseField.TokenType:
                    if (tokenTypeSeen ||
                        reader.TokenType != JsonTokenType.String ||
                        reader.ValueIsEscaped ||
                        !reader.ValueTextEquals("Bearer"u8))
                    {
                        return false;
                    }

                    tokenTypeSeen = true;
                    break;
                default:
                    reader.Skip();
                    break;
            }
        }

        if (reader.TokenType != JsonTokenType.EndObject ||
            reader.Read() ||
            !accessTokenSeen ||
            !expiresInSeen ||
            !idTokenSeen ||
            !tokenTypeSeen)
        {
            idToken?.Dispose();
            idToken = null;
            return false;
        }

        return true;
    }

    private static TokenResponseField IdentifyField(ref Utf8JsonReader reader)
    {
        if (reader.ValueTextEquals("access_token"u8))
        {
            return TokenResponseField.AccessToken;
        }

        if (reader.ValueTextEquals("expires_in"u8))
        {
            return TokenResponseField.ExpiresIn;
        }

        if (reader.ValueTextEquals("id_token"u8))
        {
            return TokenResponseField.IdToken;
        }

        return reader.ValueTextEquals("token_type"u8)
            ? TokenResponseField.TokenType
            : TokenResponseField.Other;
    }

    private static bool TryCreateIdToken(
        ref Utf8JsonReader reader,
        out ProtectedConfigurationSecret? idToken)
    {
        idToken = null;
        if (!IsBoundedVisibleAsciiString(ref reader, MaximumCompactIdTokenLength))
        {
            return false;
        }

        idToken = ProtectedConfigurationSecret.Create(reader.ValueSpan);
        try
        {
            ValidateCompactIdToken(idToken);
            return true;
        }
        catch (ArgumentException)
        {
            idToken.Dispose();
            idToken = null;
            return false;
        }
    }

    private static bool IsBoundedVisibleAsciiString(
        ref Utf8JsonReader reader,
        int maximumLength)
    {
        if (reader.TokenType != JsonTokenType.String ||
            reader.ValueIsEscaped ||
            reader.ValueSpan.Length is < 1 ||
            reader.ValueSpan.Length > maximumLength)
        {
            return false;
        }

        foreach (var value in reader.ValueSpan)
        {
            if (value is < 0x21 or > 0x7e)
            {
                return false;
            }
        }

        return true;
    }

    private static void ValidateCompactIdToken(ProtectedConfigurationSecret value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.IsDisposed ||
            value.Length is < 5 or > MaximumCompactIdTokenLength)
        {
            throw new ArgumentException("ID token is unavailable or out of bounds.", nameof(value));
        }

        var temporary = new byte[value.Length];
        try
        {
            value.CopyTo(temporary);
            var dots = 0;
            var segmentLength = 0;
            foreach (var character in temporary)
            {
                if (character == (byte)'.')
                {
                    if (segmentLength == 0 || ++dots > 2)
                    {
                        throw new ArgumentException("ID token is not compact JWS.", nameof(value));
                    }

                    segmentLength = 0;
                    continue;
                }

                if (!IsBase64Url(character))
                {
                    throw new ArgumentException("ID token is not compact JWS.", nameof(value));
                }

                segmentLength++;
            }

            if (dots != 2 || segmentLength == 0)
            {
                throw new ArgumentException("ID token is not compact JWS.", nameof(value));
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(temporary);
        }
    }

    private static void ValidateHash(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length != 43)
        {
            throw new ArgumentException("Expected nonce hash is invalid.", nameof(value));
        }

        Span<byte> decoded = stackalloc byte[32];
        var padded = value.Replace('-', '+').Replace('_', '/') + "=";
        if (!Convert.TryFromBase64String(padded, decoded, out var written) ||
            written != decoded.Length)
        {
            throw new ArgumentException("Expected nonce hash is invalid.", nameof(value));
        }

        var canonical = Convert.ToBase64String(decoded)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        if (!string.Equals(canonical, value, StringComparison.Ordinal))
        {
            throw new ArgumentException("Expected nonce hash is invalid.", nameof(value));
        }
    }

    private static bool IsBase64Url(byte value) =>
        value is >= (byte)'A' and <= (byte)'Z' ||
        value is >= (byte)'a' and <= (byte)'z' ||
        value is >= (byte)'0' and <= (byte)'9' ||
        value is (byte)'-' or (byte)'_';

    private enum TokenResponseField
    {
        Other = 0,
        AccessToken = 1,
        ExpiresIn = 2,
        IdToken = 3,
        TokenType = 4,
    }
}
