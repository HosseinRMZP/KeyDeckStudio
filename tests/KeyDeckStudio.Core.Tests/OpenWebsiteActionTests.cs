using KeyDeckStudio.Core.Actions;

namespace KeyDeckStudio.Core.Tests;

public sealed class OpenWebsiteActionTests
{
    [Fact]
    public void ConstructorStoresNormalizedHttpsUrl()
    {
        var action = new OpenWebsiteAction("https://example.com");

        Assert.Equal("https://example.com/", action.Url);
    }

    [Theory]
    [InlineData("")]
    [InlineData("http://example.com")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://user:secret@example.com")]
    [InlineData("https://example.com/line\nbreak")]
    public void ConstructorRejectsUnapprovedUrl(string url)
    {
        Assert.ThrowsAny<ArgumentException>(() => new OpenWebsiteAction(url));
    }

    [Fact]
    public void ConstructorRejectsUrlBeyondMaximumLength()
    {
        var url = $"https://example.com/{new string('x', ApprovedWebsitePolicy.MaximumUrlLength)}";

        Assert.ThrowsAny<ArgumentException>(() => new OpenWebsiteAction(url));
    }
}
