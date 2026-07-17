using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Core.Tests;

public sealed class KeyTriggerTests
{
    private static readonly DateTimeOffset Timestamp = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NumpadOneDoesNotMatchNavigationEnd()
    {
        var numpadOne = new KeyTrigger(
            ScanCode: 0x4F,
            VirtualKey: 0x61,
            IsExtended: false,
            KeyTransition.Down,
            KeyModifiers.NumLock);

        var navigationEnd = new NormalizedKeyEvent(
            "keyboard-a",
            ScanCode: 0x4F,
            VirtualKey: 0x23,
            IsExtended: true,
            KeyTransition.Down,
            KeyModifiers.NumLock,
            IsRepeat: false,
            Timestamp);

        Assert.False(numpadOne.Matches(navigationEnd));
    }

    [Fact]
    public void MatchingRequiresExtendedFlagEvenWhenCodesAreEqual()
    {
        var trigger = new KeyTrigger(
            ScanCode: 0x1C,
            VirtualKey: 0x0D,
            IsExtended: false,
            KeyTransition.Down,
            KeyModifiers.None);

        var numpadEnter = new NormalizedKeyEvent(
            "keyboard-a",
            ScanCode: 0x1C,
            VirtualKey: 0x0D,
            IsExtended: true,
            KeyTransition.Down,
            KeyModifiers.None,
            IsRepeat: false,
            Timestamp);

        Assert.False(trigger.Matches(numpadEnter));
    }

    [Fact]
    public void MatchingRequiresExactModifierState()
    {
        var trigger = new KeyTrigger(0x4F, 0x61, false, KeyTransition.Down, KeyModifiers.None);
        var withControl = new NormalizedKeyEvent(
            "keyboard-a",
            0x4F,
            0x61,
            false,
            KeyTransition.Down,
            KeyModifiers.Control,
            false,
            Timestamp);

        Assert.False(trigger.Matches(withControl));
    }
}
