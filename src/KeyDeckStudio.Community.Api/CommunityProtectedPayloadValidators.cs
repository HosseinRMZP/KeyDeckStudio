using System.Security.Cryptography;
using System.Text.Json;

namespace KeyDeckStudio.Community.Api;

/// <summary>Validates an exact unencrypted PKCS#8 ECDSA P-256 private key.</summary>
public static class CommunityEs256SigningKeyPayloadValidator
{
    /// <summary>Returns true only for an exact usable ES256 signing key payload.</summary>
    public static bool IsValid(ProtectedConfigurationSecret secret)
    {
        if (!CommunityEs256KeyImporter.TryImport(secret, out var key))
        {
            return false;
        }

        key.Dispose();
        return true;
    }
}

internal static class CommunityEs256KeyImporter
{
    private const string P256ObjectIdentifier = "1.2.840.10045.3.1.7";

    public static bool TryImport(
        ProtectedConfigurationSecret secret,
        out ECDsa key)
    {
        ArgumentNullException.ThrowIfNull(secret);
        key = null!;
        if (secret.IsDisposed)
        {
            return false;
        }

        var temporary = new byte[secret.Length];
        ECDsa? candidate = null;
        try
        {
            secret.CopyTo(temporary);
            candidate = ECDsa.Create();
            candidate.ImportPkcs8PrivateKey(temporary, out var bytesRead);
            var publicParameters = candidate.ExportParameters(includePrivateParameters: false);
            if (bytesRead != temporary.Length ||
                candidate.KeySize != 256 ||
                !publicParameters.Curve.IsNamed ||
                !string.Equals(
                    publicParameters.Curve.Oid.Value,
                    P256ObjectIdentifier,
                    StringComparison.Ordinal))
            {
                return false;
            }

            key = candidate;
            candidate = null;
            return true;
        }
        catch (Exception exception) when (
            exception is ArgumentException or CryptographicException)
        {
            return false;
        }
        finally
        {
            candidate?.Dispose();
            CryptographicOperations.ZeroMemory(temporary);
        }
    }
}

/// <summary>Validates the exact bounded server-side Google registration envelope.</summary>
public static class CommunityGoogleProviderRegistrationPayloadValidator
{
    /// <summary>The current registration payload version.</summary>
    public const int CurrentVersion = 1;

    /// <summary>Validates one non-secret Google OAuth client ID.</summary>
    internal static bool IsValidClientId(string value) =>
        !string.IsNullOrEmpty(value) &&
        value.Length is >= 30 and <= 256 &&
        value.EndsWith(".apps.googleusercontent.com", StringComparison.Ordinal) &&
        value.All(character =>
            char.IsAsciiLetterOrDigit(character) ||
            character is '-' or '_' or '.');

    /// <summary>
    /// Returns true only for the exact UTF-8 object:
    /// version, provider, clientId and clientSecret.
    /// </summary>
    public static bool IsValid(ProtectedConfigurationSecret secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        if (secret.IsDisposed)
        {
            return false;
        }

        var temporary = new byte[secret.Length];
        try
        {
            secret.CopyTo(temporary);
            return IsValidJson(temporary);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(temporary);
        }
    }

    private static bool IsValidJson(ReadOnlySpan<byte> payload)
    {
        try
        {
            var reader = new Utf8JsonReader(
                payload,
                new JsonReaderOptions
                {
                    AllowTrailingCommas = false,
                    CommentHandling = JsonCommentHandling.Disallow,
                    MaxDepth = 2,
                });
            if (!reader.Read() || reader.TokenType is not JsonTokenType.StartObject)
            {
                return false;
            }

            var fields = RegistrationFields.None;
            while (reader.Read())
            {
                if (reader.TokenType is JsonTokenType.EndObject)
                {
                    return fields is RegistrationFields.All && !reader.Read();
                }

                if (reader.TokenType is not JsonTokenType.PropertyName)
                {
                    return false;
                }

                var field = IdentifyField(ref reader);
                if (field is RegistrationFields.None || (fields & field) != 0 || !reader.Read())
                {
                    return false;
                }

                fields |= field;
                if (!ValidateValue(ref reader, field))
                {
                    return false;
                }
            }
        }
        catch (JsonException)
        {
            return false;
        }

        return false;
    }

    private static RegistrationFields IdentifyField(ref Utf8JsonReader reader)
    {
        if (reader.ValueTextEquals("version"u8))
        {
            return RegistrationFields.Version;
        }

        if (reader.ValueTextEquals("provider"u8))
        {
            return RegistrationFields.Provider;
        }

        if (reader.ValueTextEquals("clientId"u8))
        {
            return RegistrationFields.ClientId;
        }

        return reader.ValueTextEquals("clientSecret"u8)
            ? RegistrationFields.ClientSecret
            : RegistrationFields.None;
    }

    private static bool ValidateValue(
        ref Utf8JsonReader reader,
        RegistrationFields field) =>
        field switch
        {
            RegistrationFields.Version =>
                reader.TokenType is JsonTokenType.Number &&
                reader.TryGetInt32(out var version) &&
                version == CurrentVersion,
            RegistrationFields.Provider =>
                reader.TokenType is JsonTokenType.String &&
                !reader.ValueIsEscaped &&
                reader.ValueTextEquals("Google"u8),
            RegistrationFields.ClientId =>
                reader.TokenType is JsonTokenType.String &&
                !reader.ValueIsEscaped &&
                IsClientId(reader.ValueSpan),
            RegistrationFields.ClientSecret =>
                reader.TokenType is JsonTokenType.String &&
                !reader.ValueIsEscaped &&
                IsVisibleAscii(reader.ValueSpan, 8, 256),
            _ => false,
        };

    private static bool IsClientId(ReadOnlySpan<byte> value) =>
        IsVisibleAscii(value, 30, 256) &&
        value.EndsWith(".apps.googleusercontent.com"u8) &&
        HasOnlyClientIdCharacters(value);

    private static bool IsVisibleAscii(
        ReadOnlySpan<byte> value,
        int minimum,
        int maximum) =>
        value.Length >= minimum &&
        value.Length <= maximum &&
        HasOnlyVisibleAscii(value);

    private static bool HasOnlyClientIdCharacters(ReadOnlySpan<byte> value)
    {
        foreach (var character in value)
        {
            if (!char.IsAsciiLetterOrDigit((char)character) &&
                character is not (byte)'-' and not (byte)'_' and not (byte)'.')
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasOnlyVisibleAscii(ReadOnlySpan<byte> value)
    {
        foreach (var character in value)
        {
            if (character is < 0x21 or > 0x7E)
            {
                return false;
            }
        }

        return true;
    }

    [Flags]
    private enum RegistrationFields
    {
        None = 0,
        Version = 1,
        Provider = 2,
        ClientId = 4,
        ClientSecret = 8,
        All = Version | Provider | ClientId | ClientSecret,
    }
}
