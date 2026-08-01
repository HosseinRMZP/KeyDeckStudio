namespace KeyDeckStudio.Windows.Input;

/// <summary>One scan-code identity blocked globally across all keyboards.</summary>
public readonly record struct GlobalKeyOverrideKey(ushort ScanCode, bool IsExtended);

/// <summary>Controls the fail-open, user-session global keyboard hook.</summary>
public interface IGlobalKeyOverrideHook : IDisposable
{
    /// <summary>Gets whether Windows accepted the hook registration.</summary>
    bool IsAvailable { get; }

    /// <summary>Starts the dedicated hook message loop.</summary>
    void Start();

    /// <summary>Atomically replaces the blocked-key snapshot.</summary>
    void Configure(bool enabled, IEnumerable<GlobalKeyOverrideKey> keys);
}
