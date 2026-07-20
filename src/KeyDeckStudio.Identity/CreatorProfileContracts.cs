namespace KeyDeckStudio.Identity;

/// <summary>Opaque future media references attached to one creator profile.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="AvatarMediaAssetId">An optional opaque avatar asset ID.</param>
/// <param name="BannerMediaAssetId">An optional opaque banner asset ID.</param>
/// <param name="UpdatedAt">The UTC reference update time.</param>
public sealed record CreatorProfileAssetReferences(
    int Version,
    Guid UserAccountId,
    Guid? AvatarMediaAssetId,
    Guid? BannerMediaAssetId,
    DateTimeOffset UpdatedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CreatorProfileAssetReferences)} {{ UserAccountId = {UserAccountId}, " +
        $"Avatar = {Presence(AvatarMediaAssetId)}, Banner = {Presence(BannerMediaAssetId)} }}";

    private static string Presence(Guid? value) => value.HasValue ? "[PRESENT]" : "[MISSING]";
}

/// <summary>Non-authoritative server projections for a creator profile.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="FollowerCount">The projected follower count.</param>
/// <param name="FollowingCount">The projected following count.</param>
/// <param name="UploadCount">The projected upload count.</param>
/// <param name="CalculatedAt">The UTC projection time.</param>
public sealed record CreatorProfileCounters(
    int Version,
    Guid UserAccountId,
    long FollowerCount,
    long FollowingCount,
    long UploadCount,
    DateTimeOffset CalculatedAt);

/// <summary>User-editable creator profile fields, excluding counters and ownership.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="Username">The exact normalized username.</param>
/// <param name="DisplayName">The user-facing display name.</param>
/// <param name="Bio">The optional plain-text biography.</param>
/// <param name="CountryCode">The optional uppercase country code.</param>
/// <param name="PreferredLanguage">The preferred language tag.</param>
/// <param name="Visibility">The requested profile visibility.</param>
/// <param name="SocialLinks">The bounded HTTPS social links.</param>
public sealed record CreatorProfileEditableFields(
    int Version,
    string Username,
    string DisplayName,
    string? Bio,
    string? CountryCode,
    string PreferredLanguage,
    CreatorProfileVisibility Visibility,
    IReadOnlyList<CreatorSocialLink> SocialLinks)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CreatorProfileEditableFields)} {{ Username = {Username}, ProfileText = [REDACTED] }}";
}

/// <summary>An additive creator profile aggregate without changing the original profile record.</summary>
/// <param name="Version">The aggregate version.</param>
/// <param name="Profile">The original compatible creator profile.</param>
/// <param name="Assets">The optional media asset references.</param>
/// <param name="Counters">The non-authoritative server projections.</param>
/// <param name="Revision">The optimistic concurrency revision.</param>
public sealed record CreatorProfileAggregate(
    int Version,
    CreatorProfile Profile,
    CreatorProfileAssetReferences Assets,
    CreatorProfileCounters Counters,
    long Revision)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CreatorProfileAggregate)} {{ UserAccountId = {Profile.UserAccountId}, Revision = {Revision}, ProfileData = [REDACTED] }}";
}

/// <summary>A bounded create command containing no client-authored counters.</summary>
/// <param name="Version">The command version.</param>
/// <param name="Profile">The original compatible profile contract.</param>
/// <param name="Assets">The optional media references.</param>
public sealed record CreateCreatorProfileCommand(
    int Version,
    CreatorProfile Profile,
    CreatorProfileAssetReferences Assets)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CreateCreatorProfileCommand)} {{ UserAccountId = {Profile.UserAccountId}, ProfileData = [REDACTED] }}";
}

