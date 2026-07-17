using System.IO;
using KeyDeckStudio.Agent.Runtime;
using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Contracts;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Windows.Input;
using Microsoft.Extensions.Logging;

namespace KeyDeckStudio.Agent.Ipc;

internal sealed partial class AgentRequestHandler(
    IRuntimeStateStore runtimeState,
    IBindingRepository bindingRepository,
    IAppSettingsStore appSettingsStore,
    RawInputKeyboardSource inputSource,
    AgentSnapshotFactory snapshotFactory,
    AgentDiagnosticsState diagnostics,
    ILogger<AgentRequestHandler> logger)
{
    private const ushort NumpadOneScanCode = 0x4f;
    private const ushort VirtualKeyEnd = 0x23;
    private const ushort VirtualKeyNumpadOne = 0x61;

    public async Task<AgentResponse> HandleAsync(AgentRequest request, CancellationToken cancellationToken)
    {
        try
        {
            switch (request.Kind)
            {
                case AgentRequestKind.GetSnapshot:
                    break;

                case AgentRequestKind.SetMode:
                    runtimeState.SetMode(AgentSnapshotFactory.ToDomain(request.Mode!.Value));
                    break;

                case AgentRequestKind.SelectDevice:
                    if (!inputSource.Devices.Any(device =>
                            string.Equals(device.Id, request.DeviceId, StringComparison.Ordinal)))
                    {
                        return AgentResponse.CreateFailure(
                            request.RequestId,
                            "DEVICE_NOT_FOUND",
                            "Select a keyboard that is currently connected.");
                    }

                    await appSettingsStore.SetSelectedDeviceIdAsync(request.DeviceId!, cancellationToken)
                        .ConfigureAwait(false);
                    runtimeState.SelectDevice(request.DeviceId);
                    break;

                case AgentRequestKind.BeginCapture:
                    if (!runtimeState.BeginCapture())
                    {
                        return AgentResponse.CreateFailure(
                            request.RequestId,
                            "DEVICE_NOT_SELECTED",
                            "Select a keyboard before starting capture.");
                    }

                    break;

                case AgentRequestKind.CancelCapture:
                    runtimeState.CancelCapture();
                    break;

                case AgentRequestKind.SaveNotepadBinding:
                    return await SaveBindingAsync(request, cancellationToken).ConfigureAwait(false);

                case AgentRequestKind.DeleteBinding:
                    _ = await bindingRepository.DeleteAsync(request.BindingId!.Value, cancellationToken)
                        .ConfigureAwait(false);
                    break;

                case AgentRequestKind.Shutdown:
                    var shutdownSnapshot = await snapshotFactory.CreateAsync(cancellationToken).ConfigureAwait(false);
                    return AgentResponse.CreateSuccess(request.RequestId, shutdownSnapshot);

                default:
                    return AgentResponse.CreateFailure(
                        request.RequestId,
                        "UNKNOWN_REQUEST",
                        "The Agent does not support this request.");
            }

            return AgentResponse.CreateSuccess(
                request.RequestId,
                await snapshotFactory.CreateAsync(cancellationToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return AgentResponse.CreateFailure(request.RequestId, "REQUEST_TIMEOUT", "The Agent request timed out.");
        }
        catch (ArgumentException exception)
        {
            return AgentResponse.CreateFailure(request.RequestId, "INVALID_REQUEST", exception.Message);
        }
        catch (InvalidDataException exception)
        {
            diagnostics.RecordError("Invalid local state was rejected. Review the local log or recreate the affected binding.");
            LogRequestFailure(logger, request.Kind, exception);
            return AgentResponse.CreateFailure(
                request.RequestId,
                "LOCAL_DATA_INVALID",
                "Invalid local state was rejected; details were written to the local log.");
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            diagnostics.RecordError("A local Agent request failed. Review the local log for details.");
            LogRequestFailure(logger, request.Kind, exception);
            return AgentResponse.CreateFailure(
                request.RequestId,
                "INTERNAL_ERROR",
                "The Agent could not complete the local request.");
        }
    }

    private async Task<AgentResponse> SaveBindingAsync(
        AgentRequest request,
        CancellationToken cancellationToken)
    {
        var proposed = request.Binding!;
        var runtime = runtimeState.GetSnapshot();
        if (runtime.CapturedKey is not { } captured || runtime.SelectedDeviceId is null)
        {
            return AgentResponse.CreateFailure(
                request.RequestId,
                "KEY_NOT_CAPTURED",
                "Capture a key from the selected keyboard before saving a binding.");
        }

        if (captured.ScanCode != NumpadOneScanCode
            || captured.IsExtended
            || captured.VirtualKey is not (VirtualKeyNumpadOne or VirtualKeyEnd)
            || captured.Transition != KeyTransition.Down)
        {
            return AgentResponse.CreateFailure(
                request.RequestId,
                "NOT_NUMPAD_ONE",
                "Phase 1 only permits the physical Numpad 1 key.");
        }

        var matchesCapture = string.Equals(proposed.DeviceId, runtime.SelectedDeviceId, StringComparison.Ordinal)
            && string.Equals(captured.DeviceId, runtime.SelectedDeviceId, StringComparison.Ordinal)
            && proposed.Trigger.ScanCode == captured.ScanCode
            && proposed.Trigger.VirtualKey == captured.VirtualKey
            && proposed.Trigger.IsExtended == captured.IsExtended
            && proposed.Trigger.Transition == (KeyTransitionDto)captured.Transition
            && proposed.Trigger.Modifiers == (KeyModifiersDto)captured.Modifiers;
        if (!matchesCapture)
        {
            return AgentResponse.CreateFailure(
                request.RequestId,
                "CAPTURE_MISMATCH",
                "The proposed binding does not match the most recently captured key.");
        }

        var binding = new KeyBinding(
            proposed.Id,
            runtime.SelectedDeviceId,
            new KeyTrigger(
                captured.ScanCode,
                captured.VirtualKey,
                captured.IsExtended,
                KeyTransition.Down,
                captured.Modifiers),
            LaunchApplicationAction.CreateNotepad(),
            isEnabled: true,
            allowRepeat: false);
        await bindingRepository.UpsertAsync(binding, cancellationToken).ConfigureAwait(false);

        return AgentResponse.CreateSuccess(
            request.RequestId,
            await snapshotFactory.CreateAsync(cancellationToken).ConfigureAwait(false));
    }

    [LoggerMessage(
        EventId = 1201,
        Level = LogLevel.Error,
        Message = "Agent request {RequestKind} failed.")]
    private static partial void LogRequestFailure(
        ILogger logger,
        AgentRequestKind requestKind,
        Exception exception);
}
