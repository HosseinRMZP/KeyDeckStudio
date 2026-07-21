using System.Collections.ObjectModel;
using KeyDeckStudio.Core.Future;

namespace KeyDeckStudio.Identity;

/// <summary>Fail-closed gates for future private media-upload admission.</summary>
/// <param name="Version">The policy version.</param>
/// <param name="AccountsEnabled">Whether account workflows may be considered.</param>
/// <param name="UploadsEnabled">Whether upload admission may be considered.</param>
public sealed record PrivateMediaUploadCapabilities(
    int Version,
    bool AccountsEnabled,
    bool UploadsEnabled)
{
    /// <summary>Gets the default with every upload capability disabled.</summary>
    public static PrivateMediaUploadCapabilities Disabled { get; } =
        new(IdentityContractValidator.CurrentVersion, AccountsEnabled: false, UploadsEnabled: false);
}

/// <summary>An authenticated caller context for a future private upload request.</summary>
/// <param name="Version">The policy version.</param>
/// <param name="CallerKind">Whether the caller is authenticated.</param>
/// <param name="AuthenticatedAccountId">The authenticated account ID, or null when anonymous.</param>
public sealed record PrivateMediaUploadOwnerContext(
    int Version,
    CreatorProfileViewerKind CallerKind,
    Guid? AuthenticatedAccountId)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateMediaUploadOwnerContext)} {{ CallerKind = {CallerKind}, Caller = [REDACTED] }}";
}

/// <summary>Untrusted declared metadata for future private quarantine admission.</summary>
/// <param name="Version">The contract version.</param>
/// <param name="RequestId">The opaque idempotency request ID.</param>
/// <param name="UserAccountId">The claimed owner account ID.</param>
/// <param name="AssetType">The existing future media discriminator.</param>
/// <param name="InitialVisibility">The requested initial visibility, which must be private.</param>
/// <param name="DeclaredSizeBytes">The untrusted declared byte length.</param>
/// <param name="DeclaredMimeType">The bounded lowercase MIME claim.</param>
/// <param name="DeclaredFileExtension">The bounded lowercase extension claim without a filename.</param>
/// <param name="RequestedAt">The UTC request time.</param>
public sealed record PrivateMediaUploadIntent(
    int Version,
    Guid RequestId,
    Guid UserAccountId,
    MediaAssetType AssetType,
    ContentVisibility InitialVisibility,
    long DeclaredSizeBytes,
    string DeclaredMimeType,
    string DeclaredFileExtension,
    DateTimeOffset RequestedAt)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(PrivateMediaUploadIntent)} {{ AssetType = {AssetType}, DeclaredMetadata = [REDACTED], Owner = [REDACTED] }}";
}

/// <summary>Public initial private-upload format and size limits.</summary>
public static class PrivateMediaUploadLimits
{
    /// <summary>Gets the maximum declared size for a short audio clip.</summary>
    public const long MaximumAudioBytes = 25L * 1024 * 1024;

    /// <summary>Gets the maximum declared size for a short video meme.</summary>
    public const long MaximumVideoBytes = 250L * 1024 * 1024;

    private static readonly ReadOnlyDictionary<string, string> AudioFormatsValue =
        new(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [".mp3"] = "audio/mpeg",
            [".ogg"] = "audio/ogg",
            [".wav"] = "audio/wav",
        });

    private static readonly ReadOnlyDictionary<string, string> VideoFormatsValue =
        new(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [".mp4"] = "video/mp4",
            [".webm"] = "video/webm",
        });

    /// <summary>Gets the initial exact extension-to-MIME allowlist for short audio.</summary>
    public static IReadOnlyDictionary<string, string> AudioFormats => AudioFormatsValue;

    /// <summary>Gets the initial exact extension-to-MIME allowlist for video memes.</summary>
    public static IReadOnlyDictionary<string, string> VideoFormats => VideoFormatsValue;
}

internal enum PrivateMediaUploadStopReason
{
    None = 0,
    AccountsDisabled = 1,
    UploadsDisabled = 2,
    NotOwner = 3,
    AccountUnavailable = 4,
    VisibilityNotPrivate = 5,
    UnsupportedAssetType = 6,
    UnsupportedDeclaredFormat = 7,
    DeclaredSizeOutOfRange = 8,
}

internal sealed record PrivateMediaUploadDecision(
    bool Allowed,
    PrivateMediaUploadStopReason StopReason)
{
    public IdentityPublicResult ToPublicResult(Guid requestId)
    {
        if (requestId == Guid.Empty)
        {
            throw new ArgumentException("Request ID cannot be empty.", nameof(requestId));
        }

        return Allowed
            ? new(1, requestId, IdentityPublicOutcome.Accepted, ErrorCode: null)
            : new(1, requestId, IdentityPublicOutcome.Rejected, IdentityPublicErrorCode.RequestRejected);
    }
}

