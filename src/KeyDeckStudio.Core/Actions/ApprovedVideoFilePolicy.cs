using System.IO;

namespace KeyDeckStudio.Core.Actions;

/// <summary>Validates controlled local video assets explicitly selected by the user.</summary>
public static class ApprovedVideoFilePolicy
{
    /// <summary>Validates and normalizes a supported local video path.</summary>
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
        if (!extension.Equals(".mp4", StringComparison.OrdinalIgnoreCase) &&
            !extension.Equals(".webm", StringComparison.OrdinalIgnoreCase))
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