/// <summary>A bounded optimistic update containing only user-editable fields.</summary>
/// <param name="Version">The command version.</param>
/// <param name="UserAccountId">The owning account ID.</param>
/// <param name="ExpectedRevision">The exact current revision.</param>
/// <param name="Fields">The user-editable profile fields.</param>
/// <param name="Assets">The optional media references.</param>
/// <param name="UpdatedAt">The UTC requested update time.</param>
public sealed record UpdateCreatorProfileCommand(
    int Version,
    Guid UserAccountId,
    long ExpectedRevision,
    CreatorProfileEditableFields Fields,
    CreatorProfileAssetReferences Assets,
    DateTimeOffset UpdatedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(UpdateCreatorProfileCommand)} {{ UserAccountId = {UserAccountId}, " +
        $"ExpectedRevision = {ExpectedRevision}, ProfileData = [REDACTED] }}";
}

/// <summary>The generic result of an atomic creator profile write.</summary>
public enum CreatorProfileWriteStatus
{
    /// <summary>A new profile was created.</summary>
    Created = 0,
    /// <summary>An existing profile was updated.</summary>
    Updated = 1,
    /// <summary>The account already owns a profile.</summary>
    AlreadyExists = 2,
    /// <summary>The normalized username belongs to another account.</summary>
    UsernameConflict = 3,
    /// <summary>The expected revision is stale.</summary>
    RevisionConflict = 4,
    /// <summary>No profile exists for the account.</summary>
    NotFound = 5,
}

/// <summary>An atomic profile write result.</summary>
/// <param name="Status">The generic write status.</param>
/// <param name="Aggregate">The created or updated aggregate only on success.</param>
public sealed record CreatorProfileWriteResult(
    CreatorProfileWriteStatus Status,
    CreatorProfileAggregate? Aggregate);

/// <summary>Atomic repository boundary for creator profile ownership and username uniqueness.</summary>
public interface ICreatorProfileRepository
{
    /// <summary>Finds one profile by account ID.</summary>
    /// <param name="userAccountId">The owning account ID.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The profile aggregate, if present.</returns>
    ValueTask<CreatorProfileAggregate?> FindByAccountAsync(
        Guid userAccountId,
        CancellationToken cancellationToken);

    /// <summary>Finds one profile by exact normalized username.</summary>
    /// <param name="normalizedUsername">The exact lowercase username.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The profile aggregate, if present.</returns>
    ValueTask<CreatorProfileAggregate?> FindByUsernameAsync(
        string normalizedUsername,
        CancellationToken cancellationToken);

    /// <summary>Atomically creates a profile and reserves its username.</summary>
    /// <param name="command">The validated create command.</param>
    /// <param name="cancellationToken">Cancellation observed before mutation.</param>
    /// <returns>The generic write result.</returns>
    ValueTask<CreatorProfileWriteResult> CreateAsync(
        CreateCreatorProfileCommand command,
        CancellationToken cancellationToken);

    /// <summary>Atomically updates a profile, revision and username reservation.</summary>
    /// <param name="command">The validated optimistic update.</param>
    /// <param name="cancellationToken">Cancellation observed before mutation.</param>
    /// <returns>The generic write result.</returns>
    ValueTask<CreatorProfileWriteResult> UpdateAsync(
        UpdateCreatorProfileCommand command,
        CancellationToken cancellationToken);
}

/// <summary>Pure validation for additive creator profile contracts.</summary>
public static class CreatorProfileContractValidator
{
    /// <summary>Validates an exact lowercase normalized username.</summary>
    /// <param name="value">The untrusted username.</param>
    public static void ValidateNormalizedUsername(string value)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length is < 3 or > 32 ||
            value.Any(character =>
                character is >= 'A' and <= 'Z' ||
                (!char.IsAsciiLetterOrDigit(character) && character != '_')))
        {
            throw new ArgumentException(
                "Username must contain 3 to 32 lowercase ASCII letters, digits, or underscores.",
                nameof(value));
        }
    }

    /// <summary>Validates media asset references.</summary>
    /// <param name="value">The untrusted references.</param>
    public static void Validate(CreatorProfileAssetReferences value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        ValidateOptionalId(value.AvatarMediaAssetId, nameof(value.AvatarMediaAssetId));
        ValidateOptionalId(value.BannerMediaAssetId, nameof(value.BannerMediaAssetId));
        ValidateUtc(value.UpdatedAt, nameof(value.UpdatedAt));
    }

    /// <summary>Validates non-authoritative projected counters.</summary>
    /// <param name="value">The untrusted projection.</param>
    public static void Validate(CreatorProfileCounters value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        if (value.FollowerCount < 0 || value.FollowingCount < 0 || value.UploadCount < 0)
        {
            throw new ArgumentException("Creator profile projections cannot be negative.", nameof(value));
        }

        ValidateUtc(value.CalculatedAt, nameof(value.CalculatedAt));
    }

    /// <summary>Validates an additive aggregate and its cross-record ownership.</summary>
    /// <param name="value">The untrusted aggregate.</param>
    public static void Validate(CreatorProfileAggregate value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        IdentityContractValidator.Validate(value.Profile);
        Validate(value.Assets);
        Validate(value.Counters);
        if (value.Revision < 1 ||
            value.Profile.UserAccountId != value.Assets.UserAccountId ||
            value.Profile.UserAccountId != value.Counters.UserAccountId ||
            value.Assets.UpdatedAt != value.Profile.UpdatedAt ||
            value.Counters.CalculatedAt < value.Profile.CreatedAt)
        {
            throw new ArgumentException("Creator profile aggregate state is inconsistent.", nameof(value));
        }
    }

    /// <summary>Validates an atomic create command.</summary>
    /// <param name="value">The untrusted command.</param>
    public static void Validate(CreateCreatorProfileCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        IdentityContractValidator.Validate(value.Profile);
        Validate(value.Assets);
        if (value.Profile.UserAccountId != value.Assets.UserAccountId ||
            value.Profile.CreatedAt != value.Profile.UpdatedAt ||
            value.Profile.UpdatedAt != value.Assets.UpdatedAt)
        {
            throw new ArgumentException("Creator profile create state is inconsistent.", nameof(value));
        }
    }

    /// <summary>Validates an optimistic update command without reading storage.</summary>
    /// <param name="value">The untrusted command.</param>
    public static void Validate(UpdateCreatorProfileCommand value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        ValidateId(value.UserAccountId, nameof(value.UserAccountId));
        if (value.ExpectedRevision < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Expected revision must be positive.");
        }

        ArgumentNullException.ThrowIfNull(value.Fields);
        ValidateVersion(value.Fields.Version);
        ValidateUtc(value.UpdatedAt, nameof(value.UpdatedAt));
        var candidate = new CreatorProfile(
            IdentityContractValidator.CurrentVersion,
            value.UserAccountId,
            value.Fields.Username,
            value.Fields.DisplayName,
            value.Fields.Bio,
            value.Fields.CountryCode,
            value.Fields.PreferredLanguage,
            value.Fields.Visibility,
            value.Fields.SocialLinks,
            value.UpdatedAt,
            value.UpdatedAt);
        IdentityContractValidator.Validate(candidate);
        Validate(value.Assets);
        if (value.UserAccountId != value.Assets.UserAccountId || value.UpdatedAt != value.Assets.UpdatedAt)
        {
            throw new ArgumentException("Creator profile update ownership is inconsistent.", nameof(value));
        }
    }

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported creator profile contract version.");
        }
    }

    private static void ValidateId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An opaque ID cannot be empty.", parameterName);
        }
    }

    private static void ValidateOptionalId(Guid? value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An optional opaque ID cannot be empty.", parameterName);
        }
    }

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be UTC.", parameterName);
        }
    }
}