internal static class PrivateMediaUploadAdmissionPolicy
{
    public static PrivateMediaUploadDecision Evaluate(
        PrivateMediaUploadCapabilities capabilities,
        PrivateMediaUploadOwnerContext context,
        UserAccount account,
        PrivateMediaUploadIntent intent)
    {
        Validate(capabilities);
        Validate(context);
        IdentityContractValidator.Validate(account);
        ValidateIntent(intent);

        if (!capabilities.AccountsEnabled)
        {
            return Deny(PrivateMediaUploadStopReason.AccountsDisabled);
        }

        if (!capabilities.UploadsEnabled)
        {
            return Deny(PrivateMediaUploadStopReason.UploadsDisabled);
        }

        if (context.CallerKind != CreatorProfileViewerKind.Authenticated ||
            context.AuthenticatedAccountId != intent.UserAccountId ||
            account.Id != intent.UserAccountId)
        {
            return Deny(PrivateMediaUploadStopReason.NotOwner);
        }

        if (account.Status != UserAccountStatus.Active)
        {
            return Deny(PrivateMediaUploadStopReason.AccountUnavailable);
        }

        if (intent.InitialVisibility != ContentVisibility.Private)
        {
            return Deny(PrivateMediaUploadStopReason.VisibilityNotPrivate);
        }

        var formats = intent.AssetType switch
        {
            MediaAssetType.SoundClip => PrivateMediaUploadLimits.AudioFormats,
            MediaAssetType.VideoMeme => PrivateMediaUploadLimits.VideoFormats,
            _ => null,
        };
        if (formats is null)
        {
            return Deny(PrivateMediaUploadStopReason.UnsupportedAssetType);
        }

        if (!formats.TryGetValue(intent.DeclaredFileExtension, out var requiredMime) ||
            !string.Equals(requiredMime, intent.DeclaredMimeType, StringComparison.Ordinal))
        {
            return Deny(PrivateMediaUploadStopReason.UnsupportedDeclaredFormat);
        }

        var maximum = intent.AssetType == MediaAssetType.SoundClip
            ? PrivateMediaUploadLimits.MaximumAudioBytes
            : PrivateMediaUploadLimits.MaximumVideoBytes;
        return intent.DeclaredSizeBytes is > 0 && intent.DeclaredSizeBytes <= maximum
            ? new(Allowed: true, PrivateMediaUploadStopReason.None)
            : Deny(PrivateMediaUploadStopReason.DeclaredSizeOutOfRange);
    }

    private static PrivateMediaUploadDecision Deny(PrivateMediaUploadStopReason reason) =>
        new(Allowed: false, reason);

    private static void Validate(PrivateMediaUploadCapabilities value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
    }

    private static void Validate(PrivateMediaUploadOwnerContext value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        var anonymousHasAccount =
            value.CallerKind == CreatorProfileViewerKind.Anonymous && value.AuthenticatedAccountId is not null;
        var authenticatedMissingAccount =
            value.CallerKind == CreatorProfileViewerKind.Authenticated &&
            (!value.AuthenticatedAccountId.HasValue || value.AuthenticatedAccountId.Value == Guid.Empty);
        if (!Enum.IsDefined(value.CallerKind) || anonymousHasAccount || authenticatedMissingAccount)
        {
            throw new ArgumentException("Private-upload caller context is inconsistent.", nameof(value));
        }
    }

    internal static void ValidateIntent(PrivateMediaUploadIntent value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateVersion(value.Version);
        if (value.RequestId == Guid.Empty || value.UserAccountId == Guid.Empty)
        {
            throw new ArgumentException("Private-upload opaque IDs cannot be empty.", nameof(value));
        }

        if (!Enum.IsDefined(value.AssetType) || !Enum.IsDefined(value.InitialVisibility))
        {
            throw new ArgumentException("Private-upload media discriminator is invalid.", nameof(value));
        }

        if (value.DeclaredMimeType is null ||
            value.DeclaredMimeType.Length is < 3 or > 64 ||
            value.DeclaredMimeType.Any(character =>
                !char.IsAsciiLetterOrDigit(character) && character is not '/' and not '+' and not '-' and not '.' ) ||
            value.DeclaredMimeType.Any(char.IsUpper))
        {
            throw new ArgumentException("Declared MIME type is not bounded lowercase ASCII.", nameof(value));
        }

        if (value.DeclaredFileExtension is null ||
            value.DeclaredFileExtension.Length is < 2 or > 10 ||
            value.DeclaredFileExtension[0] != '.' ||
            value.DeclaredFileExtension.Skip(1).Any(character => !char.IsAsciiLetterOrDigit(character)) ||
            value.DeclaredFileExtension.Any(char.IsUpper))
        {
            throw new ArgumentException("Declared extension is not bounded lowercase ASCII.", nameof(value));
        }

        if (value.RequestedAt.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Private-upload request time must be UTC.", nameof(value));
        }
    }

    private static void ValidateVersion(int version)
    {
        if (version != IdentityContractValidator.CurrentVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported private-upload contract version.");
        }
    }
}
