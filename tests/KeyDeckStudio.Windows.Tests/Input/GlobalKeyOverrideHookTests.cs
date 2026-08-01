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
}
