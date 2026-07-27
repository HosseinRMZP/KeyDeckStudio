namespace KeyDeckStudio.Identity;

/// <summary>Product operations covered by the Guest Mode account boundary.</summary>
public enum GuestModeOperation
{
    /// <summary>Creates, edits, or executes machine-local automation.</summary>
    LocalAutomation = 0,
    /// <summary>Imports or uses user-selected machine-local media.</summary>
    LocalMedia = 1,
    /// <summary>Creates or uses a machine-local playlist.</summary>
    LocalPlaylist = 2,
    /// <summary>Configures local devices, keys, bindings, or layers.</summary>
    KeyboardPersonalization = 3,
    /// <summary>Stores an account backup in a remote service.</summary>
    CloudBackup = 4,
    /// <summary>Synchronizes account data between devices.</summary>
    CloudSync = 5,
    /// <summary>Downloads account-bound Community content.</summary>
    CommunityDownload = 6,
    /// <summary>Uploads private media into quarantine.</summary>
    PrivateUpload = 7,
    /// <summary>Publishes reviewed account-owned content.</summary>
    PublicPublishing = 8,
    /// <summary>Performs Like, Follow, Comment, or related social work.</summary>
    SocialInteraction = 9,
    /// <summary>Creates or changes the account's public Creator Profile.</summary>
    ManagePublicCreatorProfile = 10,
}

/// <summary>Independent future gates used only by the pure Guest Mode policy.</summary>
public sealed record GuestModeCapabilities(
    int Version,
    bool AccountsEnabled,
    bool CommunityEnabled,
    bool UploadsEnabled,
    bool SocialFeaturesEnabled,
    bool CloudSyncEnabled)
{
    /// <summary>All remote operations disabled while local Guest Mode remains available.</summary>
    public static GuestModeCapabilities Disabled { get; } =
        new(IdentityContractValidator.CurrentVersion, false, false, false, false, false);
}

/// <summary>Minimal redacted caller evidence for account-gated product operations.</summary>
public sealed record GuestModeCallerContext(
    int Version,
    CreatorProfileViewerKind CallerKind,
    Guid? AuthenticatedAccountId)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(GuestModeCallerContext)} {{ CallerKind = {CallerKind}, Caller = [REDACTED] }}";
}

internal enum GuestModeStopReason
{
    None = 0,
    AccountsDisabled = 1,
    CapabilityDisabled = 2,
    AuthenticationRequired = 3,
    AccountUnavailable = 4,
}

internal sealed record GuestModeCapabilityDecision(
    bool Allowed,
    GuestModeStopReason StopReason);

/// <summary>
/// Pure fail-closed boundary: local work never requires an account; remote work always does.
/// </summary>
internal static class GuestModeCapabilityPolicy
{
    internal static GuestModeCapabilityDecision Evaluate(
        GuestModeCapabilities capabilities,
        GuestModeCallerContext caller,
        GuestModeOperation operation,
        UserAccount? account)
    {
        Validate(capabilities, caller, operation, account);
        if (IsLocal(operation))
        {
            return Allow();
        }

        if (!capabilities.AccountsEnabled)
        {
            return Deny(GuestModeStopReason.AccountsDisabled);
        }

        if (!RequiredCapabilityEnabled(capabilities, operation))
        {
            return Deny(GuestModeStopReason.CapabilityDisabled);
        }

        if (caller.CallerKind != CreatorProfileViewerKind.Authenticated ||
            !caller.AuthenticatedAccountId.HasValue ||
            account is null ||
            caller.AuthenticatedAccountId.Value != account.Id)
        {
            return Deny(GuestModeStopReason.AuthenticationRequired);
        }

        return account.Status == UserAccountStatus.Active
            ? Allow()
            : Deny(GuestModeStopReason.AccountUnavailable);
    }

    private static bool IsLocal(GuestModeOperation operation) =>
        operation <= GuestModeOperation.KeyboardPersonalization;

    private static bool RequiredCapabilityEnabled(
        GuestModeCapabilities capabilities,
        GuestModeOperation operation) =>
        operation switch
        {
            GuestModeOperation.CloudBackup or GuestModeOperation.CloudSync =>
                capabilities.CloudSyncEnabled,
            GuestModeOperation.CommunityDownload =>
                capabilities.CommunityEnabled,
            GuestModeOperation.PrivateUpload =>
                capabilities.UploadsEnabled,
            GuestModeOperation.PublicPublishing =>
                capabilities.CommunityEnabled && capabilities.UploadsEnabled,
            GuestModeOperation.SocialInteraction =>
                capabilities.CommunityEnabled && capabilities.SocialFeaturesEnabled,
            GuestModeOperation.ManagePublicCreatorProfile =>
                capabilities.CommunityEnabled,
            _ => false,
        };

    private static void Validate(
        GuestModeCapabilities capabilities,
        GuestModeCallerContext caller,
        GuestModeOperation operation,
        UserAccount? account)
    {
        ArgumentNullException.ThrowIfNull(capabilities);
        ArgumentNullException.ThrowIfNull(caller);
        if (capabilities.Version != IdentityContractValidator.CurrentVersion ||
            caller.Version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(
                nameof(capabilities),
                "Unsupported Guest Mode contract version.");
        }

        if (!Enum.IsDefined(operation) || !Enum.IsDefined(caller.CallerKind))
        {
            throw new ArgumentOutOfRangeException(
                nameof(operation),
                "Unsupported Guest Mode discriminator.");
        }

        var validGuest =
            caller.CallerKind == CreatorProfileViewerKind.Anonymous &&
            caller.AuthenticatedAccountId is null;
        var validAuthenticated =
            caller.CallerKind == CreatorProfileViewerKind.Authenticated &&
            caller.AuthenticatedAccountId.HasValue &&
            caller.AuthenticatedAccountId.Value != Guid.Empty;
        if (!validGuest && !validAuthenticated)
        {
            throw new ArgumentException(
                "Guest Mode caller evidence is inconsistent.",
                nameof(caller));
        }

        if (account is not null)
        {
            IdentityContractValidator.Validate(account);
        }
    }

    private static GuestModeCapabilityDecision Allow() =>
        new(true, GuestModeStopReason.None);

    private static GuestModeCapabilityDecision Deny(GuestModeStopReason reason) =>
        new(false, reason);
}
