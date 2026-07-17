using KeyDeckStudio.Contracts;

namespace KeyDeckStudio.App.ViewModels;

internal sealed class BindingViewModel(BindingDto binding)
{
    public Guid Id { get; } = binding.Id;

    public string Name { get; } = "Numpad binding → Notepad";

    public string Detail { get; } =
        $"Scan 0x{binding.Trigger.ScanCode:X2} · VK 0x{binding.Trigger.VirtualKey:X2} · " +
        $"Extended {binding.Trigger.IsExtended} · repeat off";
}
