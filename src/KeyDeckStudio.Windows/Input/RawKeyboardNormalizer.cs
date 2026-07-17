using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Windows.Input;

/// <summary>
/// Converts recordable Raw Input packets into device-aware normalized key events.
/// The class keeps only currently pressed keys and modifier state; it does not retain
/// key history or typed text.
/// </summary>
public sealed class RawKeyboardNormalizer
{
    internal const int MaximumPressedKeysPerDevice = 512;
    internal const int MaximumTrackedDevices = 256;

    private const ushort VirtualKeyControl = 0x11;
    private const ushort VirtualKeyLeftControl = 0xa2;
    private const ushort VirtualKeyLeftMenu = 0xa4;
    private const ushort VirtualKeyLeftShift = 0xa0;
    private const ushort VirtualKeyLeftWindows = 0x5b;
    private const ushort VirtualKeyMenu = 0x12;
    private const ushort VirtualKeyOverrun = 0xff;
    private const ushort VirtualKeyRightControl = 0xa3;
    private const ushort VirtualKeyRightMenu = 0xa5;
    private const ushort VirtualKeyRightShift = 0xa1;
    private const ushort VirtualKeyRightWindows = 0x5c;
    private const ushort VirtualKeyShift = 0x10;
    private const uint WmKeyUp = 0x0101;
    private const uint WmSystemKeyUp = 0x0105;

    private readonly Dictionary<string, DeviceState> _deviceStates = new(StringComparer.Ordinal);

    /// <summary>Attempts to normalize a packet captured from a known keyboard.</summary>
    /// <param name="packet">A packet produced by Raw Input or loaded from a test vector.</param>
    /// <param name="deviceId">The stable device fingerprint, never a runtime handle.</param>
    /// <param name="timestamp">The capture timestamp.</param>
    /// <param name="numLockEnabled">The current Num Lock toggle state.</param>
    /// <param name="keyEvent">The normalized event when the packet is usable.</param>
    /// <returns><see langword="false"/> for non-key packets such as keyboard overrun markers.</returns>
    public bool TryNormalize(
        RawKeyboardPacket packet,
        string deviceId,
        DateTimeOffset timestamp,
        bool numLockEnabled,
        out NormalizedKeyEvent keyEvent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);

        if (packet.VirtualKey == VirtualKeyOverrun)
        {
            keyEvent = default;
            return false;
        }

        var extended = (packet.Flags & (RawKeyboardFlagSet.E0 | RawKeyboardFlagSet.E1)) != 0;
        var virtualKey = NormalizeVirtualKey(packet.VirtualKey, packet.MakeCode, extended);
        var transition = IsBreak(packet) ? KeyTransition.Up : KeyTransition.Down;
        var keyIdentity = new KeyIdentity(packet.MakeCode, virtualKey, extended);

        if (!_deviceStates.TryGetValue(deviceId, out var state))
        {
            if (_deviceStates.Count >= MaximumTrackedDevices)
            {
                _deviceStates.Clear();
            }

            state = new DeviceState();
            _deviceStates.Add(deviceId, state);
        }

        bool isRepeat;
        if (transition == KeyTransition.Down)
        {
            isRepeat = state.PressedKeys.Contains(keyIdentity);
            if (!isRepeat)
            {
                if (state.PressedKeys.Count >= MaximumPressedKeysPerDevice)
                {
                    // Fail closed on malformed down-only streams: discard all transient
                    // state before accepting the current key. The callback stays bounded.
                    state.Clear();
                }

                state.PressedKeys.Add(keyIdentity);
                state.AddModifier(virtualKey);
            }
        }
        else
        {
            if (state.PressedKeys.Remove(keyIdentity))
            {
                state.RemoveModifier(virtualKey);
            }

            isRepeat = false;
        }

        var modifiers = numLockEnabled
            ? state.Modifiers | KeyModifiers.NumLock
            : state.Modifiers;

