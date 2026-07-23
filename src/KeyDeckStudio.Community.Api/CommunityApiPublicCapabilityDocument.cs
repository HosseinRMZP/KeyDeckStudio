using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>The immutable false-only public capability document for the disabled host.</summary>
public sealed class CommunityApiPublicCapabilityDocument
{
    private CommunityApiPublicCapabilityDocument()
    {
    }

    /// <summary>Gets the only current document instance.</summary>
    public static CommunityApiPublicCapabilityDocument Disabled { get; } = new();

    /// <summary>Gets the document schema version.</summary>
    public int Version => IdentityContractValidator.CurrentVersion;

    /// <summary>Gets whether account workflows are available.</summary>
    public bool AccountsEnabled => false;

    /// <summary>Gets whether Google sign-in is available.</summary>
    public bool GoogleSignInEnabled => false;

    /// <summary>Gets whether email sign-in is available.</summary>
    public bool EmailSignInEnabled => false;

    /// <summary>Gets whether Creator Profile workflows are available.</summary>
    public bool CreatorProfilesEnabled => false;
}
