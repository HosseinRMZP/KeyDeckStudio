using System.Collections.ObjectModel;

namespace KeyDeckStudio.Identity;

/// <summary>The coarse authentication class of a creator profile reader.</summary>
public enum CreatorProfileViewerKind
{
    /// <summary>No authenticated account is present.</summary>
    Anonymous = 0,
    /// <summary>An authenticated account ID is present.</summary>
    Authenticated = 1,
}

/// <summary>Fail-closed feature gates for creator profile reads.</summary>
/// <param name="Version">The policy version.</param>
/// <param name="AccountsEnabled">Whether authenticated account behavior may be considered.</param>
/// <param name="CommunityEnabled">Whether public Community reads may be considered.</param>
public sealed record CreatorProfileReadCapabilities(
    int Version,
    bool AccountsEnabled,
    bool CommunityEnabled)
{
    /// <summary>Gets the default with every read capability disabled.</summary>
    public static CreatorProfileReadCapabilities Disabled { get; } =
        new(IdentityContractValidator.CurrentVersion, AccountsEnabled: false, CommunityEnabled: false);
}

/// <summary>A bounded creator profile read context.</summary>
/// <param name="Version">The policy version.</param>
/// <param name="ViewerKind">The coarse viewer kind.</param>
/// <param name="ViewerAccountId">The authenticated viewer ID, or null when anonymous.</param>
public sealed record CreatorProfileReadContext(
    int Version,
    CreatorProfileViewerKind ViewerKind,
    Guid? ViewerAccountId)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CreatorProfileReadContext)} {{ ViewerKind = {ViewerKind}, ViewerAccountId = [REDACTED] }}";
}

/// <summary>Explicit optional-field disclosure preferences for a public profile.</summary>
/// <param name="Version">The policy version.</param>
/// <param name="UserAccountId">The owning profile account ID.</param>
/// <param name="ShowCountry">Whether the optional country may be public.</param>
/// <param name="ShowSocialLinks">Whether validated social links may be public.</param>
/// <param name="UpdatedAt">The UTC preference update time.</param>
public sealed record CreatorProfileDisclosurePreferences(
    int Version,
    Guid UserAccountId,
    bool ShowCountry,
    bool ShowSocialLinks,
    DateTimeOffset UpdatedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CreatorProfileDisclosurePreferences)} {{ Preferences = [REDACTED] }}";
}

/// <summary>A bounded public projection with no owner ID or internal revision.</summary>
/// <param name="Version">The projection version.</param>
/// <param name="Username">The normalized public username.</param>
/// <param name="DisplayName">The public display name.</param>
/// <param name="Bio">The optional public biography.</param>
/// <param name="PreferredLanguage">The public language tag.</param>
/// <param name="CountryCode">The optional disclosed country.</param>
/// <param name="SocialLinks">The optional disclosed HTTPS links.</param>
/// <param name="AvatarMediaAssetId">The optional opaque avatar media ID.</param>
/// <param name="BannerMediaAssetId">The optional opaque banner media ID.</param>
/// <param name="FollowerCount">The non-authoritative follower projection.</param>
/// <param name="FollowingCount">The non-authoritative following projection.</param>
/// <param name="UploadCount">The non-authoritative upload projection.</param>
/// <param name="UpdatedAt">The UTC profile update time.</param>
public sealed record CreatorProfilePublicProjection(
    int Version,
    string Username,
    string DisplayName,
    string? Bio,
    string PreferredLanguage,
    string? CountryCode,
    IReadOnlyList<CreatorSocialLink> SocialLinks,
    Guid? AvatarMediaAssetId,
    Guid? BannerMediaAssetId,
    long FollowerCount,
    long FollowingCount,
    long UploadCount,
    DateTimeOffset UpdatedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CreatorProfilePublicProjection)} {{ Username = {Username}, PublicProfileData = [REDACTED] }}";
}

internal enum CreatorProfileReadStopReason
{
    None = 0,
    AccountsDisabled = 1,
    AccountUnavailable = 2,
    CommunityDisabled = 3,
    PrivateProfile = 4,
}

internal sealed record CreatorProfileReadDecision(
    bool Allowed,
    bool IsOwner,
    bool CanCreatePublicProjection,
    Guid ProfileAccountId,
    long ProfileRevision,
    CreatorProfileReadStopReason StopReason)
{
    public override string ToString() =>
        $"{nameof(CreatorProfileReadDecision)} {{ Allowed = {Allowed}, IsOwner = {IsOwner}, " +
        $"CanCreatePublicProjection = {CanCreatePublicProjection}, StopReason = {StopReason}, Target = [REDACTED] }}";
}

