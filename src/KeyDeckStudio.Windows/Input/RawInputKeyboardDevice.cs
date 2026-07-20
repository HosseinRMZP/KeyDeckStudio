using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Windows.Input;

internal sealed record RawInputKeyboardDevice(
    nint RuntimeHandle,
    KeyboardDevice Device,
    Guid? ContainerId = null);
