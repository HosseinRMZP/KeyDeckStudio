using KeyDeckStudio.Core.Actions;

namespace KeyDeckStudio.Core.Tests;

public sealed class ApprovedVideoFilePolicyTests
{
    [Theory]
    [InlineData("clip.mp4")]
    [InlineData("clip.WEBM")]
    public void SupportedAbsoluteLocalVideoPathIsNormalized(string name)
    {
        var candidate = Path.Combine(AppContext.BaseDirectory, name);

        Assert.True(ApprovedVideoFilePolicy.TryNormalize(candidate, out var normalized));
        Assert.Equal(Path.GetFullPath(candidate), normalized);
    }

    [Theory]
    [InlineData("")]
    [InlineData("relative.mp4")]
    [InlineData(@"\\server\share\clip.mp4")]
    [InlineData(@"C:\media\clip.mkv")]
    [InlineData("https://example.com/clip.mp4")]
    public void UnsafeOrUnsupportedVideoPathIsRejected(string candidate)
    {
        Assert.False(ApprovedVideoFilePolicy.TryNormalize(candidate, out _));
    }
}
