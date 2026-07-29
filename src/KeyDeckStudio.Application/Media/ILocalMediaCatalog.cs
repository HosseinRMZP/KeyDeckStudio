using KeyDeckStudio.Core.Media;

namespace KeyDeckStudio.Application.Media;

/// <summary>Private local media import and metadata boundary.</summary>
public interface ILocalMediaCatalog
{
    /// <summary>Imports one explicitly selected local audio file into controlled storage.</summary>
    Task<LocalMediaImportResult> ImportAudioAsync(
        string selectedFilePath,
        CancellationToken cancellationToken);

    /// <summary>Gets one validated local asset by opaque ID.</summary>
    Task<LocalMediaAsset?> GetAsync(string referenceId, CancellationToken cancellationToken);

    /// <summary>Lists bounded validated local audio metadata without exposing paths.</summary>
    Task<IReadOnlyList<LocalMediaAsset>> ListAsync(CancellationToken cancellationToken);
}

/// <summary>Closed local import outcomes.</summary>
public enum LocalMediaImportStatus
{
    /// <summary>The asset was copied and committed to controlled storage.</summary>
    Imported = 0,

    /// <summary>The selected path is missing or outside the local-file policy.</summary>
    InvalidPath = 1,

    /// <summary>The extension is not supported by this catalog version.</summary>
    UnsupportedFormat = 2,

    /// <summary>The selected file exceeds the bounded local size.</summary>
    TooLarge = 3,

    /// <summary>The file signature does not match its extension.</summary>
    SignatureMismatch = 4,

    /// <summary>A local I/O failure prevented a complete atomic import.</summary>
    IoFailure = 5,
}

/// <summary>Import result containing metadata only after a complete commit.</summary>
public sealed record LocalMediaImportResult(
    LocalMediaImportStatus Status,
    LocalMediaAsset? Asset = null)
{
    /// <summary>Gets whether an imported asset is available.</summary>
    public bool IsImported => Status == LocalMediaImportStatus.Imported && Asset is not null;
}
