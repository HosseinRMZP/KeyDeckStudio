using System.IO;
using KeyDeckStudio.Agent.Automation;
using KeyDeckStudio.Agent.Runtime;
using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Application.AutomationPlans;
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
    IAutomationProfileRepository automationProfileRepository,
    IAppSettingsStore appSettingsStore,
    IDeviceSettingsStore deviceSettingsStore,
    IKeyboardLayoutRepository keyboardLayoutRepository,
    RawInputKeyboardSource inputSource,
    AgentSnapshotFactory snapshotFactory,
    AgentActionQueue actionQueue,
    AgentDiagnosticsState diagnostics,
    GlobalKeyOverrideCoordinator globalKeyOverride,
    AgentFeatureOptions featureOptions,
    IAgentLocalAutomationWorkflowCommandService localAutomationWorkflow,
    ILogger<AgentRequestHandler> logger)
{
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

                case AgentRequestKind.SetGlobalKeyOverride:
                    if (!globalKeyOverride.SetEnabled(request.GlobalKeyOverrideEnabled!.Value))
                    {
                        return AgentResponse.CreateFailure(
                            request.RequestId,
                            "GLOBAL_KEY_OVERRIDE_UNAVAILABLE",
                            "Windows did not make global key override available.");
                    }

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
                    inputSource.PreferDeviceIdentity(request.DeviceId);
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

                case AgentRequestKind.ScanDevices:
                    _ = await inputSource.RefreshDevicesAsync(cancellationToken).ConfigureAwait(false);
                    break;

                case AgentRequestKind.RenameDevice:
                    if (!IsConnectedDevice(request.DeviceId!))
                    {
                        return DeviceNotFound(request.RequestId);
                    }

                    await deviceSettingsStore.SetNicknameAsync(
                            request.DeviceId!, request.Nickname, cancellationToken)
                        .ConfigureAwait(false);
                    break;

                case AgentRequestKind.SetDeviceLayout:
                    if (!IsConnectedDevice(request.DeviceId!))
                    {
                        return DeviceNotFound(request.RequestId);
                    }

                    if (await keyboardLayoutRepository.GetByIdAsync(request.LayoutId!, cancellationToken)
                            .ConfigureAwait(false) is null)
                    {
                        return AgentResponse.CreateFailure(
                            request.RequestId,
                            "LAYOUT_NOT_FOUND",
                            "Select a known keyboard layout.");
                    }

                    await deviceSettingsStore.SetLayoutAsync(
                            request.DeviceId!, request.LayoutId!, cancellationToken)
                        .ConfigureAwait(false);
                    break;

                case AgentRequestKind.SaveNotepadBinding:
                case AgentRequestKind.SaveApplicationBinding:
                case AgentRequestKind.SaveAudioBinding:
                case AgentRequestKind.SaveTextBinding:
                case AgentRequestKind.SaveSequenceBinding:
                case AgentRequestKind.SaveWebsiteBinding:
                case AgentRequestKind.SaveControlledMediaBinding:
                case AgentRequestKind.SaveNotepadTextBinding:
                    return await SaveBindingAsync(request, cancellationToken).ConfigureAwait(false);

                case AgentRequestKind.DeleteBinding:
                    _ = await bindingRepository.DeleteAsync(request.BindingId!.Value, cancellationToken)
                        .ConfigureAwait(false);
                    break;

                case AgentRequestKind.CreateAutomationProfile:
                    return await CompleteAutomationMutationAsync(
                        request,
                        automationProfileRepository.CreateProfileAsync(request.Name!, cancellationToken),
                        invalidateConfiguration: true,
                        cancellationToken).ConfigureAwait(false);

                case AgentRequestKind.RenameAutomationProfile:
                    return await CompleteAutomationMutationAsync(
                        request,
                        automationProfileRepository.RenameProfileAsync(
                            request.ProfileId!.Value, request.Name!, request.ExpectedRevision!.Value, cancellationToken),
                        invalidateConfiguration: false,
                        cancellationToken).ConfigureAwait(false);

                case AgentRequestKind.DeleteAutomationProfile:
                    return await CompleteAutomationMutationAsync(
                        request,
                        automationProfileRepository.DeleteProfileAsync(
                            request.ProfileId!.Value, request.ExpectedRevision!.Value, cancellationToken),
                        invalidateConfiguration: true,
                        cancellationToken).ConfigureAwait(false);

                case AgentRequestKind.SelectAutomationProfile:
                    return await CompleteAutomationMutationAsync(
                        request,
                        automationProfileRepository.SelectProfileAsync(
                            request.ProfileId!.Value, request.ExpectedRevision!.Value, cancellationToken),
                        invalidateConfiguration: true,
                        cancellationToken).ConfigureAwait(false);

                case AgentRequestKind.CreateAutomationLayer:
                    return await CompleteAutomationMutationAsync(
                        request,
                        automationProfileRepository.CreateLayerAsync(
                            request.ProfileId!.Value, request.Name!, request.ExpectedRevision!.Value, cancellationToken),
                        invalidateConfiguration: false,
                        cancellationToken).ConfigureAwait(false);

                case AgentRequestKind.RenameAutomationLayer:
                    return await CompleteAutomationMutationAsync(
                        request,
                        automationProfileRepository.RenameLayerAsync(
                            request.ProfileId!.Value,
                            request.LayerId!.Value,
                            request.Name!,
                            request.ExpectedRevision!.Value,
                            cancellationToken),
                        invalidateConfiguration: false,
                        cancellationToken).ConfigureAwait(false);

                case AgentRequestKind.DeleteAutomationLayer:
                    return await CompleteAutomationMutationAsync(
                        request,
                        automationProfileRepository.DeleteLayerAsync(
                            request.ProfileId!.Value,
                            request.LayerId!.Value,
                            request.ExpectedRevision!.Value,
                            cancellationToken),
                        invalidateConfiguration: true,
                        cancellationToken).ConfigureAwait(false);

                case AgentRequestKind.SwitchAutomationLayer:
                    return await CompleteAutomationMutationAsync(
                        request,
                        automationProfileRepository.SwitchLayerAsync(
                            request.ProfileId!.Value,
                            request.LayerId!.Value,
                            request.ExpectedRevision!.Value,
                            cancellationToken),
                        invalidateConfiguration: true,
                        cancellationToken).ConfigureAwait(false);

                case AgentRequestKind.SubmitLocalAutomationWorkflow:
                    if (!featureOptions.LocalAutomationWorkflowEnabled)
                    {
                        return AgentResponse.CreateFailure(
                            request.RequestId,
                            "FEATURE_DISABLED",
                            "The local automation workflow is not enabled.");
                    }

                    return await CompleteLocalAutomationWorkflowAsync(
                        request,
                        cancellationToken).ConfigureAwait(false);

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

    private bool IsConnectedDevice(string deviceId) => inputSource.Devices.Any(device =>
        string.Equals(device.Id, deviceId, StringComparison.Ordinal));

    private async Task<AgentResponse> CompleteLocalAutomationWorkflowAsync(
        AgentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await localAutomationWorkflow.ExecuteAsync(
            request.LocalAutomationWorkflow!,
            cancellationToken).ConfigureAwait(false);
        if (result.Status is LocalAutomationWorkflowStatus.Promoted or
            LocalAutomationWorkflowStatus.ExactReplay)
        {
            return AgentResponse.CreateSuccess(
                request.RequestId,
                await snapshotFactory.CreateAsync(cancellationToken).ConfigureAwait(false));
        }

        var (code, message) = result.Status switch
        {
            LocalAutomationWorkflowStatus.SavedAsDraftRequiresRuntimeUpgrade =>
                ("AUTOMATION_RUNTIME_UPGRADE_REQUIRED", "The reviewed plan was saved as a draft for a newer runtime."),
            LocalAutomationWorkflowStatus.ProposalChanged =>
                ("AUTOMATION_PROPOSAL_CHANGED", "The reviewed proposal changed before confirmation."),
            LocalAutomationWorkflowStatus.InvalidProposal =>
                ("AUTOMATION_PROPOSAL_INVALID", "The reviewed proposal is invalid."),
            LocalAutomationWorkflowStatus.MissingInformation =>
                ("AUTOMATION_INFORMATION_MISSING", "The reviewed proposal still needs required information."),
            LocalAutomationWorkflowStatus.PlanRevisionConflict =>
                ("AUTOMATION_PLAN_REVISION_CONFLICT", "The reviewed plan revision changed."),
            LocalAutomationWorkflowStatus.PlanConflict =>
                ("AUTOMATION_PLAN_CONFLICT", "The reviewed plan operation conflicts with local state."),
            LocalAutomationWorkflowStatus.AssignmentRejected =>
                ("AUTOMATION_ASSIGNMENT_REJECTED", "The reviewed key assignment was rejected."),
            LocalAutomationWorkflowStatus.PromotionRejected =>
                ("AUTOMATION_PROMOTION_REJECTED", "The reviewed binding promotion was rejected."),
            _ => ("AUTOMATION_WORKFLOW_REJECTED", "The local automation workflow was rejected."),
        };
        return AgentResponse.CreateFailure(request.RequestId, code, message);
    }

    private async Task<AgentResponse> CompleteAutomationMutationAsync(
        AgentRequest request,
        Task<AutomationProfileWriteResult> mutation,
        bool invalidateConfiguration,
        CancellationToken cancellationToken)
    {
        var result = await mutation.ConfigureAwait(false);
        if (result.Status != AutomationProfileWriteStatus.Succeeded)
        {
            return AgentResponse.CreateFailure(
                request.RequestId,
                $"AUTOMATION_{result.Status.ToString().ToUpperInvariant()}",
                result.Status switch
                {
                    AutomationProfileWriteStatus.NotFound => "The selected profile or layer no longer exists.",
                    AutomationProfileWriteStatus.RevisionConflict => "The profile changed. Refresh and try again.",
                    AutomationProfileWriteStatus.NameConflict => "That name is already used in this scope.",
                    AutomationProfileWriteStatus.LastProfileProtected => "The final profile cannot be deleted.",
                    AutomationProfileWriteStatus.DefaultLayerProtected => "The default layer cannot be deleted.",
                    AutomationProfileWriteStatus.LastLayerProtected => "The final layer cannot be deleted.",
                    AutomationProfileWriteStatus.DisabledLayer => "A disabled layer cannot be activated.",
                    AutomationProfileWriteStatus.LimitExceeded => "The local profile or layer limit was reached.",
                    _ => "The profile or layer request was rejected.",
                });
        }

        if (invalidateConfiguration)
        {
            actionQueue.InvalidateConfiguration();
        }

        return AgentResponse.CreateSuccess(
            request.RequestId,
            await snapshotFactory.CreateAsync(cancellationToken).ConfigureAwait(false));
    }

    private static AgentResponse DeviceNotFound(Guid requestId) => AgentResponse.CreateFailure(
        requestId,
        "DEVICE_NOT_FOUND",
        "Select a keyboard that is currently connected.");

    private async Task<AgentResponse> SaveBindingAsync(
        AgentRequest request,
        CancellationToken cancellationToken)
    {
        var proposed = request.Binding!;
        var runtime = runtimeState.GetSnapshot();
        if (runtime.SelectedDeviceId is null)
        {
            return AgentResponse.CreateFailure(
                request.RequestId,
                "DEVICE_NOT_SELECTED",
                "Select a keyboard before saving a binding.");
        }

        if (!string.Equals(proposed.DeviceId, runtime.SelectedDeviceId, StringComparison.Ordinal))
        {
            return AgentResponse.CreateFailure(
                request.RequestId,
                "DEVICE_MISMATCH",
                "The binding must belong to the selected keyboard.");
        }

        BindingAction action;
        if (proposed.ActionKind == BindingActionKindDto.Notepad)
        {
            action = LaunchApplicationAction.CreateNotepad();
        }
        else if (proposed.ActionKind == BindingActionKindDto.Application &&
                 ApprovedExecutablePolicy.TryNormalize(proposed.ExecutablePath, out var executablePath))
        {
            if (!File.Exists(executablePath))
            {
                return AgentResponse.CreateFailure(
                    request.RequestId,
                    "APPLICATION_NOT_FOUND",
                    "The selected application no longer exists.");
            }

            action = new LaunchApplicationAction(executablePath);
        }
        else if (proposed.ActionKind == BindingActionKindDto.Audio &&
                 ApprovedAudioFilePolicy.TryNormalize(proposed.AudioFilePath, out var audioFilePath))
        {
            if (!File.Exists(audioFilePath))
            {
                return AgentResponse.CreateFailure(
                    request.RequestId,
                    "AUDIO_FILE_NOT_FOUND",
                    "The selected audio file no longer exists.");
            }

            action = new PlayAudioAction(audioFilePath);
        }
        else if (proposed.ActionKind == BindingActionKindDto.Text && proposed.TextValue is { } textValue)
        {
            action = new InsertTextAction(
                textValue,
                InsertTextAction.IsCharacterProducingVirtualKey(proposed.Trigger.VirtualKey));
        }
        else if (proposed.ActionKind == BindingActionKindDto.NotepadText &&
                 proposed.TextValue is { } notepadTextValue)
        {
            action = new WriteNotepadTextAction(notepadTextValue);
        }
        else if (proposed.ActionKind == BindingActionKindDto.Website &&
                 ApprovedWebsitePolicy.TryNormalize(proposed.WebsiteUrl, out var websiteUrl))
        {
            action = new OpenWebsiteAction(websiteUrl);
        }
        else if (proposed.ActionKind == BindingActionKindDto.ControlledMedia &&
                 proposed.MediaReferenceId is { } mediaReferenceId &&
                 proposed.MediaKind is { } mediaKind)
        {
            action = mediaKind switch
            {
                LocalMediaKindDto.Audio => new PlayControlledAudioAction(mediaReferenceId),
                LocalMediaKindDto.Video => new PlayVideoAction(mediaReferenceId),
                _ => throw new InvalidDataException(
                    "The controlled-media kind is unsupported."),
            };
        }
        else if (proposed.ActionKind == BindingActionKindDto.Sequence && proposed.SequenceActions is { } sequenceActions)
        {
            if (sequenceActions.Any(step =>
                    step.ActionKind == BindingActionKindDto.Application &&
                    (!ApprovedExecutablePolicy.TryNormalize(step.ExecutablePath, out var path) || !File.Exists(path))))
            {
                return AgentResponse.CreateFailure(
                    request.RequestId,
                    "APPLICATION_NOT_FOUND",
                    "A selected sequence application no longer exists.");
            }

            if (sequenceActions.Any(step =>
                    step.ActionKind == BindingActionKindDto.Audio &&
                    (!ApprovedAudioFilePolicy.TryNormalize(step.AudioFilePath, out var path) || !File.Exists(path))))
            {
                return AgentResponse.CreateFailure(
                    request.RequestId,
                    "AUDIO_FILE_NOT_FOUND",
                    "A selected sequence audio file no longer exists.");
            }

            action = new SequenceAction(sequenceActions.Select((step, index) =>
                CreateSequenceLeafAction(step, proposed.Trigger.VirtualKey, index)));
        }
        else
        {
            return AgentResponse.CreateFailure(
                request.RequestId,
                "ACTION_NOT_SUPPORTED",
                "Select a supported action.");
        }

        var binding = new KeyBinding(
            proposed.Id,
            runtime.SelectedDeviceId,
            new KeyTrigger(
                proposed.Trigger.ScanCode,
                proposed.Trigger.VirtualKey,
                proposed.Trigger.IsExtended,
                action is InsertTextAction or SequenceAction { StartsWithText: true }
                    ? KeyTransition.Up
                    : (KeyTransition)proposed.Trigger.Transition,
                (KeyModifiers)proposed.Trigger.Modifiers),
            action,
            proposed.IsEnabled,
            allowRepeat: false);
        await bindingRepository.UpsertAsync(binding, cancellationToken).ConfigureAwait(false);

        return AgentResponse.CreateSuccess(
            request.RequestId,
            await snapshotFactory.CreateAsync(cancellationToken).ConfigureAwait(false));
    }

    private static BindingAction CreateSequenceLeafAction(
        SequenceActionDto action,
        ushort triggerVirtualKey,
        int index) => action.ActionKind switch
        {
            BindingActionKindDto.Notepad => LaunchApplicationAction.CreateNotepad(),
            BindingActionKindDto.Application when
                ApprovedExecutablePolicy.TryNormalize(action.ExecutablePath, out var executablePath) =>
                new LaunchApplicationAction(executablePath),
            BindingActionKindDto.Audio when
                ApprovedAudioFilePolicy.TryNormalize(action.AudioFilePath, out var audioFilePath) =>
                new PlayAudioAction(audioFilePath),
            BindingActionKindDto.Text when action.TextValue is { } textValue =>
                new InsertTextAction(
                    textValue,
                    index == 0 && InsertTextAction.IsCharacterProducingVirtualKey(triggerVirtualKey)),
            BindingActionKindDto.Delay when action.DelayMilliseconds is { } milliseconds =>
                new DelayAction(milliseconds),
            _ => throw new InvalidDataException("The sequence contains an unsupported action."),
        };

    [LoggerMessage(
        EventId = 1201,
        Level = LogLevel.Error,
        Message = "Agent request {RequestKind} failed.")]
    private static partial void LogRequestFailure(
        ILogger logger,
        AgentRequestKind requestKind,
        Exception exception);
}
