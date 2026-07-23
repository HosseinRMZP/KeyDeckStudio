using KeyDeckStudio.Core.Actions;

namespace KeyDeckStudio.Core.Tests;

public sealed class WaitForMediaCompletionActionTests
{
    [Theory]
    [InlineData(100)]
    [InlineData(120_000)]
    public void BoundedTimeoutIsAccepted(int timeoutMilliseconds)
    {
        var action = new WaitForMediaCompletionAction(timeoutMilliseconds);

        Assert.Equal(timeoutMilliseconds, action.TimeoutMilliseconds);
    }

    [Theory]
    [InlineData(99)]
    [InlineData(120_001)]
    public void TimeoutOutsideBoundaryIsRejected(int timeoutMilliseconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WaitForMediaCompletionAction(timeoutMilliseconds));
    }
}
