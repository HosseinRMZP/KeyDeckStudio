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
    IAutomationProfileRepository automationProfileRepository,
    IDeviceSettingsStore deviceSettingsStore,
    RawInputKeyboardSource inputSource,
    AgentInputQueue inputQueue,
    AgentActionQueue actionQueue,
    AgentDiagnosticsState diagnostics,
    GlobalKeyOverrideCoordinator globalKeyOverride)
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
        var devices = inputSource.Devices
            .Take(PipeProtocolConstants.MaximumDevicesPerSnapshot)
            .ToArray();
        var deviceSettings = await deviceSettingsStore.GetForDevicesAsync(
                devices.Select(device => device.Id),
                cancellationToken)
            .ConfigureAwait(false);
        var automation = await automationProfileRepository.GetAllAsync(cancellationToken).ConfigureAwait(false);
        globalKeyOverride.Synchronize(bindings);

        return new AgentSnapshotDto(
            ToDto(runtime.Mode),
            runtime.SelectedDeviceId,
            runtime.IsCaptureActive,
            runtime.CaptureExpiresAt,
            ToDto(runtime.CapturedKey),
            devices
                .Select(device => ToDto(device, deviceSettings[device.Id]))
                .ToArray(),
            bindings.Select(ToDto).ToArray(),
            new DiagnosticDto(
                Environment.ProcessId,
                inputSource.IsRegistered,
                inputQueue.Count,
                inputSource.DroppedEventCount,
                actionQueue.Count,
                actionQueue.DroppedCount,
                ToDto(runtime.LastKeyEvent),
                runtime.PressedKeys
                    .Take(PipeProtocolConstants.MaximumPressedKeysPerSnapshot)
                    .Select(key => ToDto(key)!)
                    .ToArray(),
                runtime.InputSequence,
                runtime.LastNonRepeatKeyDownSequence,
                ToDto(runtime.LastNonRepeatKeyDown),
                ToDto(runtime.LastActionResult),
                diagnostics.RecentError),
            new AutomationCatalogDto(
                automation.SelectedProfileId,
                automation.Profiles.Select(profile => new AutomationProfileDto(
                    profile.Id,
                    profile.Name,
                    profile.Version,
                    profile.Revision,
                    profile.DefaultLayerId,
                    profile.ActiveLayerId,
                    profile.Layers.Select(layer => new AutomationLayerDto(
                        layer.Id,
                        layer.Name,
                        layer.IsEnabled,
                        layer.Bindings.Count)).ToArray())).ToArray()),
            globalKeyOverride.IsAvailable,
            globalKeyOverride.IsEnabled);
    }

    public static GlobalOperatingMode ToDomain(GlobalOperatingModeDto mode) => mode switch
    {
        GlobalOperatingModeDto.Enabled => GlobalOperatingMode.Enabled,
        GlobalOperatingModeDto.Paused => GlobalOperatingMode.Paused,
        GlobalOperatingModeDto.Disabled => GlobalOperatingMode.Disabled,
        _ => throw new InvalidDataException("Unsupported global operating mode."),
    };

    private static DeviceDto ToDto(KeyboardDevice device, DeviceSettings settings) => new(
        device.Id,
        device.DisplayName,
        settings.Nickname,
        settings.LayoutId,
        device.VendorId,
        device.ProductId,
        device.SerialNumber,
        device.KeyboardType,
        device.LastSeen,
        device.IsConnected,
        device.IsAuxiliary);

    private static BindingDto ToDto(KeyBinding binding)
    {
        var actionKind = binding.Action switch
        {
            LaunchApplicationAction applicationAction when string.Equals(
                applicationAction.ExecutablePath,
                "notepad.exe",
                StringComparison.OrdinalIgnoreCase) => BindingActionKindDto.Notepad,
            LaunchApplicationAction => BindingActionKindDto.Application,
            PlayAudioAction => BindingActionKindDto.Audio,
            PlayControlledAudioAction => BindingActionKindDto.ControlledMedia,
            PlayVideoAction => BindingActionKindDto.ControlledMedia,
            InsertTextAction => BindingActionKindDto.Text,
            WriteNotepadTextAction => BindingActionKindDto.NotepadText,
            OpenWebsiteAction => BindingActionKindDto.Website,
            SequenceAction => BindingActionKindDto.Sequence,
            _ => throw new InvalidDataException("Unsupported binding action."),
        };
        return new BindingDto(
            binding.Id,
            binding.DeviceId,
            new KeyTriggerDto(
                binding.Trigger.ScanCode,
                binding.Trigger.VirtualKey,
                binding.Trigger.IsExtended,
                (KeyTransitionDto)binding.Trigger.Transition,
                (KeyModifiersDto)binding.Trigger.Modifiers),
            actionKind,
            binding.IsEnabled,
            binding.AllowRepeat,
            actionKind == BindingActionKindDto.Application
                ? ((LaunchApplicationAction)binding.Action).ExecutablePath
                : null,
            actionKind == BindingActionKindDto.Audio
                ? ((PlayAudioAction)binding.Action).FilePath
                : null,
            actionKind switch
            {
                BindingActionKindDto.Text => ((InsertTextAction)binding.Action).Text,
                BindingActionKindDto.NotepadText => ((WriteNotepadTextAction)binding.Action).Text,
                _ => null,
            },
            actionKind == BindingActionKindDto.Sequence
                ? ((SequenceAction)binding.Action).Actions.Select(ToSequenceActionDto).ToArray()
                : null,
            actionKind == BindingActionKindDto.Website
                ? ((OpenWebsiteAction)binding.Action).Url
                : null,
            actionKind == BindingActionKindDto.ControlledMedia
                ? binding.Action switch
                {
                    PlayControlledAudioAction audio => audio.MediaReferenceId,
                    PlayVideoAction video => video.MediaReferenceId,
                    _ => null,
                }
                : null,
            actionKind == BindingActionKindDto.ControlledMedia
                ? binding.Action is PlayControlledAudioAction
                    ? LocalMediaKindDto.Audio
                    : LocalMediaKindDto.Video
                : null);
    }

    private static SequenceActionDto ToSequenceActionDto(BindingAction action) => action switch
    {
        LaunchApplicationAction application when string.Equals(
            application.ExecutablePath,
            "notepad.exe",
            StringComparison.OrdinalIgnoreCase) => new SequenceActionDto(BindingActionKindDto.Notepad),
        LaunchApplicationAction application => new SequenceActionDto(
            BindingActionKindDto.Application,
            ExecutablePath: application.ExecutablePath),
        PlayAudioAction audio => new SequenceActionDto(
            BindingActionKindDto.Audio,
            AudioFilePath: audio.FilePath),
        InsertTextAction text => new SequenceActionDto(
            BindingActionKindDto.Text,
            TextValue: text.Text),
        DelayAction delay => new SequenceActionDto(
            BindingActionKindDto.Delay,
            DelayMilliseconds: delay.Milliseconds),
        _ => throw new InvalidDataException("Unsupported sequence action."),
    };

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
