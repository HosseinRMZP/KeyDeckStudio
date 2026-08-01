using KeyDeckStudio.Windows.Input;

namespace KeyDeckStudio.Windows.Tests.Input;

public sealed class GlobalKeyOverrideHookTests
{
    private static readonly IReadOnlySet<GlobalKeyOverrideKey> Keys =
        new HashSet<GlobalKeyOverrideKey> { new(0x4f, IsExtended: false) };

    [Fact]
    public void MatchingPhysicalKeyIsBlocked()
    {
        Assert.True(GlobalKeyOverrideHook.ShouldBlock(true, Keys, 0x61, 0x4f, 0));
    }

    [Theory]
    [InlineData(false, 0x61u, 0x4fu, 0u)]
    [InlineData(true, 0x7bu, 0x58u, 0u)]
    [InlineData(true, 0x61u, 0x4fu, 0x01u)]
    [InlineData(true, 0x61u, 0x4fu, 0x10u)]
    [InlineData(true, 0x61u, 0x4fu, 0x02u)]
    [InlineData(true, 0x61u, 0u, 0u)]
    public void UnsafeOrNonMatchingEventsRemainAvailable(
        bool enabled,
        uint virtualKey,
        uint scanCode,
        uint flags)
    {
        Assert.False(GlobalKeyOverrideHook.ShouldBlock(enabled, Keys, virtualKey, scanCode, flags));
    }

    [Fact]
    public void SuppressedEventQueueDropsNewestWithoutBlockingWhenFull()
    {
        using var hook = new GlobalKeyOverrideHook();
        var keyEvent = new GlobalKeyOverrideEvent(0x4f, 0x61, false, false, false);

        for (var index = 0; index < 64; index++)
        {
            Assert.True(hook.TryQueue(keyEvent));
        }

        Assert.False(hook.TryQueue(keyEvent));
        Assert.Equal(1, hook.DroppedEventCount);
    }
}
