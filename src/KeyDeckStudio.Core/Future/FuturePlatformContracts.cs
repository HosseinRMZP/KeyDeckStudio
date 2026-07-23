using System.Collections.ObjectModel;

namespace KeyDeckStudio.Core.Future;

/// <summary>Distinguishes local automation configuration from social identity.</summary>
public enum ProfileKind
{
    /// <summary>Local devices, keys, bindings, layers, and actions.</summary>
    AutomationProfile = 0,
    /// <summary>Account identity, public content, collections, and social state.</summary>
    CreatorProfile = 1,
}

/// <summary>Supported future media metadata discriminators.</summary>
public enum MediaAssetType
{
    /// <summary>A short audio clip.</summary>
    SoundClip = 0,
    /// <summary>A short video meme.</summary>
    VideoMeme = 1,
    /// <summary>An inert raster-image meme.</summary>
    ImageMeme = 2,
    /// <summary>A typed camera-effect definition.</summary>
    CameraEffect = 3,
    /// <summary>An OBS configuration preset.</summary>
    ObsPreset = 4,
    /// <summary>An overlay configuration preset.</summary>
    OverlayPreset = 5,
    /// <summary>An inert declarative action pack.</summary>
    ActionPack = 6,
    /// <summary>An inert icon pack.</summary>
    IconPack = 7,
}

/// <summary>Visibility applied independently from moderation state.</summary>
public enum ContentVisibility
{
    /// <summary>Visible only to its owner and authorized collaborators.</summary>
    Private = 0,
    /// <summary>Reachable by a direct reference but absent from public discovery.</summary>
    Unlisted = 1,
    /// <summary>Eligible for public delivery after moderation approval.</summary>
    Public = 2,
    /// <summary>Unavailable for ordinary delivery.</summary>
    Removed = 3,
}

/// <summary>Future server-side moderation workflow states.</summary>
public enum MediaModerationStatus
{
    /// <summary>Waiting for processing or review.</summary>
    Pending = 0,
    /// <summary>Automated processing is active.</summary>
    Processing = 1,
    /// <summary>Approved for its requested visibility.</summary>
    Approved = 2,
    /// <summary>Rejected with an actionable policy result.</summary>
    Rejected = 3,
    /// <summary>Isolated from delivery pending further action.</summary>
    Quarantined = 4,
    /// <summary>Removed after moderation or legal action.</summary>
    Removed = 5,
}

/// <summary>Supported future collection metadata discriminators.</summary>
public enum CollectionType
{
    /// <summary>An ordered soundboard.</summary>
    Soundboard = 0,
    /// <summary>An ordered video playlist.</summary>
    VideoPlaylist = 1,
    /// <summary>An ordered camera-effect collection.</summary>
    CameraEffectCollection = 2,
    /// <summary>A collection containing multiple supported asset types.</summary>
    MixedCollection = 3,
    /// <summary>A user's favorite-content projection.</summary>
    FavoriteCollection = 4,
    /// <summary>A creator-curated distributable pack.</summary>
    CreatorPack = 5,
}

/// <summary>Future capabilities that must remain disabled until their phase gates pass.</summary>
public enum FutureProductFeature
{
    /// <summary>Cloud accounts and authentication.</summary>
    Accounts = 0,
    /// <summary>Community discovery and public content.</summary>
    Community = 1,
    /// <summary>Remote media upload sessions.</summary>
    Uploads = 2,
    /// <summary>Likes, follows, comments, and notifications.</summary>
    SocialFeatures = 3,
    /// <summary>Camera-effect providers.</summary>
    CameraEffects = 4,
    /// <summary>Snap Camera Kit Web research provider.</summary>
    SnapCameraKit = 5,
    /// <summary>Copyright reporting and response workflows.</summary>
    CopyrightReporting = 6,
    /// <summary>Cloud backup and cross-device synchronization.</summary>
    CloudSync = 7,
    /// <summary>Preview-only typed local automation proposals.</summary>
    AutomationComposerPreview = 8,
    /// <summary>Local media playback actions and hosts.</summary>
    LocalMediaPlayback = 9,
    /// <summary>Explicit approval-to-key local automation persistence workflow.</summary>
    LocalAutomationWorkflow = 10,
    /// <summary>Reviewed machine-local monitor discovery and window placement automation.</summary>
    MultiMonitorAutomation = 11,
}

/// <summary>Defines the safe default state and stable names of future feature flags.</summary>
public static class FutureFeatureDefaults
{
    private static readonly ReadOnlyDictionary<FutureProductFeature, bool> values =
        new ReadOnlyDictionary<FutureProductFeature, bool>(
            Enum.GetValues<FutureProductFeature>().ToDictionary(feature => feature, _ => false));

    /// <summary>Gets every known future feature with a disabled value.</summary>
    public static IReadOnlyDictionary<FutureProductFeature, bool> Values => values;

    /// <summary>Gets the documented configuration key for a feature.</summary>
    /// <param name="feature">The future feature.</param>
    /// <returns>The stable configuration key.</returns>
    public static string GetConfigurationName(FutureProductFeature feature)
    {
        if (!values.ContainsKey(feature))
        {
            throw new ArgumentOutOfRangeException(nameof(feature), feature, "Unknown future product feature.");
        }

        return $"{feature}Enabled";
    }
}

/// <summary>Machine-local dependency kinds that cloud sync cannot resolve automatically.</summary>
public enum UnresolvedReferenceKind
{
    /// <summary>A local executable selected by the user.</summary>
    LocalExecutable = 0,
    /// <summary>A local media or data file.</summary>
    LocalFile = 1,
    /// <summary>A machine-local physical or output device.</summary>
    LocalDevice = 2,
    /// <summary>A protected secret reference, never its plaintext value.</summary>
    SecretReference = 3,
}

/// <summary>Represents a disabled local dependency awaiting explicit resolution on a machine.</summary>
/// <param name="Version">The positive contract version.</param>
/// <param name="ReferenceId">An opaque stable reference ID.</param>
/// <param name="Kind">The kind of local dependency.</param>
/// <param name="DisplayName">A safe user-facing label.</param>
/// <param name="ExpectedContentHash">An optional expected content hash for user verification.</param>
public sealed record UnresolvedLocalReference(
    int Version,
    string ReferenceId,
    UnresolvedReferenceKind Kind,
    string DisplayName,
    string? ExpectedContentHash);
