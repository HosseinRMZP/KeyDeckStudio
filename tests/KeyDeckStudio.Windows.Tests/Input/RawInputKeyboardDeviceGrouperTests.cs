using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Windows.Input;

namespace KeyDeckStudio.Windows.Tests.Input;

public sealed class RawInputKeyboardDeviceGrouperTests
{
    [Fact]
    public void InterfacesInSameContainerBecomeOnePhysicalKeyboard()
    {
        var containerId = Guid.NewGuid();
        var first = CreateInterface(11, "kbd_primary", containerId);
        var auxiliary = CreateInterface(12, "kbd_auxiliary", containerId);

        var grouped = RawInputKeyboardDeviceGrouper.Group([first, auxiliary]);

        var physical = Assert.Single(grouped.PhysicalDevices);
        Assert.Equal("kbd_primary", physical.Id);
        Assert.Equal(2, grouped.Interfaces.Count);
        Assert.All(grouped.Interfaces, item => Assert.Equal("kbd_primary", item.Device.Id));
    }

    [Fact]
    public void PreviouslySelectedInterfaceRemainsRepresentative()
    {
        var containerId = Guid.NewGuid();
        var first = CreateInterface(11, "kbd_first", containerId);
        var selected = CreateInterface(12, "kbd_selected", containerId);

        var grouped = RawInputKeyboardDeviceGrouper.Group(
            [first, selected],
            preferredDeviceId: "kbd_selected");

        Assert.Equal("kbd_selected", Assert.Single(grouped.PhysicalDevices).Id);
        Assert.All(grouped.Interfaces, item => Assert.Equal("kbd_selected", item.Device.Id));
    }

    [Fact]
    public void IdenticalModelsInDifferentContainersRemainSeparate()
    {
        var first = CreateInterface(11, "kbd_first", Guid.NewGuid());
        var second = CreateInterface(12, "kbd_second", Guid.NewGuid());

        var grouped = RawInputKeyboardDeviceGrouper.Group([first, second]);

        Assert.Equal(2, grouped.PhysicalDevices.Count);
        Assert.Equal(["kbd_first", "kbd_second"], grouped.PhysicalDevices.Select(device => device.Id));
    }

    [Fact]
    public void MissingContainerFailsClosedToPerInterfaceIdentity()
    {
        var first = CreateInterface(11, "kbd_first", null);
        var second = CreateInterface(12, "kbd_second", null);

        var grouped = RawInputKeyboardDeviceGrouper.Group([first, second]);

        Assert.Equal(2, grouped.PhysicalDevices.Count);
    }

    [Theory]
    [InlineData(@"\\?\ROOT#RDP_KBD#0000#{4D1E55B2-F16F-11CF-88CB-001111000030}")]
    [InlineData(@"\\?\ROOT#TERMINPUT#0000#{4D1E55B2-F16F-11CF-88CB-001111000030}")]
    public void KnownSoftwareKeyboardIsClassifiedAsAuxiliary(string path)
    {
        Assert.True(RawInputKeyboardEnumerator.IsAuxiliarySoftwareKeyboard(path));
    }

    [Fact]
    public void UsbKeyboardIsNotClassifiedAsAuxiliary()
    {
        Assert.False(RawInputKeyboardEnumerator.IsAuxiliarySoftwareKeyboard(
            @"\\?\HID#VID_2516&PID_017F&MI_00#7&1234&0&0000"));
    }

    [Fact]
    public void KeyboardInterfaceSharingMouseContainerIsAuxiliary()
    {
        var sharedContainer = Guid.NewGuid();

        Assert.True(RawInputKeyboardEnumerator.IsAuxiliaryKeyboard(
            sharedContainer,
            new HashSet<Guid> { sharedContainer },
            isKnownSoftwareKeyboard: false));
    }

    [Fact]
    public void KeyboardInterfaceWithoutMouseContainerRemainsVisible()
    {
        Assert.False(RawInputKeyboardEnumerator.IsAuxiliaryKeyboard(
            Guid.NewGuid(),
            new HashSet<Guid>(),
            isKnownSoftwareKeyboard: false));
    }

    [Fact]
    public void KnownSoftwareKeyboardIsAuxiliaryWithoutPhysicalContainer()
    {
        Assert.True(RawInputKeyboardEnumerator.IsAuxiliaryKeyboard(
            null,
            new HashSet<Guid>(),
            isKnownSoftwareKeyboard: true));
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("00000000-0000-0000-FFFF-FFFFFFFFFFFF")]
    public void GenericContainerIdentifierIsRejected(string value)
    {
        Assert.False(DeviceContainerIdResolver.IsUsableContainerId(Guid.Parse(value)));
    }

    [Fact]
    public void PhysicalContainerIdentifierIsAccepted()
    {
        Assert.True(DeviceContainerIdResolver.IsUsableContainerId(Guid.NewGuid()));
    }

    [Fact]
    public void RawInputInterfacePathConvertsToValidatedDeviceInstanceId()
    {
        var converted = DeviceContainerIdResolver.TryExtractDeviceInstanceId(
            @"\\?\HID#VID_2516&PID_017F&MI_00#8&1EBAA554&0&0000#{4D1E55B2-F16F-11CF-88CB-001111000030}",
            out var deviceInstanceId);

        Assert.True(converted);
        Assert.Equal(
            @"HID\VID_2516&PID_017F&MI_00\8&1EBAA554&0&0000",
            deviceInstanceId);
    }

    [Theory]
    [InlineData(@"HID#VID_2516&PID_017F#INSTANCE")]
    [InlineData(@"\\?\HID#VID_2516&PID_017F")]
    [InlineData("")]
    public void InvalidRawInputPathDoesNotProduceDeviceInstanceId(string path)
    {
        Assert.False(DeviceContainerIdResolver.TryExtractDeviceInstanceId(path, out _));
    }

    private static RawInputKeyboardDevice CreateInterface(nint handle, string id, Guid? containerId)
    {
        var device = new KeyboardDevice(
            id,
            $@"\\?\HID#VID_2516&PID_017F#{id}",
            "Keyboard VID_2516 PID_017F",
            0x2516,
            0x017f,
            null,
            "Windows keyboard type 81, subtype 0",
            DateTimeOffset.UtcNow,
            isConnected: true);
        return new RawInputKeyboardDevice(handle, device, containerId);
    }
}
