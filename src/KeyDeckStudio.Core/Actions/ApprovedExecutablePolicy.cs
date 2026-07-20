using System.IO;

namespace KeyDeckStudio.Core.Actions;

/// <summary>Validates executables explicitly selected for direct, argument-free launch.</summary>
public static class ApprovedExecutablePolicy
{
    /// <summary>Maximum executable path persisted by the current local schema.</summary>
    public const int MaximumPathLength = 1_024;

    /// <summary>
    /// Validates and normalizes a local executable path while excluding command interpreters,
    /// script hosts, network paths, and non-executable files.
    /// </summary>
    /// <param name="executablePath">Candidate path chosen by the user.</param>
    /// <param name="normalizedPath">Canonical absolute path when validation succeeds.</param>
    /// <returns><see langword="true"/> only for an approved local executable path.</returns>
    public static bool TryNormalize(string? executablePath, out string normalizedPath)
    {
        normalizedPath = string.Empty;
        if (string.IsNullOrWhiteSpace(executablePath) ||
            executablePath.Length > MaximumPathLength ||
            !Path.IsPathFullyQualified(executablePath) ||
            executablePath.StartsWith(@"\\", StringComparison.Ordinal) ||
            !string.Equals(Path.GetExtension(executablePath), ".exe", StringComparison.OrdinalIgnoreCase) ||
            executablePath.Any(char.IsControl))
        {
            return false;
        }

        var executableName = Path.GetFileName(executablePath);
        if (IsCommandInterpreterOrScriptHost(executableName))
        {
            return false;
        }

        try
        {
            normalizedPath = Path.GetFullPath(executablePath);
            return true;
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            normalizedPath = string.Empty;
            return false;
        }
    }

    private static bool IsCommandInterpreterOrScriptHost(string executableName) =>
        executableName.Equals("cmd.exe", StringComparison.OrdinalIgnoreCase) ||
        executableName.Equals("powershell.exe", StringComparison.OrdinalIgnoreCase) ||
        executableName.Equals("pwsh.exe", StringComparison.OrdinalIgnoreCase) ||
        executableName.Equals("wscript.exe", StringComparison.OrdinalIgnoreCase) ||
        executableName.Equals("cscript.exe", StringComparison.OrdinalIgnoreCase) ||
        executableName.Equals("mshta.exe", StringComparison.OrdinalIgnoreCase) ||
        executableName.Equals("rundll32.exe", StringComparison.OrdinalIgnoreCase) ||
        executableName.Equals("regsvr32.exe", StringComparison.OrdinalIgnoreCase);
}
