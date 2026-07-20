using KeyDeckStudio.Contracts;

namespace KeyDeckStudio.App.ViewModels;

internal sealed record UnmappedKeyViewModel(NormalizedKeyEventDto KeyEvent)
{
    public string DisplayText =>
        $"Scan 0x{KeyEvent.ScanCode:X2} · VK 0x{KeyEvent.VirtualKey:X2} · " +
        (KeyEvent.IsExtended ? "Extended" : "Standard");
}
