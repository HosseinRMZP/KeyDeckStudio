using KeyDeckStudio.Core.Media;

namespace KeyDeckStudio.Application.Media;

/// <summary>Resolves validated controlled media for a future preview consumer.</summary>
public interface ILocalMediaPreviewSource
{
    /// <summary>Resolves one opaque local-media reference without starting playback.</summary>
    Task<LocalMediaPreviewResolution> ResolveAsync(
        string referenceId,
        LocalMediaKind expectedKind,
        CancellationToken cancellationToken);
}

/// <summary>Fail-closed preview-source outcomes.</summary>
public enum LocalMediaPreviewResolutionStatus
{
    /// <summary>The exact validated controlled asset is available.</summary>
    Ready = 0,

    /// <summary>The opaque reference does not exist.</summary>
    NotFound = 1,

    /// <summary>The asset or metadata changed after import.</summary>
    Stale = 2,

    /// <summary>The reference exists for another media kind.</summary>
    TypeMismatch = 3,
}

/// <summary>Validated data for a future read-only local preview.</summary>
public sealed record LocalMediaPreviewResolution(
    LocalMediaPreviewResolutionStatus Status,
    LocalMediaKind Kind,
    LocalMediaAsset? Asset = null,
    string? ControlledLocalPath = null);
