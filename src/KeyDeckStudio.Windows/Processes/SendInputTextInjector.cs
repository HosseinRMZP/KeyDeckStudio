using System.Runtime.InteropServices;

namespace KeyDeckStudio.Windows.Processes;

internal sealed class SendInputTextInjector : ITextInjector
{
    private const int KeyboardIdleAttempts = 100;
    private const int KeyboardIdlePollMilliseconds = 5;
    private const int KeyboardSettleMilliseconds = 25;
    private const int CharacterSettleMilliseconds = 1;
    private const uint InputKeyboard = 1;
    private const uint KeyEventKeyUp = 0x0002;
    private const uint KeyEventUnicode = 0x0004;
    private const ushort VirtualKeyBackspace = 0x08;

    public bool Insert(string text, bool erasePreviousCharacter)
    {
        if (!WaitForKeyboardIdle())
        {
            return false;
        }

        // Raw Input and the foreground legacy message are delivered to different
        // threads. Give the foreground queue a bounded moment to finish the trigger.
        Thread.Sleep(KeyboardSettleMilliseconds);

        if (erasePreviousCharacter)
        {
            NativeInput[] backspaceInputs =
            [
                CreateVirtualKeyInput(VirtualKeyBackspace, flags: 0),
                CreateVirtualKeyInput(VirtualKeyBackspace, KeyEventKeyUp),
            ];
            if (!SendKeyboardInputs(backspaceInputs))
            {
                return false;
            }

            Thread.Sleep(KeyboardSettleMilliseconds);
        }

        foreach (var character in text)
        {
            NativeInput[] characterInputs =
            [
                CreateUnicodeInput(character, KeyEventUnicode),
                CreateUnicodeInput(character, KeyEventUnicode | KeyEventKeyUp),
            ];
            if (!SendKeyboardInputs(characterInputs))
            {
                return false;
            }

            Thread.Sleep(CharacterSettleMilliseconds);
        }

        return true;
    }

    private static bool WaitForKeyboardIdle()
    {
        for (var attempt = 0; attempt < KeyboardIdleAttempts; attempt++)
        {
            var anyKeyPressed = false;
            for (var virtualKey = 1; virtualKey <= 0xFE; virtualKey++)
            {
                if ((GetAsyncKeyState(virtualKey) & 0x8000) != 0)
                {
                    anyKeyPressed = true;
                    break;
                }
            }

            if (!anyKeyPressed)
            {
                return true;
            }

            Thread.Sleep(KeyboardIdlePollMilliseconds);
        }

        return false;
    }

    private static bool SendKeyboardInputs(NativeInput[] inputs) =>
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeInput>()) == inputs.Length;

    private static NativeInput CreateUnicodeInput(char character, uint flags) => new()
    {
        Type = InputKeyboard,
        Data = new NativeInputUnion
        {
            Keyboard = new NativeKeyboardInput { Scan = character, Flags = flags },
        },
    };

    private static NativeInput CreateVirtualKeyInput(ushort virtualKey, uint flags) => new()
    {
        Type = InputKeyboard,
        Data = new NativeInputUnion
        {
            Keyboard = new NativeKeyboardInput { VirtualKey = virtualKey, Flags = flags },
        },
    };

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint inputCount, NativeInput[] inputs, int inputSize);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeInput
    {
        internal uint Type;
        internal NativeInputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct NativeInputUnion
    {
        [FieldOffset(0)] internal NativeKeyboardInput Keyboard;
        [FieldOffset(0)] private NativeMouseInput mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeKeyboardInput
    {
        internal ushort VirtualKey;
        internal ushort Scan;
        internal uint Flags;
        internal uint Time;
        internal nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMouseInput
    {
        private int dx;
        private int dy;
        private uint mouseData;
        private uint flags;
        private uint time;
        private nuint extraInfo;
    }
}
