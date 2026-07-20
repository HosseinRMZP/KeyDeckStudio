using KeyDeckStudio.Core.Actions;

namespace KeyDeckStudio.Core.Tests;

public sealed class ApprovedExecutablePolicyTests
{
    [Fact]
    public void LocalExecutablePathIsNormalized()
    {
        var candidate = Path.Combine(AppContext.BaseDirectory, "Apps", "Example.exe");

        var accepted = ApprovedExecutablePolicy.TryNormalize(candidate, out var normalized);

        Assert.True(accepted);
        Assert.Equal(Path.GetFullPath(candidate), normalized);
    }

    [Theory]
    [InlineData("relative.exe")]
    [InlineData(@"\\server\share\remote.exe")]
    [InlineData(@"C:\Windows\System32\cmd.exe")]
    [InlineData(@"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe")]
    [InlineData(@"C:\Apps\document.txt")]
    public void UnsafeExecutablePathIsRejected(string candidate)
    {
        Assert.False(ApprovedExecutablePolicy.TryNormalize(candidate, out _));
    }
}
