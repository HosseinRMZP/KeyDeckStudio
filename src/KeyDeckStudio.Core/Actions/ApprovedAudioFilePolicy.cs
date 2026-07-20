using System.IO;

namespace KeyDeckStudio.Core.Actions;

/// <summary>Validates local audio assets explicitly selected by the user.</summary>
public static class ApprovedAudioFilePolicy
{
    /// <summary>Validates and normalizes a supported local audio path.</summary>
    /// <param name="filePath">Candidate audio file path.</param>
    /// <param name="normalizedPath">Canonical path when accepted.</param>
    /// <returns><see langword="true"/> for a local WAV, MP3, or WMA file path.</returns>
    public static bool TryNormalize(string? filePath, out string normalizedPath)
    {
        normalizedPath = string.Empty;
        if (string.IsNullOrWhiteSpace(filePath) ||
            filePath.Length > ApprovedExecutablePolicy.MaximumPathLength ||
            !Path.IsPathFullyQualified(filePath) ||
            filePath.StartsWith(@"\\", StringComparison.Ordinal) ||
            filePath.Any(char.IsControl))
        {
            return false;
        }

        var extension = Path.GetExtension(filePath);
        if (!extension.Equals(".wav", StringComparison.OrdinalIgnoreCase) &&
            !extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase) &&
            !extension.Equals(".wma", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            normalizedPath = Path.GetFullPath(filePath);
            return true;
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }
}
