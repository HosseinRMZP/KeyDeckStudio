using KeyDeckStudio.App.Mvvm;
using KeyDeckStudio.Contracts;
using System.Globalization;

namespace KeyDeckStudio.App.ViewModels;

internal sealed class DeviceViewModel : ObservableObject
{
    private string baseDisplayText;
    private string baseDetail;
    private string displayText;
    private string detail;
    private string? nickname;
    private string layoutId;
    private string layoutDisplayText;

    public DeviceViewModel(DeviceDto device)
    {
        Id = device.Id;
        baseDisplayText = string.Empty;
        baseDetail = string.Empty;
        displayText = string.Empty;
        detail = string.Empty;
        layoutId = device.LayoutId;
        layoutDisplayText = device.LayoutId;
        Update(device);
    }

    public string Id { get; }

    public string DisplayText { get => displayText; private set => SetProperty(ref displayText, value); }

    public string Detail { get => detail; private set => SetProperty(ref detail, value); }

    public string? Nickname
    {
        get => nickname;
        set
        {
            if (SetProperty(ref nickname, value))
            {
                OnPropertyChanged(nameof(NicknameText));
            }
        }
    }

    public string NicknameText => string.IsNullOrWhiteSpace(Nickname) ? "—" : Nickname;

    public string LayoutId { get => layoutId; private set => SetProperty(ref layoutId, value); }

    public ushort VendorId { get; private set; }

    public ushort ProductId { get; private set; }

    public bool IsAuxiliary { get; private set; }

    public string DeviceName { get; private set; } = string.Empty;

    public bool IsConnected { get; private set; }

    public string HardwareIdText { get; private set; } = string.Empty;

    public string LastSeenText { get; private set; } = string.Empty;

    public string LayoutDisplayText
    {
        get => layoutDisplayText;
        private set => SetProperty(ref layoutDisplayText, value);
    }

    public void Update(DeviceDto device)
    {
        Nickname = device.Nickname;
        VendorId = device.VendorId;
        ProductId = device.ProductId;
        IsAuxiliary = device.IsAuxiliary;
        DeviceName = device.DisplayName;
        IsConnected = device.IsConnected;
        HardwareIdText = $"VID {device.VendorId:X4} · PID {device.ProductId:X4}";
        LastSeenText = device.LastSeen.ToLocalTime().ToString(
            "yyyy-MM-dd  HH:mm:ss",
            CultureInfo.CurrentCulture);
        baseDisplayText = string.IsNullOrWhiteSpace(device.Nickname) ? device.DisplayName : device.Nickname;
        LayoutId = device.LayoutId;
        baseDetail = $"{device.DisplayName} · VID {device.VendorId:X4} · PID {device.ProductId:X4} · " +
            $"{device.KeyboardType} · {device.LayoutId} · ID {ShortId(device.Id)}" +
            (device.IsAuxiliary ? " · auxiliary interface" : string.Empty);
        OnPropertyChanged(nameof(DeviceName));
        OnPropertyChanged(nameof(IsConnected));
        OnPropertyChanged(nameof(IsAuxiliary));
        OnPropertyChanged(nameof(HardwareIdText));
        OnPropertyChanged(nameof(LastSeenText));
        OnPropertyChanged(nameof(NicknameText));
        SetMatchingEntryPosition(1, 1);
    }

    public void SetLayoutMetadata(string layoutName, int recognizedKeyCount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(layoutName);
        LayoutDisplayText = $"{layoutName} · {recognizedKeyCount} keys";
    }

    public void SetMatchingEntryPosition(int position, int total)
    {
        DisplayText = total > 1
            ? $"{baseDisplayText} · matching input {position}/{total}"
            : baseDisplayText;
        Detail = total > 1
            ? $"{baseDetail} · Windows reports {total} matching input interfaces"
            : baseDetail;
    }

    private static string ShortId(string value) => value.Length <= 16 ? value : value[..16] + "…";
}
