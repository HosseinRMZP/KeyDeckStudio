using System.Text.RegularExpressions;

namespace KeyDeckStudio.Infrastructure.Logging;

/// <summary>Redacts common secret-bearing key/value fragments before persistence.</summary>
public static partial class SensitiveValueRedactor
{
    /// <summary>Returns a log-safe representation of a message.</summary>
    public static string Redact(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return SecretPattern().Replace(message, static match => $"{match.Groups[1].Value}=[REDACTED]");
    }

    [GeneratedRegex(
        @"(?i)\b(password|api[_-]?key|token|authorization)\s*[:=]\s*(?:(?:bearer|basic)\s+)?[^\s,;]+",
        RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 100)]
    private static partial Regex SecretPattern();
}