internal static class CreatorProfileReadPolicy
{
    public static CreatorProfileReadDecision Evaluate(
        CreatorProfileReadCapabilities capabilities,
        UserAccount account,
        CreatorProfileAggregate aggregate,
        CreatorProfileReadContext context)
    {
        Validate(capabilities);
        IdentityContractValidator.Validate(account);
        CreatorProfileContractValidator.Validate(aggregate);
        Validate(context);
        if (account.Id != aggregate.Profile.UserAccountId)
        {
            throw new ArgumentException("Account and creator profile ownership do not match.", nameof(aggregate));
        }

        if (!capabilities.AccountsEnabled)
        {
            return Deny(aggregate, CreatorProfileReadStopReason.AccountsDisabled);
        }

        if (account.Status != UserAccountStatus.Active)
        {
            return Deny(aggregate, CreatorProfileReadStopReason.AccountUnavailable);
        }

        var isOwner = context.ViewerKind == CreatorProfileViewerKind.Authenticated &&
            context.ViewerAccountId == aggregate.Profile.UserAccountId;
        if (isOwner)
        {
            return new(
                Allowed: true,
                IsOwner: true,
                CanCreatePublicProjection:
                    capabilities.CommunityEnabled && aggregate.Profile.Visibility == CreatorProfileVisibility.Public,
                aggregate.Profile.UserAccountId,
                aggregate.Revision,
                CreatorProfileReadStopReason.None);
        }

        if (!capabilities.CommunityEnabled)
        {
            return Deny(aggregate, CreatorProfileReadStopReason.CommunityDisabled);
        }

        if (aggregate.Profile.Visibility != CreatorProfileVisibility.Public)
        {
            return Deny(aggregate, CreatorProfileReadStopReason.PrivateProfile);
        }

        return new(
            Allowed: true,
            IsOwner: false,
            CanCreatePublicProjection: true,
            aggregate.Profile.UserAccountId,
            aggregate.Revision,
            CreatorProfileReadStopReason.None);
    }

    public static CreatorProfilePublicProjection CreatePublicProjection(
        CreatorProfileReadDecision decision,
        CreatorProfileAggregate aggregate,
        CreatorProfileDisclosurePreferences disclosure)
    {
        ArgumentNullException.ThrowIfNull(decision);
        CreatorProfileContractValidator.Validate(aggregate);
        Validate(disclosure, aggregate.Profile.CreatedAt);
        if (!decision.Allowed ||
            !decision.CanCreatePublicProjection ||
            decision.ProfileAccountId != aggregate.Profile.UserAccountId ||
            decision.ProfileRevision != aggregate.Revision ||
            disclosure.UserAccountId != aggregate.Profile.UserAccountId ||
            aggregate.Profile.Visibility != CreatorProfileVisibility.Public)
        {
            throw new InvalidOperationException("The read decision cannot project this creator profile.");
        }

        var links = disclosure.ShowSocialLinks
            ? new ReadOnlyCollection<CreatorSocialLink>([.. aggregate.Profile.SocialLinks])
            : Array.AsReadOnly(Array.Empty<CreatorSocialLink>());
        return new(
            IdentityContractValidator.CurrentVersion,
            aggregate.Profile.Username,
            aggregate.Profile.DisplayName,
            aggregate.Profile.Bio,
            aggregate.Profile.PreferredLanguage,
            disclosure.ShowCountry ? aggregate.Profile.CountryCode : null,
            links,
            aggregate.Assets.AvatarMediaAssetId,
            aggregate.Assets.BannerMediaAssetId,
            aggregate.Counters.FollowerCount,
            aggregate.Counters.FollowingCount,
            aggregate.Counters.UploadCount,
            aggregate.Profile.UpdatedAt);
    }

    public static CreatorProfilePublicProjection CreatePublicProjectionFromStoredPreferences(
        CreatorProfileReadDecision decision,
        CreatorProfileAggregate aggregate,
        CreatorProfileDisclosurePreferenceState? storedPreferences)
    {
        CreatorProfileContractValidator.Validate(aggregate);
        if (storedPreferences is null)
        {
            return CreatePublicProjection(
                decision,
                aggregate,
                new CreatorProfileDisclosurePreferences(
                    IdentityContractValidator.CurrentVersion,
                    aggregate.Profile.UserAccountId,
                    ShowCountry: false,
                    ShowSocialLinks: false,
                    aggregate.Profile.CreatedAt));
        }

        CreatorProfileDisclosureContractValidator.Validate(storedPreferences);
        return CreatePublicProjection(
            decision,
            aggregate,
            new CreatorProfileDisclosurePreferences(
                storedPreferences.Version,
                storedPreferences.UserAccountId,
                storedPreferences.ShowCountry,
                storedPreferences.ShowSocialLinks,
                storedPreferences.UpdatedAt));
    }

    private static CreatorProfileReadDecision Deny(
        CreatorProfileAggregate aggregate,
        CreatorProfileReadStopReason reason) =>
        new(
            Allowed: false,
            IsOwner: false,
            CanCreatePublicProjection: false,
            aggregate.Profile.UserAccountId,
            aggregate.Revision,
            reason);

    private static void Validate(CreatorProfileReadCapabilities value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
    }

    private static void Validate(CreatorProfileReadContext value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        var anonymousHasAccount =
            value.ViewerKind == CreatorProfileViewerKind.Anonymous && value.ViewerAccountId is not null;
        var authenticatedMissingAccount =
            value.ViewerKind == CreatorProfileViewerKind.Authenticated &&
            (!value.ViewerAccountId.HasValue || value.ViewerAccountId.Value == Guid.Empty);
        if (!Enum.IsDefined(value.ViewerKind) ||
            anonymousHasAccount ||
            authenticatedMissingAccount)
        {
            throw new ArgumentException("Creator profile viewer context is inconsistent.", nameof(value));
        }
    }

    private static void Validate(
        CreatorProfileDisclosurePreferences value,
        DateTimeOffset profileCreatedAt)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        if (value.UserAccountId == Guid.Empty ||
            value.UpdatedAt.Offset != TimeSpan.Zero ||
            value.UpdatedAt < profileCreatedAt)
        {
            throw new ArgumentException("Creator profile disclosure preferences are invalid.", nameof(value));
        }
    }

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported creator profile read version.");
        }
    }
}
