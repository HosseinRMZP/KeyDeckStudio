using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Core.Tests;

public sealed class KeyBindingTests
{
    [Fact]
    public void MatchingRequiresExactOrdinalDeviceIdentifier()
    {
        var binding = new KeyBinding(
            Guid.NewGuid(),
            "device-A",
            new KeyTrigger(0x4F, 0x61, false, KeyTransition.Down, KeyModifiers.None),
            LaunchApplicationAction.CreateNotepad());

        var keyEvent = new NormalizedKeyEvent(
            "device-a",
            0x4F,
            0x61,
            false,
            KeyTransition.Down,
            KeyModifiers.None,
            false,
            DateTimeOffset.UtcNow);

        Assert.False(binding.Matches(keyEvent));
    }

    [Fact]
    public void LaunchActionCopiesArgumentsAndKeepsThemSeparate()
    {
        var sourceArguments = new[] { "first", "value with spaces" };
        var action = new LaunchApplicationAction("example.exe", sourceArguments);

        sourceArguments[0] = "changed";

        Assert.Equal("first", action.Arguments[0]);
        Assert.Equal("value with spaces", action.Arguments[1]);
    }

    [Fact]
    public void TextBindingRequiresKeyUpAndCapturedVirtualKeyState()
    {
        var binding = new KeyBinding(
            Guid.NewGuid(),
            "device-numpad",
            new KeyTrigger(0x4B, 0x64, false, KeyTransition.Up, KeyModifiers.NumLock),
            new InsertTextAction("approved", eraseTriggerCharacter: true));
        var matchingEvent = new NormalizedKeyEvent(
            "device-numpad",
            0x4B,
            0x64,
            false,
            KeyTransition.Up,
            KeyModifiers.NumLock,
            IsRepeat: false,
            DateTimeOffset.UtcNow);

        Assert.True(binding.Matches(matchingEvent));
        Assert.False(binding.Matches(matchingEvent with { Transition = KeyTransition.Down }));
        Assert.False(binding.Matches(matchingEvent with { VirtualKey = 0x25, Modifiers = KeyModifiers.None }));
    }
}