        keyEvent = new NormalizedKeyEvent(
            deviceId,
            packet.MakeCode,
            virtualKey,
            extended,
            transition,
            modifiers,
            isRepeat,
            timestamp);
        return true;
    }

    /// <summary>Clears transient pressed-key state after a device is removed.</summary>
    public void ResetDevice(string deviceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        _deviceStates.Remove(deviceId);
    }

    /// <summary>Clears all transient pressed-key and modifier state.</summary>
    public void Reset() => _deviceStates.Clear();

    private static bool IsBreak(RawKeyboardPacket packet) =>
        (packet.Flags & RawKeyboardFlagSet.Break) != 0
        || packet.Message is WmKeyUp or WmSystemKeyUp;

    private static ushort NormalizeVirtualKey(ushort virtualKey, ushort makeCode, bool extended) =>
        virtualKey switch
        {
            VirtualKeyShift => makeCode == 0x36 ? VirtualKeyRightShift : VirtualKeyLeftShift,
            VirtualKeyControl => extended ? VirtualKeyRightControl : VirtualKeyLeftControl,
            VirtualKeyMenu => extended ? VirtualKeyRightMenu : VirtualKeyLeftMenu,
            _ => virtualKey,
        };

    private readonly record struct KeyIdentity(ushort ScanCode, ushort VirtualKey, bool IsExtended);

    private sealed class DeviceState
    {
        private int _altCount;
        private int _controlCount;
        private int _shiftCount;
        private int _windowsCount;

        internal HashSet<KeyIdentity> PressedKeys { get; } = [];

        internal KeyModifiers Modifiers { get; private set; }

        internal void AddModifier(ushort virtualKey)
        {
            switch (GetModifier(virtualKey))
            {
                case KeyModifiers.Shift:
                    _shiftCount++;
                    Modifiers |= KeyModifiers.Shift;
                    break;
                case KeyModifiers.Control:
                    _controlCount++;
                    Modifiers |= KeyModifiers.Control;
                    break;
                case KeyModifiers.Alt:
                    _altCount++;
                    Modifiers |= KeyModifiers.Alt;
                    break;
                case KeyModifiers.Windows:
                    _windowsCount++;
                    Modifiers |= KeyModifiers.Windows;
                    break;
            }
        }

        internal void RemoveModifier(ushort virtualKey)
        {
            switch (GetModifier(virtualKey))
            {
                case KeyModifiers.Shift:
                    _shiftCount = Math.Max(0, _shiftCount - 1);
                    if (_shiftCount == 0)
                    {
                        Modifiers &= ~KeyModifiers.Shift;
                    }

                    break;
                case KeyModifiers.Control:
                    _controlCount = Math.Max(0, _controlCount - 1);
                    if (_controlCount == 0)
                    {
                        Modifiers &= ~KeyModifiers.Control;
                    }

                    break;
                case KeyModifiers.Alt:
                    _altCount = Math.Max(0, _altCount - 1);
                    if (_altCount == 0)
                    {
                        Modifiers &= ~KeyModifiers.Alt;
                    }

                    break;
                case KeyModifiers.Windows:
                    _windowsCount = Math.Max(0, _windowsCount - 1);
                    if (_windowsCount == 0)
                    {
                        Modifiers &= ~KeyModifiers.Windows;
                    }

                    break;
            }
        }

        internal void Clear()
        {
            PressedKeys.Clear();
            Modifiers = KeyModifiers.None;
            _altCount = 0;
            _controlCount = 0;
            _shiftCount = 0;
            _windowsCount = 0;
        }

        private static KeyModifiers GetModifier(ushort virtualKey) =>
            virtualKey switch
            {
                VirtualKeyLeftShift or VirtualKeyRightShift => KeyModifiers.Shift,
                VirtualKeyLeftControl or VirtualKeyRightControl => KeyModifiers.Control,
                VirtualKeyLeftMenu or VirtualKeyRightMenu => KeyModifiers.Alt,
                VirtualKeyLeftWindows or VirtualKeyRightWindows => KeyModifiers.Windows,
                _ => KeyModifiers.None,
            };
    }
}
