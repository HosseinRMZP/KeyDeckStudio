namespace KeyDeckStudio.Identity;

/// <summary>Validates inert Community Phase A identity contracts at trust boundaries.</summary>
public static class IdentityContractValidator
{
    /// <summary>The only schema version understood by this disabled foundation.</summary>
    public const int CurrentVersion = 1;

    /// <summary>Validates an account contract.</summary>
    /// <param name="value">The untrusted contract.</param>
    public static void Validate(UserAccount value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.Id, nameof(value.Id));
        ValidateEnum(value.Status, nameof(value.Status));
        ValidateTimeline(value.CreatedAt, value.UpdatedAt, nameof(value.UpdatedAt));
    }

    /// <summary>Validates an external identity contract.</summary>
    /// <param name="value">The untrusted contract.</param>
    public static void Validate(ExternalIdentity value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.Id, nameof(value.Id));
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        ValidateText(value.Provider, 2, 64, nameof(value.Provider));
        ValidateText(value.ProviderSubject, 1, 256, nameof(value.ProviderSubject));
        ValidateUtc(value.CreatedAt, nameof(value.CreatedAt));
    }

    /// <summary>Validates a creator profile contract.</summary>
    /// <param name="value">The untrusted contract.</param>
    public static void Validate(CreatorProfile value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        ValidateUsername(value.Username);
        ValidateText(value.DisplayName, 1, 80, nameof(value.DisplayName));
        ValidateOptionalText(value.Bio, 500, nameof(value.Bio));
        ValidateCountryCode(value.CountryCode);
        ValidateText(value.PreferredLanguage, 2, 35, nameof(value.PreferredLanguage));
        ValidateEnum(value.Visibility, nameof(value.Visibility));
        ValidateTimeline(value.CreatedAt, value.UpdatedAt, nameof(value.UpdatedAt));

        ArgumentNullException.ThrowIfNull(value.SocialLinks);
        if (value.SocialLinks.Count > 10)
        {
            throw new ArgumentException("A creator profile cannot contain more than 10 social links.", nameof(value));
        }

        foreach (var link in value.SocialLinks)
        {
            ArgumentNullException.ThrowIfNull(link);
            ValidateText(link.Label, 1, 32, nameof(link.Label));
            if (!link.Url.IsAbsoluteUri || !string.Equals(link.Url.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Creator social links must be absolute HTTPS URLs.", nameof(value));
            }
        }
    }

    /// <summary>Validates a session contract.</summary>
    /// <param name="value">The untrusted contract.</param>
    public static void Validate(UserSession value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.Id, nameof(value.Id));
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        ValidateId(value.TokenFamilyId, nameof(value.TokenFamilyId));
        ValidateTimeline(value.CreatedAt, value.ExpiresAt, nameof(value.ExpiresAt), requireLater: true);
        ValidateOptionalTimestamp(value.CreatedAt, value.RevokedAt, nameof(value.RevokedAt));
    }

    /// <summary>Validates hashed rotating refresh-token metadata.</summary>
    /// <param name="value">The untrusted contract.</param>
    public static void Validate(RefreshTokenRecord value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.Id, nameof(value.Id));
        ValidateId(value.SessionId, nameof(value.SessionId));
        ValidateId(value.TokenFamilyId, nameof(value.TokenFamilyId));
        ValidateText(value.TokenHash, 32, 512, nameof(value.TokenHash));
        ValidateTimeline(value.CreatedAt, value.ExpiresAt, nameof(value.ExpiresAt), requireLater: true);
        ValidateOptionalTimestamp(value.CreatedAt, value.RevokedAt, nameof(value.RevokedAt));
        ValidateOptionalTimestamp(value.CreatedAt, value.ReuseDetectedAt, nameof(value.ReuseDetectedAt));

        if (value.RotatedToTokenId == Guid.Empty)
        {
            throw new ArgumentException("A successor token ID cannot be empty.", nameof(value));
        }
    }

    private static void ValidateVersion(int version)
    {
        if (version != CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported identity contract version.");
        }
    }

    private static void ValidateId(Guid id, string parameterName)
    {
        if (id == Guid.Empty)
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

    private static void ValidateText(string value, int minimum, int maximum, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length < minimum || value.Length > maximum)
        {
            throw new ArgumentException($"Text must contain {minimum} to {maximum} characters.", parameterName);
        }
    }

    private static void ValidateOptionalText(string? value, int maximum, string parameterName)
    {
        if (value is not null && (string.IsNullOrWhiteSpace(value) || value.Length > maximum))
        {
            throw new ArgumentException($"Optional text must be null or contain at most {maximum} characters.", parameterName);
        }
    }

    private static void ValidateUsername(string value)
    {
        ValidateText(value, 3, 32, nameof(value));
        if (value.Any(character =>
                character is >= 'A' and <= 'Z' ||
                (!char.IsAsciiLetterOrDigit(character) && character != '_')))
        {
            throw new ArgumentException("Username must use lowercase ASCII letters, digits, or underscores.", nameof(value));
        }
    }

    private static void ValidateCountryCode(string? value)
    {
        if (value is not null && (value.Length != 2 || value.Any(character => character is < 'A' or > 'Z')))
        {
            throw new ArgumentException("Country code must contain two uppercase ASCII letters.", nameof(value));
        }
    }

    private static void ValidateTimeline(
        DateTimeOffset createdAt,
        DateTimeOffset laterAt,
        string laterParameterName,
        bool requireLater = false)
    {
        ValidateUtc(createdAt, nameof(createdAt));
        ValidateUtc(laterAt, laterParameterName);
        if (laterAt < createdAt || (requireLater && laterAt == createdAt))
        {
            throw new ArgumentException("The later timestamp is outside the valid timeline.", laterParameterName);
        }
    }

    private static void ValidateOptionalTimestamp(DateTimeOffset createdAt, DateTimeOffset? value, string parameterName)
    {
        if (value is not null)
        {
            ValidateTimeline(createdAt, value.Value, parameterName);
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
