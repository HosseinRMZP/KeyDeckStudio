namespace KeyDeckStudio.Contracts;

/// <summary>
/// Carries a keyboard description safe for the local UI.
/// </summary>
/// <param name="Id">Stable local device identifier.</param>
/// <param name="DisplayName">Human-readable device name.</param>
/// <param name="VendorId">USB vendor identifier, or zero when unavailable.</param>
/// <param name="ProductId">USB product identifier, or zero when unavailable.</param>
/// <param name="SerialNumber">Serial number when available.</param>
/// <param name="KeyboardType">Keyboard type reported by Windows.</param>
/// <param name="LastSeen">Most recent observation time.</param>
/// <param name="IsConnected">Whether the device is currently connected.</param>
public sealed record DeviceDto(
    string Id,
    string DisplayName,
    ushort VendorId,
    ushort ProductId,
    string? SerialNumber,
    string KeyboardType,
    DateTimeOffset LastSeen,
    bool IsConnected);

/// <summary>
/// Carries one persisted Phase 1 binding.
/// </summary>
/// <param name="Id">Persistent binding identifier.</param>
/// <param name="DeviceId">Stable identifier of the required keyboard.</param>
/// <param name="Trigger">Exact captured key trigger.</param>
/// <param name="ActionKind">Known Phase 1 action kind.</param>
/// <param name="IsEnabled">Whether the binding may execute.</param>
/// <param name="AllowRepeat">Whether repeat events may execute the action.</param>
public sealed record BindingDto(
    Guid Id,
    string DeviceId,
    KeyTriggerDto Trigger,
    BindingActionKindDto ActionKind,
    bool IsEnabled,
    bool AllowRepeat);

/// <summary>
/// Carries a safe action result for diagnostics.
/// </summary>
/// <param name="Status">Terminal action status.</param>
/// <param name="Message">Human-readable summary containing no secrets.</param>
/// <param name="ErrorCode">Optional stable error code.</param>
public sealed record ActionResultDto(
    ActionExecutionStatusDto Status,
    string Message,
    string? ErrorCode);

/// <summary>
/// Carries current Agent diagnostics without raw keystroke history or secrets.
/// </summary>
/// <param name="AgentProcessId">Operating-system process identifier for diagnostics and test ownership.</param>
/// <param name="InputRegistered">Whether Windows input registration is active.</param>
/// <param name="QueueLength">Current bounded input queue length.</param>
/// <param name="DroppedInputEvents">Aggregate events rejected by the full bounded queue.</param>
/// <param name="LastKeyEvent">Most recently observed event only.</param>
/// <param name="LastActionResult">Most recent safe action result.</param>
/// <param name="RecentError">Most recent safe error summary.</param>
public sealed record DiagnosticDto(
    int AgentProcessId,
    bool InputRegistered,
    int QueueLength,
    long DroppedInputEvents,
    NormalizedKeyEventDto? LastKeyEvent,
    ActionResultDto? LastActionResult,
    string? RecentError);

/// <summary>
/// Carries a consistent snapshot of Phase 1 Agent state.
/// </summary>
/// <param name="Mode">Current global operating mode.</param>
/// <param name="SelectedDeviceId">Currently selected stable device identifier.</param>
/// <param name="IsCaptureActive">Whether the Agent is waiting for one captured key.</param>
/// <param name="CapturedKey">Most recently completed capture.</param>
/// <param name="Devices">Bounded connected-device collection.</param>
/// <param name="Bindings">Bounded persisted-binding collection.</param>
/// <param name="Diagnostics">Current safe diagnostics.</param>
public sealed record AgentSnapshotDto(
    GlobalOperatingModeDto Mode,
    string? SelectedDeviceId,
    bool IsCaptureActive,
    NormalizedKeyEventDto? CapturedKey,
    IReadOnlyList<DeviceDto> Devices,
    IReadOnlyList<BindingDto> Bindings,
    DiagnosticDto Diagnostics);
