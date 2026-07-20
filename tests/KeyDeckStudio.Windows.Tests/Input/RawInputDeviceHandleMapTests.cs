using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Windows.Input;

namespace KeyDeckStudio.Windows.Tests.Input;

public sealed class RawInputDeviceHandleMapTests
{
    [Fact]
    public void GroupedInterfaceHandlesRouteToRepresentativeDevice()
    {
        var map = new RawInputDeviceHandleMap();
        var version = map.CaptureVersion();
        var representative = Entry((nint)17, "kbd_physical").Device;

        Assert.True(map.TryReplace(
        [
            new RawInputKeyboardDevice((nint)17, representative, Guid.NewGuid()),
            new RawInputKeyboardDevice((nint)18, representative, Guid.NewGuid()),
        ], version));

        Assert.True(map.TryGetDeviceId((nint)17, out var first));
        Assert.True(map.TryGetDeviceId((nint)18, out var second));
        Assert.Equal("kbd_physical", first);
        Assert.Equal(first, second);
    }

    [Fact]
    public void MarkRemovedFailsClosedEvenWhenStaleRefreshStillContainsHandle()
    {
        var map = new RawInputDeviceHandleMap();
        var oldDevice = Entry((nint)17, "kbd_old");
        Assert.True(map.TryReplace([oldDevice], map.CaptureVersion()));

        Assert.True(map.MarkRemoved((nint)17, out var removedId));
        Assert.True(map.TryReplace([oldDevice], map.CaptureVersion()));

        Assert.Equal("kbd_old", removedId);
        Assert.False(map.TryGetDeviceId((nint)17, out _));
    }

    [Fact]
    public void MarkArrivedAllowsReusedHandleToResolveToNewFingerprint()
    {
        var map = new RawInputDeviceHandleMap();
        Assert.True(map.TryReplace([Entry((nint)17, "kbd_old")], map.CaptureVersion()));
        map.MarkRemoved((nint)17, out _);

        Assert.False(map.MarkArrived((nint)17, out _));
        Assert.True(map.TryReplace([Entry((nint)17, "kbd_new")], map.CaptureVersion()));

        Assert.True(map.TryGetDeviceId((nint)17, out var resolvedId));
        Assert.Equal("kbd_new", resolvedId);
    }

    [Fact]
    public void TryReplaceRejectsEnumerationCapturedBeforeHandleReuse()
    {
        var map = new RawInputDeviceHandleMap();
        Assert.True(map.TryReplace([Entry((nint)17, "kbd_old")], map.CaptureVersion()));
        var staleVersion = map.CaptureVersion();

        map.MarkRemoved((nint)17, out _);
        map.MarkArrived((nint)17, out _);
        var replaced = map.TryReplace([Entry((nint)17, "kbd_old")], staleVersion);

        Assert.False(replaced);
        Assert.False(map.TryGetDeviceId((nint)17, out _));
    }

    [Fact]
    public void MarkArrivedRemovesExistingAttributionWhenRemovalWasMissed()
    {
        var map = new RawInputDeviceHandleMap();
        Assert.True(map.TryReplace([Entry((nint)17, "kbd_old")], map.CaptureVersion()));

        var removed = map.MarkArrived((nint)17, out var previousDeviceId);

        Assert.True(removed);
        Assert.Equal("kbd_old", previousDeviceId);
        Assert.False(map.TryGetDeviceId((nint)17, out _));
    }

    private static RawInputKeyboardDevice Entry(nint handle, string id) =>
        new(
            handle,
            new KeyboardDevice(
                id,
                $@"\\?\HID#VID_1209&PID_0001#{id}",
                "Test keyboard",
                0x1209,
                0x0001,
                id,
                "Test",
                DateTimeOffset.UnixEpoch,
                isConnected: true));
}
