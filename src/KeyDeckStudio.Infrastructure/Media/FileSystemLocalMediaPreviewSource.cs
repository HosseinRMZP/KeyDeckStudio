using System.Security;
using KeyDeckStudio.Application.Media;
using KeyDeckStudio.Core.Media;
using KeyDeckStudio.Infrastructure.Persistence;

namespace KeyDeckStudio.Infrastructure.Media;

/// <summary>Resolves hash-validated catalog assets to controlled read-only preview paths.</summary>
public sealed class FileSystemLocalMediaPreviewSource(
    ILocalMediaCatalog audioCatalog,
    ILocalVideoCatalog videoCatalog,
    DataPathResolver pathResolver) : ILocalMediaPreviewSource
{
    /// <inheritdoc />
    public async Task<LocalMediaPreviewResolution> ResolveAsync(
        string referenceId,
        LocalMediaKind expectedKind,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Enum.IsDefined(expectedKind))
        {
            throw new ArgumentOutOfRangeException(nameof(expectedKind), expectedKind, null);
        }

        var actualKind = GetReferenceKind(referenceId);
        if (actualKind is null)
        {
            return new LocalMediaPreviewResolution(
                LocalMediaPreviewResolutionStatus.NotFound,
                expectedKind);
        }

        if (actualKind != expectedKind)
        {
            return new LocalMediaPreviewResolution(
                LocalMediaPreviewResolutionStatus.TypeMismatch,
                actualKind.Value);
        }

        try
        {
            var asset = expectedKind == LocalMediaKind.Audio
                ? await audioCatalog.GetAsync(referenceId, cancellationToken).ConfigureAwait(false)
                : await videoCatalog.GetAsync(referenceId, cancellationToken).ConfigureAwait(false);
            if (asset is null)
            {
                return new LocalMediaPreviewResolution(
                    LocalMediaPreviewResolutionStatus.NotFound,
                    expectedKind);
            }

            if (!IsValidAsset(referenceId, expectedKind, asset))
            {
                return new LocalMediaPreviewResolution(
                    LocalMediaPreviewResolutionStatus.Stale,
                    expectedKind);
            }

            var localPath = BuildControlledPath(asset);
            return File.Exists(localPath)
                ? new LocalMediaPreviewResolution(
                    LocalMediaPreviewResolutionStatus.Ready,
                    expectedKind,
                    asset,
                    localPath)
                : new LocalMediaPreviewResolution(
                    LocalMediaPreviewResolutionStatus.Stale,
                    expectedKind);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is
            InvalidDataException or
            IOException or
            UnauthorizedAccessException or
            SecurityException)
        {
            return new LocalMediaPreviewResolution(
                LocalMediaPreviewResolutionStatus.Stale,
                expectedKind);
        }
    }

    private string BuildControlledPath(LocalMediaAsset asset)
    {
        var kindDirectory = asset.Kind == LocalMediaKind.Audio ? "audio" : "video";
        var fileName = $"{kindDirectory}{asset.FileExtension}";
        var controlledRoot = Path.GetFullPath(Path.Combine(
            pathResolver.GetDataRoot(),
            "media",
            kindDirectory));
        var candidate = Path.GetFullPath(Path.Combine(controlledRoot, asset.ReferenceId, fileName));
        var requiredPrefix = controlledRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!candidate.StartsWith(requiredPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Preview path escaped controlled local storage.");
        }

        return candidate;
    }

    private static bool IsValidAsset(
        string referenceId,
        LocalMediaKind expectedKind,
        LocalMediaAsset asset) =>
        string.Equals(asset.ReferenceId, referenceId, StringComparison.Ordinal) &&
        asset.Kind == expectedKind &&
        expectedKind switch
        {
            LocalMediaKind.Audio => asset.FileExtension is ".wav" or ".mp3" or ".wma",
            LocalMediaKind.Video => asset.FileExtension is ".mp4" or ".webm",
            _ => false,
        };

    private static LocalMediaKind? GetReferenceKind(string? referenceId)
    {
        if (referenceId is not { Length: 36 })
        {
            return null;
        }

        var kind = referenceId.StartsWith("aud_", StringComparison.Ordinal)
            ? LocalMediaKind.Audio
            : referenceId.StartsWith("vid_", StringComparison.Ordinal)
                ? LocalMediaKind.Video
                : (LocalMediaKind?)null;
        if (kind is null)
        {
            return null;
        }

        foreach (var character in referenceId.AsSpan(4))
        {
            if (character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f'))
            {
                return null;
            }
        }

        return kind;
    }
}
