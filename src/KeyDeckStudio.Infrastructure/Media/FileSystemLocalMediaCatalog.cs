using System.Buffers;
using System.Globalization;
using System.IO;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Application.Media;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Media;
using KeyDeckStudio.Infrastructure.Persistence;

namespace KeyDeckStudio.Infrastructure.Media;

/// <summary>Imports private audio into a controlled data-root catalog using opaque identifiers.</summary>
public sealed class FileSystemLocalMediaCatalog(DataPathResolver pathResolver)
    : ILocalMediaCatalog, IAutomationResourceResolver
{
    /// <summary>Largest catalog listing returned to one caller.</summary>
    public const int MaximumListedAssets = 1_000;

    /// <summary>Largest local audio import accepted by this catalog version.</summary>
    public const long MaximumAudioBytes = 64L * 1024 * 1024;

    private const int CurrentMetadataVersion = 1;
    private const int MaximumMetadataBytes = 4_096;
    private const int MaximumDisplayNameLength = 120;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        MaxDepth = 8,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    /// <inheritdoc />
    public async Task<LocalMediaImportResult> ImportAudioAsync(
        string selectedFilePath,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!TryNormalizeSelectedPath(selectedFilePath, out var normalizedPath, out var extension))
        {
            return new LocalMediaImportResult(LocalMediaImportStatus.InvalidPath);
        }

        if (!IsSupportedExtension(extension))
        {
            return new LocalMediaImportResult(LocalMediaImportStatus.UnsupportedFormat);
        }

        try
        {
            var sourceInfo = new FileInfo(normalizedPath);
            if (!sourceInfo.Exists)
            {
                return new LocalMediaImportResult(LocalMediaImportStatus.InvalidPath);
            }

            if (sourceInfo.Length > MaximumAudioBytes)
            {
                return new LocalMediaImportResult(LocalMediaImportStatus.TooLarge);
            }

            await using var source = new FileStream(
                normalizedPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 81_920,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            var header = new byte[16];
            var headerLength = await source.ReadAsync(header, cancellationToken).ConfigureAwait(false);
            if (!LocalAudioSignaturePolicy.Matches(header.AsSpan(0, headerLength), extension))
            {
                return new LocalMediaImportResult(LocalMediaImportStatus.SignatureMismatch);
            }

            source.Position = 0;
            return await CommitImportAsync(source, normalizedPath, extension, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is
            IOException or
            UnauthorizedAccessException or
            SecurityException or
            NotSupportedException)
        {
            return new LocalMediaImportResult(LocalMediaImportStatus.IoFailure);
        }
    }

    /// <inheritdoc />
    public async Task<LocalMediaAsset?> GetAsync(
        string referenceId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsValidAudioReference(referenceId))
        {
            return null;
        }

        var assetDirectory = GetAssetDirectory(referenceId);
        var metadataPath = Path.Combine(assetDirectory, "metadata.json");
        if (!File.Exists(metadataPath))
        {
            return null;
        }

        try
        {
            var metadataInfo = new FileInfo(metadataPath);
            if (metadataInfo.Length is < 2 or > MaximumMetadataBytes)
            {
                throw new InvalidDataException("Local media metadata is outside the safe boundary.");
            }

            var json = await File.ReadAllTextAsync(metadataPath, cancellationToken).ConfigureAwait(false);
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = JsonOptions.MaxDepth });
            EnsureNoDuplicateProperties(document.RootElement);
            var metadata = JsonSerializer.Deserialize<LocalAudioMetadata>(json, JsonOptions) ??
                throw new InvalidDataException("Local media metadata is missing.");
            ValidateMetadata(referenceId, metadata);

            var mediaPath = GetMediaPath(referenceId, metadata.FileExtension);
            var mediaInfo = new FileInfo(mediaPath);
            if (!mediaInfo.Exists || mediaInfo.Length != metadata.SizeBytes)
            {
                throw new InvalidDataException("Local media bytes do not match metadata.");
            }

            var hash = await ComputeSha256Async(mediaPath, cancellationToken).ConfigureAwait(false);
            if (!string.Equals(hash, metadata.Sha256, StringComparison.Ordinal))
            {
                throw new InvalidDataException("Local media content hash does not match metadata.");
            }

            return new LocalMediaAsset(
                metadata.ReferenceId,
                LocalMediaKind.Audio,
                metadata.DisplayName,
                metadata.FileExtension,
                metadata.SizeBytes,
                metadata.Sha256,
                metadata.ImportedAtUtc);
        }
        catch (Exception exception) when (exception is
            JsonException or
            NullReferenceException or
            ArgumentException)
        {
            throw new InvalidDataException("Local media metadata is invalid.", exception);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<LocalMediaAsset>> ListAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var root = GetAudioRoot();
        if (!Directory.Exists(root))
        {
            return [];
        }

        var references = Directory.EnumerateDirectories(root, "aud_*")
            .Select(Path.GetFileName)
            .Where(IsValidAudioReference)
            .Order(StringComparer.Ordinal)
            .Take(MaximumListedAssets)
            .ToArray();
        var assets = new List<LocalMediaAsset>(references.Length);
        foreach (var reference in references)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (await GetAsync(reference!, cancellationToken)
                        .ConfigureAwait(false) is { } asset)
                {
                    assets.Add(asset);
                }
            }
            catch (Exception exception) when (exception is
                InvalidDataException or IOException or UnauthorizedAccessException or SecurityException)
            {
                // One corrupt or inaccessible entry remains absent from the safe listing.
            }
        }

        return assets
            .OrderByDescending(asset => asset.ImportedAtUtc)
            .ThenBy(asset => asset.ReferenceId, StringComparer.Ordinal)
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<AutomationResourceResolution> ResolveAsync(
        string referenceId,
        AutomationResourceKind expectedKind,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(expectedKind))
        {
            throw new ArgumentOutOfRangeException(nameof(expectedKind), expectedKind, null);
        }

        if (!IsValidAudioReference(referenceId))
        {
            return new AutomationResourceResolution(
                AutomationResourceResolutionStatus.NotFound,
                expectedKind);
        }

        if (expectedKind != AutomationResourceKind.Audio)
        {
            return new AutomationResourceResolution(
                AutomationResourceResolutionStatus.TypeMismatch,
                AutomationResourceKind.Audio);
        }

        try
        {
            var asset = await GetAsync(referenceId, cancellationToken).ConfigureAwait(false);
            return asset is null
                ? new AutomationResourceResolution(
                    AutomationResourceResolutionStatus.NotFound,
                    AutomationResourceKind.Audio)
                : new AutomationResourceResolution(
                    AutomationResourceResolutionStatus.Resolved,
                    AutomationResourceKind.Audio,
                    GetMediaPath(referenceId, asset.FileExtension));
        }
        catch (Exception exception) when (exception is
            InvalidDataException or
            IOException or
            UnauthorizedAccessException or
            SecurityException)
        {
            return new AutomationResourceResolution(
                AutomationResourceResolutionStatus.Stale,
                AutomationResourceKind.Audio);
        }
    }

    private async Task<LocalMediaImportResult> CommitImportAsync(
        Stream source,
        string normalizedSourcePath,
        string extension,
        CancellationToken cancellationToken)
    {
        var referenceId = $"aud_{Guid.NewGuid():N}";
        var audioRoot = GetAudioRoot();
        Directory.CreateDirectory(audioRoot);
        var temporaryDirectory = Path.Combine(audioRoot, $".{referenceId}.tmp");
        var finalDirectory = GetAssetDirectory(referenceId);
        Directory.CreateDirectory(temporaryDirectory);
        try
        {
            var mediaPath = Path.Combine(temporaryDirectory, $"audio{extension}");
            var (sizeBytes, sha256) = await CopyAndHashAsync(
                source,
                mediaPath,
                cancellationToken).ConfigureAwait(false);
            if (sizeBytes > MaximumAudioBytes)
            {
                return new LocalMediaImportResult(LocalMediaImportStatus.TooLarge);
            }

            var metadata = new LocalAudioMetadata(
                CurrentMetadataVersion,
                referenceId,
                CreateDisplayName(normalizedSourcePath),
                extension,
                sizeBytes,
                sha256,
                DateTimeOffset.UtcNow);
            var metadataJson = JsonSerializer.Serialize(metadata, JsonOptions);
            if (Encoding.UTF8.GetByteCount(metadataJson) > MaximumMetadataBytes)
            {
                throw new InvalidDataException("Local media metadata is outside the safe boundary.");
            }

            await File.WriteAllTextAsync(
                Path.Combine(temporaryDirectory, "metadata.json"),
                metadataJson,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            Directory.Move(temporaryDirectory, finalDirectory);
            return new LocalMediaImportResult(
                LocalMediaImportStatus.Imported,
                new LocalMediaAsset(
                    referenceId,
                    LocalMediaKind.Audio,
                    metadata.DisplayName,
                    extension,
                    sizeBytes,
                    sha256,
                    metadata.ImportedAtUtc));
        }
        finally
        {
            if (Directory.Exists(temporaryDirectory))
            {
                Directory.Delete(temporaryDirectory, recursive: true);
            }
        }
    }

    private static async Task<(long SizeBytes, string Sha256)> CopyAndHashAsync(
        Stream source,
        string destinationPath,
        CancellationToken cancellationToken)
    {
        await using var destination = new FileStream(
            destinationPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81_920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(81_920);
        long total = 0;
        try
        {
            while (true)
            {
                var read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                total = checked(total + read);
                if (total > MaximumAudioBytes)
                {
                    break;
                }

                hash.AppendData(buffer, 0, read);
                await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            }

            await destination.FlushAsync(cancellationToken).ConfigureAwait(false);
            return (total, Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant());
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    private static async Task<string> ComputeSha256Async(
        string path,
        CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81_920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static bool TryNormalizeSelectedPath(
        string? path,
        out string normalizedPath,
        out string extension)
    {
        normalizedPath = string.Empty;
        extension = string.Empty;
        if (string.IsNullOrWhiteSpace(path) ||
            path.Length > ApprovedExecutablePolicy.MaximumPathLength ||
            !Path.IsPathFullyQualified(path) ||
            path.StartsWith(@"\\", StringComparison.Ordinal) ||
            path.Any(char.IsControl))
        {
            return false;
        }

        try
        {
            normalizedPath = Path.GetFullPath(path);
            extension = Path.GetExtension(normalizedPath).ToLowerInvariant();
            return true;
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    private static bool IsSupportedExtension(string extension) =>
        extension is ".wav" or ".mp3" or ".wma";

    private static bool IsValidAudioReference(string? referenceId) => IsLowerHexReference(referenceId);

    private static bool IsLowerHexReference(string? referenceId)
    {
        if (referenceId is not { Length: 36 } || !referenceId.StartsWith("aud_", StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var character in referenceId.AsSpan(4))
        {
            if (character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f'))
            {
                return false;
            }
        }

        return true;
    }

    private string GetAudioRoot() => Path.Combine(pathResolver.GetDataRoot(), "media", "audio");

    private string GetAssetDirectory(string referenceId) => Path.Combine(GetAudioRoot(), referenceId);

    private string GetMediaPath(string referenceId, string extension) =>
        Path.Combine(GetAssetDirectory(referenceId), $"audio{extension}");

    private static string CreateDisplayName(string sourcePath)
    {
        var name = Path.GetFileNameWithoutExtension(sourcePath)
            .Normalize(NormalizationForm.FormC)
            .Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return "Imported audio";
        }

        return name.Length <= MaximumDisplayNameLength
            ? name
            : name[..MaximumDisplayNameLength];
    }

    private static void ValidateMetadata(string referenceId, LocalAudioMetadata metadata)
    {
        if (metadata.Version != CurrentMetadataVersion ||
            !string.Equals(metadata.ReferenceId, referenceId, StringComparison.Ordinal) ||
            string.IsNullOrWhiteSpace(metadata.DisplayName) ||
            metadata.DisplayName.Length > MaximumDisplayNameLength ||
            metadata.DisplayName.Any(char.IsControl) ||
            !IsSupportedExtension(metadata.FileExtension) ||
            metadata.SizeBytes is <= 0 or > MaximumAudioBytes ||
            metadata.Sha256.Length != 64 ||
            metadata.Sha256.Any(character => character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')) ||
            metadata.ImportedAtUtc == default ||
            metadata.ImportedAtUtc.Offset != TimeSpan.Zero)
        {
            throw new InvalidDataException("Local media metadata failed validation.");
        }
    }

    private static void EnsureNoDuplicateProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                {
                    throw new InvalidDataException("Local media metadata contains duplicate properties.");
                }

                EnsureNoDuplicateProperties(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                EnsureNoDuplicateProperties(item);
            }
        }
    }

    private sealed record LocalAudioMetadata(
        int Version,
        string ReferenceId,
        string DisplayName,
        string FileExtension,
        long SizeBytes,
        string Sha256,
        DateTimeOffset ImportedAtUtc);
}
