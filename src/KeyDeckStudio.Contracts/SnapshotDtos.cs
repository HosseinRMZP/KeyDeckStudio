namespace KeyDeckStudio.Contracts;

/// <summary>
/// Carries a keyboard description safe for the local UI.
/// </summary>
/// <param name="Id">Stable local device identifier.</param>
/// <param name="DisplayName">Human-readable device name.</param>
/// <param name="Nickname">Optional user-assigned name.</param>
/// <param name="LayoutId">Selected versioned keyboard-layout identifier.</param>
/// <param name="VendorId">USB vendor identifier, or zero when unavailable.</param>
/// <param name="ProductId">USB product identifier, or zero when unavailable.</param>
/// <param name="SerialNumber">Serial number when available.</param>
/// <param name="KeyboardType">Keyboard type reported by Windows.</param>
/// <param name="LastSeen">Most recent observation time.</param>
/// <param name="IsConnected">Whether the device is currently connected.</param>
/// <param name="IsAuxiliary">Whether the keyboard-class input is auxiliary and may be hidden by default.</param>
public sealed record DeviceDto(
    string Id,
    string DisplayName,
    string? Nickname,
    string LayoutId,
    ushort VendorId,
    ushort ProductId,
    string? SerialNumber,
    string KeyboardType,
    DateTimeOffset LastSeen,
    bool IsConnected,
    bool IsAuxiliary = false);

/// <summary>Carries one reviewed leaf action inside a bounded sequence.</summary>
/// <param name="ActionKind">Supported non-sequence action kind.</param>
/// <param name="ExecutablePath">Approved executable path for an application step.</param>
/// <param name="AudioFilePath">Approved local audio path for an audio step.</param>
/// <param name="TextValue">Explicit bounded text for a text step.</param>
/// <param name="DelayMilliseconds">Bounded delay duration for a delay step.</param>
public sealed record SequenceActionDto(
    BindingActionKindDto ActionKind,
    string? ExecutablePath = null,
    string? AudioFilePath = null,
    string? TextValue = null,
    int? DelayMilliseconds = null);

/// <summary>
/// Carries one persisted Phase 1 binding.
/// </summary>
/// <param name="Id">Persistent binding identifier.</param>
/// <param name="DeviceId">Stable identifier of the required keyboard.</param>
/// <param name="Trigger">Exact captured key trigger.</param>
/// <param name="ActionKind">Known Phase 1 action kind.</param>
/// <param name="IsEnabled">Whether the binding may execute.</param>
/// <param name="AllowRepeat">Whether repeat events may execute the action.</param>
/// <param name="ExecutablePath">Absolute approved executable path for an application action.</param>
/// <param name="AudioFilePath">Absolute approved local audio file path for an audio action.</param>
/// <param name="TextValue">Bounded explicit text for a foreground or target-bound text action.</param>
/// <param name="SequenceActions">Bounded reviewed leaf actions for a sequence.</param>
/// <param name="WebsiteUrl">Normalized reviewed HTTPS address for a website action.</param>
/// <param name="MediaReferenceId">Opaque controlled local-media reference.</param>
/// <param name="MediaKind">Exact controlled local-media kind.</param>
public sealed record BindingDto(
    Guid Id,
    string DeviceId,
    KeyTriggerDto Trigger,
    BindingActionKindDto ActionKind,
    bool IsEnabled,
    bool AllowRepeat,
    string? ExecutablePath = null,
    string? AudioFilePath = null,
    string? TextValue = null,
    IReadOnlyList<SequenceActionDto>? SequenceActions = null,
    string? WebsiteUrl = null,
    string? MediaReferenceId = null,
    LocalMediaKindDto? MediaKind = null);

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
/// <param name="ActionQueueLength">Current bounded action queue length.</param>
/// <param name="DroppedActions">Aggregate actions rejected by the full bounded action queue.</param>
/// <param name="LastKeyEvent">Most recently observed event only.</param>
/// <param name="PressedKeys">Bounded current key-down state; this is not an input history.</param>
/// <param name="InputSequence">Monotonic count of observed input events.</param>
/// <param name="LastNonRepeatKeyDownSequence">Sequence of the last non-repeat key-down.</param>
/// <param name="LastNonRepeatKeyDown">Most recent non-repeat key-down event only.</param>
/// <param name="LastActionResult">Most recent safe action result.</param>
/// <param name="RecentError">Most recent safe error summary.</param>
public sealed record DiagnosticDto(
    int AgentProcessId,
    bool InputRegistered,
    int QueueLength,
    long DroppedInputEvents,
    int ActionQueueLength,
    long DroppedActions,
    NormalizedKeyEventDto? LastKeyEvent,
    IReadOnlyList<NormalizedKeyEventDto> PressedKeys,
    long InputSequence,
    long LastNonRepeatKeyDownSequence,
    NormalizedKeyEventDto? LastNonRepeatKeyDown,
    ActionResultDto? LastActionResult,
    string? RecentError);

/// <summary>
/// Carries a consistent snapshot of Phase 1 Agent state.
/// </summary>
/// <param name="Mode">Current global operating mode.</param>
/// <param name="SelectedDeviceId">Currently selected stable device identifier.</param>
/// <param name="IsCaptureActive">Whether the Agent is waiting for one captured key.</param>
/// <param name="CaptureExpiresAt">Capture deadline, or <see langword="null"/> when inactive.</param>
/// <param name="CapturedKey">Most recently completed capture.</param>
/// <param name="Devices">Bounded connected-device collection.</param>
/// <param name="Bindings">Bounded persisted-binding collection.</param>
/// <param name="Diagnostics">Current safe diagnostics.</param>
/// <param name="Automation">Current bounded automation-profile catalog.</param>
/// <param name="GlobalKeyOverrideAvailable">Whether the current Agent registered the global hook.</param>
/// <param name="GlobalKeyOverrideEnabled">Whether active binding keys are globally suppressed this session.</param>
public sealed record AgentSnapshotDto(
    GlobalOperatingModeDto Mode,
    string? SelectedDeviceId,
    bool IsCaptureActive,
    DateTimeOffset? CaptureExpiresAt,
    NormalizedKeyEventDto? CapturedKey,
    IReadOnlyList<DeviceDto> Devices,
    IReadOnlyList<BindingDto> Bindings,
    DiagnosticDto Diagnostics,
    AutomationCatalogDto? Automation = null,
    bool GlobalKeyOverrideAvailable = false,
    bool GlobalKeyOverrideEnabled = false);

/// <summary>Bounded local automation-profile catalog.</summary>
public sealed record AutomationCatalogDto(
    Guid SelectedProfileId,
    IReadOnlyList<AutomationProfileDto> Profiles);

/// <summary>One versioned local automation profile.</summary>
public sealed record AutomationProfileDto(
    Guid Id,
    string Name,
    int Version,
    long Revision,
    Guid DefaultLayerId,
    Guid ActiveLayerId,
    IReadOnlyList<AutomationLayerDto> Layers);

/// <summary>One local layer and its safe summary.</summary>
public sealed record AutomationLayerDto(
    Guid Id,
    string Name,
    bool IsEnabled,
    int BindingCount);
