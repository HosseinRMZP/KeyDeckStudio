using KeyDeckStudio.Contracts;

namespace KeyDeckStudio.App.ViewModels;

internal sealed class DeviceViewModel(DeviceDto device)
{
    public string Id { get; } = device.Id;

    public string DisplayText { get; } = device.DisplayName;

    public string Detail { get; } =
        $"VID {device.VendorId:X4} · PID {device.ProductId:X4} · {device.KeyboardType} · ID {ShortId(device.Id)}";

    private static string ShortId(string value) => value.Length <= 16 ? value : value[..16] + "…";
}
