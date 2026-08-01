using System.Threading.Channels;

namespace KeyDeckStudio.Windows.Input;

/// <summary>One scan-code identity blocked globally across all keyboards.</summary>
public readonly record struct GlobalKeyOverrideKey(ushort ScanCode, bool IsExtended);

/// <summary>One suppressed physical key transition queued outside the hook callback.</summary>
public readonly record struct GlobalKeyOverrideEvent(
    ushort ScanCode,
    ushort VirtualKey,
    bool IsExtended,
    bool IsKeyUp,
    bool IsRepeat);

/// <summary>Controls the fail-open, user-session global keyboard hook.</summary>
public interface IGlobalKeyOverrideHook : IDisposable
{
    /// <summary>Gets whether Windows accepted the hook registration.</summary>
    bool IsAvailable { get; }

    /// <summary>Gets the bounded stream of suppressed physical key transitions.</summary>
    ChannelReader<GlobalKeyOverrideEvent> Events { get; }

    /// <summary>Gets the number of suppressed transitions dropped by the bounded queue.</summary>
    long DroppedEventCount { get; }

    /// <summary>Starts the dedicated hook message loop.</summary>
    void Start();

    /// <summary>Atomically replaces the blocked-key snapshot.</summary>
    void Configure(bool enabled, IEnumerable<GlobalKeyOverrideKey> keys);
}
