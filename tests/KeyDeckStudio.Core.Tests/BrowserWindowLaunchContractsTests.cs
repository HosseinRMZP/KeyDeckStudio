using KeyDeckStudio.Core.Windowing;

namespace KeyDeckStudio.Core.Tests;

public sealed class BrowserWindowLaunchContractsTests
{
    [Fact]
    public void RequestKeepsOpaqueApplicationAndDestinationSeparate()
    {
        var request = Request(destination: " HTTPS://EXAMPLE.COM/path ");

        Assert.Equal("browser-resource-1", request.ApplicationReferenceId);
        Assert.Equal("https://example.com/path", request.Destination);
        Assert.Equal(BrowserWindowLaunchMode.NewWindow, request.Mode);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" browser-resource-1")]
    [InlineData("browser\nresource")]
    public void InvalidApplicationReferencesAreRejected(string reference)
    {
        Assert.Throws<ArgumentException>(() => Request(applicationReferenceId: reference));
    }

    [Theory]
    [InlineData("http://example.com")]
    [InlineData("https://user:secret@example.com")]
    public void UnsafeDestinationsAreRejected(string destination)
    {
        Assert.Throws<ArgumentException>(() => Request(destination: destination));
    }

    [Theory]
    [InlineData(99)]
    [InlineData(30_001)]
    public void TimeoutIsBounded(int timeoutMilliseconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Request(timeoutMilliseconds: timeoutMilliseconds));
    }

    [Fact]
    public void SuccessfulResultRequiresExactProcessIdentity()
    {
        var process = new LaunchedProcessIdentity(
            Guid.NewGuid(),
            1234,
            new DateTimeOffset(2026, 7, 23, 23, 55, 0, TimeSpan.Zero));

        var result = BrowserWindowLaunchResult.Launched(process);

        Assert.Equal(BrowserWindowLaunchStatus.Launched, result.Status);
        Assert.Same(process, result.Process);
    }

    [Theory]
    [InlineData(BrowserWindowLaunchStatus.Disabled)]
    [InlineData(BrowserWindowLaunchStatus.Cancelled)]
    [InlineData(BrowserWindowLaunchStatus.ApplicationNotFound)]
    [InlineData(BrowserWindowLaunchStatus.TimedOut)]
    [InlineData(BrowserWindowLaunchStatus.StartFailed)]
    [InlineData(BrowserWindowLaunchStatus.IdentityUnavailable)]
    public void FailuresContainNoProcessIdentity(BrowserWindowLaunchStatus status)
    {
        var result = BrowserWindowLaunchResult.Failed(status);

        Assert.Equal(status, result.Status);
        Assert.Null(result.Process);
    }

    [Fact]
    public void SuccessfulStatusCannotBeForgedAsFailure()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BrowserWindowLaunchResult.Failed(BrowserWindowLaunchStatus.Launched));
    }

    private static BrowserWindowLaunchRequest Request(
        string applicationReferenceId = "browser-resource-1",
        string destination = "https://example.com",
        int timeoutMilliseconds = 5_000) => new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid(),
        applicationReferenceId,
        destination,
        BrowserWindowLaunchMode.NewWindow,
        timeoutMilliseconds);
}
