using KeyDeckStudio.Core.Media;

namespace KeyDeckStudio.Application.Media;

/// <summary>Private local video import and metadata boundary.</summary>
public interface ILocalVideoCatalog
{
    /// <summary>Imports one explicitly selected local video file into controlled storage.</summary>
    Task<LocalMediaImportResult> ImportVideoAsync(
        string selectedFilePath,
        CancellationToken cancellationToken);

    /// <summary>Gets one validated local video asset by opaque ID.</summary>
    Task<LocalMediaAsset?> GetAsync(string referenceId, CancellationToken cancellationToken);

    /// <summary>Lists bounded validated local video metadata without exposing paths.</summary>
    Task<IReadOnlyList<LocalMediaAsset>> ListAsync(CancellationToken cancellationToken);
}
