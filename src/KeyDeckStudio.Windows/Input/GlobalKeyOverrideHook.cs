using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading.Channels;

namespace KeyDeckStudio.Windows.Input;

/// <summary>
/// Suppresses configured physical scan codes globally in the current user
/// session. It cannot distinguish which keyboard produced a matching key.
/// </summary>
[SupportedOSPlatform("windows10.0.22000")]
public sealed class GlobalKeyOverrideHook : IGlobalKeyOverrideHook
{
    private const int WhKeyboardLl = 13;
    private const uint WmQuit = 0x0012;
    private const uint LlkhfExtended = 0x01;
    private const uint LlkhfInjected = 0x10;
    private const uint LlkhfLowerIlInjected = 0x02;
    private const uint LlkhfUp = 0x80;
    private const uint VirtualKeyF12 = 0x7B;

    private readonly HookProcedure hookProcedure;
    private readonly ManualResetEventSlim started = new(false);
    private readonly Channel<GlobalKeyOverrideEvent> events;
    private readonly HashSet<GlobalKeyOverrideKey> pressedKeys = [];
    private HashSet<GlobalKeyOverrideKey> blockedKeys = [];
    private Thread? hookThread;
    private nint hookHandle;
    private uint hookThreadId;
    private int enabledState;
    private int available;
    private int disposed;
    private long droppedEventCount;

    /// <summary>Initializes the hook in its disabled fail-open state.</summary>
    public GlobalKeyOverrideHook()
    {
        hookProcedure = HookCallback;
        events = Channel.CreateBounded<GlobalKeyOverrideEvent>(
            new BoundedChannelOptions(64)
            {
                AllowSynchronousContinuations = false,
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = true,
            });
    }

    /// <inheritdoc />
    public bool IsAvailable => Volatile.Read(ref available) != 0;

    /// <inheritdoc />
    public ChannelReader<GlobalKeyOverrideEvent> Events => events.Reader;

    /// <inheritdoc />
    public long DroppedEventCount => Interlocked.Read(ref droppedEventCount);

    /// <inheritdoc />
    public void Start()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        if (hookThread is not null)
        {
            return;
        }

        hookThread = new Thread(RunMessageLoop)
        {
            IsBackground = true,
            Name = "KeyDeck global key override",
        };
        hookThread.Start();
        if (!started.Wait(TimeSpan.FromSeconds(2)))
        {
            throw new Win32Exception("The global keyboard hook did not start in time.");
        }
    }

    /// <inheritdoc />
    public void Configure(bool enabled, IEnumerable<GlobalKeyOverrideKey> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        var replacement = keys
            .Where(key => key.ScanCode != 0)
            .ToHashSet();
        Volatile.Write(ref blockedKeys, replacement);
        Volatile.Write(ref enabledState, enabled && IsAvailable ? 1 : 0);
    }

    /// <summary>Returns whether one decoded hook event must be suppressed.</summary>
    internal bool ShouldBlock(uint virtualKey, uint scanCode, uint flags)
    {
        return ShouldBlock(
            Volatile.Read(ref enabledState) != 0,
            Volatile.Read(ref blockedKeys),
            virtualKey,
            scanCode,
            flags);
    }

    /// <summary>Returns whether one decoded hook event matches the suppression policy.</summary>
    internal static bool ShouldBlock(
        bool enabled,
        IReadOnlySet<GlobalKeyOverrideKey> keys,
        uint virtualKey,
        uint scanCode,
        uint flags)
    {
        if (!enabled ||
            virtualKey == VirtualKeyF12 ||
            (flags & (LlkhfInjected | LlkhfLowerIlInjected)) != 0 ||
            scanCode is 0 or > ushort.MaxValue)
        {
            return false;
        }

        var key = new GlobalKeyOverrideKey(
            (ushort)scanCode,
            (flags & LlkhfExtended) != 0);
        return keys.Contains(key);
    }

    /// <summary>Queues one already-decoded suppressed transition without blocking.</summary>
    internal bool TryQueue(GlobalKeyOverrideEvent keyEvent)
    {
        if (events.Writer.TryWrite(keyEvent))
        {
            return true;
        }

        Interlocked.Increment(ref droppedEventCount);
        return false;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
        {
            return;
        }

        Volatile.Write(ref enabledState, 0);
        Volatile.Write(ref blockedKeys, []);
        events.Writer.TryComplete();
        var threadId = Volatile.Read(ref hookThreadId);
        if (threadId != 0)
        {
            _ = PostThreadMessage(threadId, WmQuit, 0, 0);
        }

        _ = hookThread?.Join(TimeSpan.FromSeconds(2));
        started.Dispose();
    }

    private void RunMessageLoop()
    {
        hookThreadId = GetCurrentThreadId();
        hookHandle = SetWindowsHookEx(WhKeyboardLl, hookProcedure, GetModuleHandle(null), 0);
        Volatile.Write(ref available, hookHandle != 0 ? 1 : 0);
        started.Set();
        if (hookHandle == 0)
        {
            return;
        }

        while (GetMessage(out _, 0, 0, 0) > 0)
        {
        }

        Volatile.Write(ref enabledState, 0);
        Volatile.Write(ref available, 0);
        _ = UnhookWindowsHookEx(hookHandle);
        hookHandle = 0;
    }

    private nint HookCallback(int code, nuint message, nint data)
    {
        if (code >= 0)
        {
            var keyboard = Marshal.PtrToStructure<LowLevelKeyboardInput>(data);
            if (ShouldBlock(keyboard.VirtualKey, keyboard.ScanCode, keyboard.Flags))
            {
                var key = new GlobalKeyOverrideKey(
                    (ushort)keyboard.ScanCode,
                    (keyboard.Flags & LlkhfExtended) != 0);
                var isKeyUp = (keyboard.Flags & LlkhfUp) != 0;
                var isRepeat = false;
                if (isKeyUp)
                {
                    pressedKeys.Remove(key);
                }
                else
                {
                    isRepeat = !pressedKeys.Add(key);
                }

                TryQueue(new GlobalKeyOverrideEvent(
                    key.ScanCode,
                    (ushort)keyboard.VirtualKey,
                    key.IsExtended,
                    isKeyUp,
                    isRepeat));

                return 1;
            }
        }

        return CallNextHookEx(hookHandle, code, message, data);
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct LowLevelKeyboardInput
    {
        internal readonly uint VirtualKey;
        internal readonly uint ScanCode;
        internal readonly uint Flags;
        internal readonly uint Time;
        internal readonly nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMessage
    {
        internal nint Window;
        internal uint Message;
        internal nuint WParam;
        internal nint LParam;
        internal uint Time;
        internal int PointX;
        internal int PointY;
        internal uint Private;
    }

    private delegate nint HookProcedure(int code, nuint message, nint data);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetWindowsHookEx(
        int hookId,
        HookProcedure callback,
        nint module,
        uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(nint hook);

    [DllImport("user32.dll")]
    private static extern nint CallNextHookEx(nint hook, int code, nuint message, nint data);

    [DllImport("user32.dll", EntryPoint = "GetMessageW")]
    private static extern int GetMessage(out NativeMessage message, nint window, uint minimum, uint maximum);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostThreadMessage(uint threadId, uint message, nuint wParam, nint lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandle(string? moduleName);
}
