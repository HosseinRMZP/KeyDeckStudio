using KeyDeckStudio.Community.Api;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityApiPublicCapabilityDocumentTests
{
    [Fact]
    public void CurrentDocumentIsVersionedAndCompletelyDisabled()
    {
        var document = CommunityApiPublicCapabilityDocument.Disabled;

        Assert.Equal(1, document.Version);
        Assert.False(document.AccountsEnabled);
        Assert.False(document.GoogleSignInEnabled);
        Assert.False(document.EmailSignInEnabled);
        Assert.False(document.CreatorProfilesEnabled);
        Assert.Same(document, CommunityApiPublicCapabilityDocument.Disabled);
    }
}
