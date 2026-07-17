using System.IO;
using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Contracts;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Core.Runtime;
using KeyDeckStudio.Windows.Input;

namespace KeyDeckStudio.Agent.Runtime;

internal sealed class AgentSnapshotFactory(
    IRuntimeStateStore runtimeState,
    IBindingRepository bindingRepository,
    RawInputKeyboardSource inputSource,
    AgentInputQueue inputQueue,
    AgentDiagnosticsState diagnostics)
{
    public async Task<AgentSnapshotDto> CreateAsync(CancellationToken cancellationToken)
    {
        var runtime = runtimeState.GetSnapshot();
        var bindings = runtime.SelectedDeviceId is null
            ? Array.Empty<KeyBinding>()
            : (await bindingRepository.GetForDeviceAsync(
                    runtime.SelectedDeviceId,
                    PipeProtocolConstants.MaximumBindingsPerSnapshot,
                    cancellationToken)
                .ConfigureAwait(false)).ToArray();

        return new AgentSnapshotDto(
            ToDto(runtime.Mode),
            runtime.SelectedDeviceId,
            runtime.IsCaptureActive,
            ToDto(runtime.CapturedKey),
            inputSource.Devices
                .Take(PipeProtocolConstants.MaximumDevicesPerSnapshot)
                .Select(ToDto)
                .ToArray(),
            bindings.Select(ToDto).ToArray(),
            new DiagnosticDto(
                Environment.ProcessId,
                inputSource.IsRegistered,
                inputQueue.Count,
                inputSource.DroppedEventCount,
                ToDto(runtime.LastKeyEvent),
                ToDto(runtime.LastActionResult),
                diagnostics.RecentError));
    }

    public static GlobalOperatingMode ToDomain(GlobalOperatingModeDto mode) => mode switch
    {
        GlobalOperatingModeDto.Enabled => GlobalOperatingMode.Enabled,
        GlobalOperatingModeDto.Paused => GlobalOperatingMode.Paused,
        GlobalOperatingModeDto.Disabled => GlobalOperatingMode.Disabled,
        _ => throw new InvalidDataException("Unsupported global operating mode."),
    };

    private static DeviceDto ToDto(KeyboardDevice device) => new(
        device.Id,
        device.DisplayName,
        device.VendorId,
        device.ProductId,
        device.SerialNumber,
        device.KeyboardType,
        device.LastSeen,
        device.IsConnected);

    private static BindingDto ToDto(KeyBinding binding) => new(
        binding.Id,
        binding.DeviceId,
        new KeyTriggerDto(
            binding.Trigger.ScanCode,
            binding.Trigger.VirtualKey,
            binding.Trigger.IsExtended,
            (KeyTransitionDto)binding.Trigger.Transition,
            (KeyModifiersDto)binding.Trigger.Modifiers),
        BindingActionKindDto.Notepad,
        binding.IsEnabled,
        binding.AllowRepeat);

    private static NormalizedKeyEventDto? ToDto(NormalizedKeyEvent? keyEvent) => keyEvent is { } value
        ? new NormalizedKeyEventDto(
            value.DeviceId,
            value.ScanCode,
            value.VirtualKey,
            value.IsExtended,
            (KeyTransitionDto)value.Transition,
            (KeyModifiersDto)value.Modifiers,
            value.IsRepeat,
            value.Timestamp)
        : null;

    private static ActionResultDto? ToDto(ActionExecutionResult? result) => result is null
        ? null
        : new ActionResultDto(
            (ActionExecutionStatusDto)result.Status,
            result.Message,
            result.ErrorCode);

    private static GlobalOperatingModeDto ToDto(GlobalOperatingMode mode) =>
        (GlobalOperatingModeDto)mode;
}
