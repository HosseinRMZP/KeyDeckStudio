using KeyDeckStudio.Windows.Input;

namespace KeyDeckStudio.Windows.Tests.Input;

public sealed class KeyboardDeviceFingerprintTests
{
    [Fact]
    public void CreateNormalizesPathAndIdentityCasing()
    {
        const string windowsPath = @"\\?\HID#VID_046D&PID_C31C&MI_00#A1B2C3#{4D1E55B2-F16F-11CF-88CB-001111000030}";
        const string alternateCasing = "//?/hid#vid_046d&pid_c31c&mi_00#a1b2c3#{4d1e55b2-f16f-11cf-88cb-001111000030}";

        var first = KeyboardDeviceFingerprint.Create(windowsPath, 0x046d, 0xc31c, "a1b2c3");
        var second = KeyboardDeviceFingerprint.Create(alternateCasing, 0x046d, 0xc31c, "A1B2C3");

        Assert.Equal(first, second);
        Assert.StartsWith("kbd_", first, StringComparison.Ordinal);
        Assert.Equal(68, first.Length);
    }

    [Fact]
    public void CreateIsIndependentOfRuntimeRawInputHandle()
    {
        const string path = @"\\?\HID#VID_1209&PID_0001#SERIAL-42#{4D1E55B2-F16F-11CF-88CB-001111000030}";
        var packetBeforeReconnect = new RawKeyboardPacket((nint)101, 0x4f, 0, 0, 0x61, 0x0100, 0);
        var packetAfterReconnect = packetBeforeReconnect with { DeviceHandle = (nint)909 };

        var beforeReconnect = KeyboardDeviceFingerprint.Create(path, 0x1209, 0x0001, "SERIAL-42");
        var afterReconnect = KeyboardDeviceFingerprint.Create(path, 0x1209, 0x0001, "SERIAL-42");

        Assert.NotEqual(packetBeforeReconnect.DeviceHandle, packetAfterReconnect.DeviceHandle);
        Assert.Equal(beforeReconnect, afterReconnect);
    }

    [Fact]
    public void CreateDifferentSerialsProduceDifferentFingerprints()
    {
        const string path = @"\\?\HID#VID_1209&PID_0001#INSTANCE#{4D1E55B2-F16F-11CF-88CB-001111000030}";

        var first = KeyboardDeviceFingerprint.Create(path, 0x1209, 0x0001, "SERIAL-A");
        var second = KeyboardDeviceFingerprint.Create(path, 0x1209, 0x0001, "SERIAL-B");

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void CreateWithSerialSurvivesInterfacePathChange()
    {
        const string firstPath = @"\\?\HID#VID_1209&PID_0001#SERIAL-42&PORT-A#{4D1E55B2-F16F-11CF-88CB-001111000030}";
        const string secondPath = @"\\?\HID#VID_1209&PID_0001#SERIAL-42&PORT-B#{4D1E55B2-F16F-11CF-88CB-001111000030}";

        var first = KeyboardDeviceFingerprint.Create(firstPath, 0x1209, 0x0001, "SERIAL-42");
        var second = KeyboardDeviceFingerprint.Create(secondPath, 0x1209, 0x0001, "SERIAL-42");

        Assert.Equal(first, second);
    }

    [Fact]
    public void CreateWithoutSerialUsesInterfacePathFallback()
    {
        const string firstPath = @"\\?\HID#VID_1209&PID_0001#7&PORT-A&0&0000#{4D1E55B2-F16F-11CF-88CB-001111000030}";
        const string secondPath = @"\\?\HID#VID_1209&PID_0001#7&PORT-B&0&0000#{4D1E55B2-F16F-11CF-88CB-001111000030}";

        var first = KeyboardDeviceFingerprint.Create(firstPath, 0x1209, 0x0001);
        var second = KeyboardDeviceFingerprint.Create(secondPath, 0x1209, 0x0001);

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void TryExtractVendorAndProductIdsParsesHidPath()
    {
        const string path = @"\\?\HID#VID_046D&PID_C31C&MI_00#7&1234&0&0000";

        var found = KeyboardDeviceFingerprint.TryExtractVendorAndProductIds(
            path,
            out var vendorId,
            out var productId);

        Assert.True(found);
        Assert.Equal((ushort)0x046d, vendorId);
        Assert.Equal((ushort)0xc31c, productId);
    }
}
