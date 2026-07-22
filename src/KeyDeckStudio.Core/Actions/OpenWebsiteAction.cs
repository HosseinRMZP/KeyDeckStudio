namespace KeyDeckStudio.Core.Actions;

/// <summary>Opens one user-reviewed HTTPS address in the Windows default browser.</summary>
public sealed class OpenWebsiteAction : BindingAction
{
    /// <summary>Initializes a validated website action.</summary>
    public OpenWebsiteAction(string url)
    {
        if (!ApprovedWebsitePolicy.TryNormalize(url, out var normalizedUrl))
        {
            throw new ArgumentException("The website address must be an absolute HTTPS URL without credentials.", nameof(url));
        }

        Url = normalizedUrl;
    }

    /// <summary>Gets the normalized HTTPS address.</summary>
    public string Url { get; }
}
