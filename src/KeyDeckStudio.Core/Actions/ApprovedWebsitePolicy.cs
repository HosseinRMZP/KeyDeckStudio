namespace KeyDeckStudio.Core.Actions;

/// <summary>Validates user-reviewed website addresses before browser launch or persistence.</summary>
public static class ApprovedWebsitePolicy
{
    /// <summary>Largest accepted normalized website address.</summary>
    public const int MaximumUrlLength = 2_048;

    /// <summary>Normalizes an absolute HTTPS address without credentials.</summary>
    public static bool TryNormalize(string? value, out string normalizedUrl)
    {
        normalizedUrl = string.Empty;
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length > MaximumUrlLength ||
            value.Any(char.IsControl))
        {
            return false;
        }

        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(uri.Host) ||
            !string.IsNullOrEmpty(uri.UserInfo) ||
            Uri.CheckHostName(uri.Host) == UriHostNameType.Unknown)
        {
            return false;
        }

        normalizedUrl = uri.AbsoluteUri;
        return normalizedUrl.Length <= MaximumUrlLength;
    }
}
