using KeyDeckStudio.Application.Input;
using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Application.Tests;

public sealed class BoundedKeyEventBufferTests
{
    [Fact]
    public async Task FullBufferRejectsEnqueueWithoutBlocking()
    {
        var queue = new BoundedKeyEventBuffer(capacity: 1);
        var first = CreateEvent(0x4F);
        var second = CreateEvent(0x50);

        Assert.True(queue.TryEnqueue(first));
        Assert.False(queue.TryEnqueue(second));
        Assert.Equal(first, await queue.DequeueAsync(TestContext.Current.CancellationToken));
    }

    private static NormalizedKeyEvent CreateEvent(ushort scanCode) =>
        new(
            "keyboard-a",
            scanCode,
            VirtualKey: 0x61,
            IsExtended: false,
            KeyTransition.Down,
            KeyModifiers.None,
            IsRepeat: false,
            DateTimeOffset.UtcNow);
}
