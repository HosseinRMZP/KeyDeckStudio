namespace KeyDeckStudio.Core.Media;

/// <summary>Immutable metadata for one private machine-local media asset.</summary>
public sealed record LocalMediaAsset(
    string ReferenceId,
    LocalMediaKind Kind,
    string DisplayName,
    string FileExtension,
    long SizeBytes,
    string Sha256,
    DateTimeOffset ImportedAtUtc);

/// <summary>Closed local media kinds supported by the first catalog.</summary>
public enum LocalMediaKind
{
    /// <summary>A private imported audio asset.</summary>
    Audio = 0,

    /// <summary>A private imported video asset.</summary>
    Video = 1,
}
