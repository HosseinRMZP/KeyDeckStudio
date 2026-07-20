using KeyDeckStudio.Core.Actions;

namespace KeyDeckStudio.Core.Tests;

public sealed class ApprovedAudioFilePolicyTests
{
    [Theory]
    [InlineData("voice.wav")]
    [InlineData("voice.mp3")]
    [InlineData("voice.wma")]
    public void SupportedLocalAudioPathIsAccepted(string fileName)
    {
        var candidate = Path.Combine(AppContext.BaseDirectory, "Audio", fileName);

        Assert.True(ApprovedAudioFilePolicy.TryNormalize(candidate, out var normalized));
        Assert.Equal(Path.GetFullPath(candidate), normalized);
    }

    [Theory]
    [InlineData("relative.wav")]
    [InlineData(@"\\server\share\voice.wav")]
    [InlineData(@"C:\Audio\script.ps1")]
    public void UnsafeAudioPathIsRejected(string candidate)
    {
        Assert.False(ApprovedAudioFilePolicy.TryNormalize(candidate, out _));
    }
}
