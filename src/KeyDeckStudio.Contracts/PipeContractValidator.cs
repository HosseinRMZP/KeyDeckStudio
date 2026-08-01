namespace KeyDeckStudio.Contracts;

/// <summary>
/// Validates semantic and collection boundaries after JSON parsing and before serialization.
/// </summary>
public static class PipeContractValidator
{
    /// <summary>Validates a request and throws when it violates the versioned contract.</summary>
    /// <param name="request">Request to validate.</param>
    /// <exception cref="InvalidDataException">The request violates protocol boundaries.</exception>
    public static void ValidateRequest(AgentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateEnvelope(request.ProtocolVersion, request.RequestId);

        if (!Enum.IsDefined(request.Kind))
        {
            throw new InvalidDataException("The request contains an unsupported operation.");
        }

        switch (request.Kind)
        {
            case AgentRequestKind.GetSnapshot:
            case AgentRequestKind.BeginCapture:
            case AgentRequestKind.CancelCapture:
            case AgentRequestKind.ScanDevices:
            case AgentRequestKind.Shutdown:
                RejectUnexpectedPayload(request);
                break;
            case AgentRequestKind.SetMode:
                RejectUnexpectedPayload(request, allowMode: true);
                if (request.Mode is null)
                {
                    throw new InvalidDataException("SetMode requires a mode payload.");
                }

                if (!Enum.IsDefined(request.Mode.Value))
                {
                    throw new InvalidDataException("SetMode contains an unsupported mode value.");
                }

                break;
            case AgentRequestKind.SetGlobalKeyOverride:
                RejectUnexpectedPayload(request, allowGlobalKeyOverrideEnabled: true);
                if (request.GlobalKeyOverrideEnabled is null)
                {
                    throw new InvalidDataException("SetGlobalKeyOverride requires an enabled-state payload.");
                }

                break;
            case AgentRequestKind.SelectDevice:
                RejectUnexpectedPayload(request, allowDeviceId: true);
                ValidateRequiredDeviceId(request.DeviceId);
                break;
            case AgentRequestKind.SaveNotepadBinding:
                RejectUnexpectedPayload(request, allowBinding: true);
                if (request.Binding is null)
                {
                    throw new InvalidDataException("SaveNotepadBinding requires a binding payload.");
                }

                ValidateBinding(request.Binding!);
                if (request.Binding.ActionKind != BindingActionKindDto.Notepad)
                {
                    throw new InvalidDataException("SaveNotepadBinding only accepts the built-in Notepad action.");
                }

                break;
            case AgentRequestKind.SaveApplicationBinding:
                RejectUnexpectedPayload(request, allowBinding: true);
                if (request.Binding is null)
                {
                    throw new InvalidDataException("SaveApplicationBinding requires a binding payload.");
                }

                ValidateBinding(request.Binding);
                if (request.Binding.ActionKind != BindingActionKindDto.Application)
                {
                    throw new InvalidDataException("SaveApplicationBinding requires an application action.");
                }

                break;
            case AgentRequestKind.SaveAudioBinding:
                RejectUnexpectedPayload(request, allowBinding: true);
                if (request.Binding is null)
                {
                    throw new InvalidDataException("SaveAudioBinding requires a binding payload.");
                }

                ValidateBinding(request.Binding);
                if (request.Binding.ActionKind != BindingActionKindDto.Audio)
                {
                    throw new InvalidDataException("SaveAudioBinding requires an audio action.");
                }

                break;
            case AgentRequestKind.SaveControlledMediaBinding:
                RejectUnexpectedPayload(request, allowBinding: true);
                if (request.Binding is null)
                {
                    throw new InvalidDataException(
                        "SaveControlledMediaBinding requires a binding payload.");
                }

                ValidateBinding(request.Binding);
                if (request.Binding.ActionKind != BindingActionKindDto.ControlledMedia)
                {
                    throw new InvalidDataException(
                        "SaveControlledMediaBinding requires a controlled-media action.");
                }

                break;
            case AgentRequestKind.SaveTextBinding:
                RejectUnexpectedPayload(request, allowBinding: true);
                if (request.Binding is null)
                {
                    throw new InvalidDataException("SaveTextBinding requires a binding payload.");
                }

                ValidateBinding(request.Binding);
                if (request.Binding.ActionKind != BindingActionKindDto.Text)
                {
                    throw new InvalidDataException("SaveTextBinding requires a text action.");
                }

                break;
            case AgentRequestKind.SaveNotepadTextBinding:
                RejectUnexpectedPayload(request, allowBinding: true);
                if (request.Binding is null)
                {
                    throw new InvalidDataException("SaveNotepadTextBinding requires a binding payload.");
                }

                ValidateBinding(request.Binding);
                if (request.Binding.ActionKind != BindingActionKindDto.NotepadText)
                {
                    throw new InvalidDataException("SaveNotepadTextBinding requires a target-bound Notepad text action.");
                }

                break;
            case AgentRequestKind.SaveSequenceBinding:
                RejectUnexpectedPayload(request, allowBinding: true);
                if (request.Binding is null)
                {
                    throw new InvalidDataException("SaveSequenceBinding requires a binding payload.");
                }

                ValidateBinding(request.Binding);
                if (request.Binding.ActionKind != BindingActionKindDto.Sequence)
                {
                    throw new InvalidDataException("SaveSequenceBinding requires a sequence action.");
                }

                break;
            case AgentRequestKind.SaveWebsiteBinding:
                RejectUnexpectedPayload(request, allowBinding: true);
                if (request.Binding is null)
                {
                    throw new InvalidDataException("SaveWebsiteBinding requires a binding payload.");
                }

                ValidateBinding(request.Binding);
                if (request.Binding.ActionKind != BindingActionKindDto.Website)
                {
                    throw new InvalidDataException("SaveWebsiteBinding requires a website action.");
                }

                break;
            case AgentRequestKind.DeleteBinding:
                RejectUnexpectedPayload(request, allowBindingId: true);
                if (request.BindingId.GetValueOrDefault() == Guid.Empty)
                {
                    throw new InvalidDataException("DeleteBinding requires a non-empty binding identifier.");
                }

                break;
            case AgentRequestKind.RenameDevice:
                RejectUnexpectedPayload(request, allowDeviceId: true, allowNickname: true);
                ValidateRequiredDeviceId(request.DeviceId);
                if (request.Nickname is { Length: > 64 } || request.Nickname?.Any(char.IsControl) == true)
                {
                    throw new InvalidDataException("The device nickname is invalid.");
                }

                break;
            case AgentRequestKind.SetDeviceLayout:
                RejectUnexpectedPayload(request, allowDeviceId: true, allowLayoutId: true);
                ValidateRequiredDeviceId(request.DeviceId);
                ValidateBoundedRequiredText(request.LayoutId, 80, "layout identifier");
                break;
            case AgentRequestKind.CreateAutomationProfile:
                RejectUnexpectedPayload(request, allowName: true);
                ValidateAutomationName(request.Name);
                break;
            case AgentRequestKind.RenameAutomationProfile:
                RejectUnexpectedPayload(request, allowProfileId: true, allowExpectedRevision: true, allowName: true);
                ValidateProfileMutation(request, requireLayer: false, requireName: true);
                break;
            case AgentRequestKind.DeleteAutomationProfile:
            case AgentRequestKind.SelectAutomationProfile:
                RejectUnexpectedPayload(request, allowProfileId: true, allowExpectedRevision: true);
                ValidateProfileMutation(request, requireLayer: false, requireName: false);
                break;
            case AgentRequestKind.CreateAutomationLayer:
                RejectUnexpectedPayload(request, allowProfileId: true, allowExpectedRevision: true, allowName: true);
                ValidateProfileMutation(request, requireLayer: false, requireName: true);
                break;
            case AgentRequestKind.RenameAutomationLayer:
                RejectUnexpectedPayload(
                    request,
                    allowProfileId: true,
                    allowLayerId: true,
                    allowExpectedRevision: true,
                    allowName: true);
                ValidateProfileMutation(request, requireLayer: true, requireName: true);
                break;
            case AgentRequestKind.DeleteAutomationLayer:
            case AgentRequestKind.SwitchAutomationLayer:
                RejectUnexpectedPayload(
                    request,
                    allowProfileId: true,
                    allowLayerId: true,
                    allowExpectedRevision: true);
                ValidateProfileMutation(request, requireLayer: true, requireName: false);
                break;
            case AgentRequestKind.SubmitLocalAutomationWorkflow:
                RejectUnexpectedPayload(request, allowLocalAutomationWorkflow: true);
                ValidateLocalAutomationWorkflow(request.LocalAutomationWorkflow);
                break;
        }
    }

    /// <summary>Validates a response and throws when it violates the versioned contract.</summary>
    /// <param name="response">Response to validate.</param>
    /// <exception cref="InvalidDataException">The response violates protocol boundaries.</exception>
    public static void ValidateResponse(AgentResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        ValidateEnvelope(response.ProtocolVersion, response.RequestId);

        if (response.IsSuccess)
        {
            if (response.ErrorCode is not null || response.ErrorMessage is not null)
            {
                throw new InvalidDataException("A successful response cannot include an error.");
            }
        }
        else
        {
            ValidateBoundedRequiredText(response.ErrorCode, 128, "error code");
            ValidateBoundedRequiredText(
                response.ErrorMessage,
                PipeProtocolConstants.MaximumDiagnosticTextLength,
                "error message");
        }

        if (response.Snapshot is not null)
        {
            ValidateSnapshot(response.Snapshot);
        }
    }

    private static void ValidateEnvelope(int protocolVersion, Guid requestId)
    {
        if (protocolVersion != PipeProtocolConstants.CurrentVersion)
        {
            throw new InvalidDataException("Unsupported IPC protocol version.");
        }

        if (requestId == Guid.Empty)
        {
            throw new InvalidDataException("A request identifier cannot be empty.");
        }
    }

    private static void RejectUnexpectedPayload(
        AgentRequest request,
        bool allowMode = false,
        bool allowDeviceId = false,
        bool allowBinding = false,
        bool allowBindingId = false,
        bool allowNickname = false,
        bool allowLayoutId = false,
        bool allowProfileId = false,
        bool allowLayerId = false,
        bool allowExpectedRevision = false,
        bool allowName = false,
        bool allowLocalAutomationWorkflow = false,
        bool allowGlobalKeyOverrideEnabled = false)
    {
        if ((!allowMode && request.Mode is not null) ||
            (!allowDeviceId && request.DeviceId is not null) ||
            (!allowBinding && request.Binding is not null) ||
            (!allowBindingId && request.BindingId is not null) ||
            (!allowNickname && request.Nickname is not null) ||
            (!allowLayoutId && request.LayoutId is not null) ||
            (!allowProfileId && request.ProfileId is not null) ||
            (!allowLayerId && request.LayerId is not null) ||
            (!allowExpectedRevision && request.ExpectedRevision is not null) ||
            (!allowName && request.Name is not null) ||
            (!allowLocalAutomationWorkflow && request.LocalAutomationWorkflow is not null) ||
            (!allowGlobalKeyOverrideEnabled && request.GlobalKeyOverrideEnabled is not null))
        {
            throw new InvalidDataException("The request contains a payload that is not valid for its operation.");
        }
    }

    private static void ValidateLocalAutomationWorkflow(LocalAutomationWorkflowCommandDto? command)
    {
        if (command is null ||
            command.SchemaVersion != PipeProtocolConstants.LocalAutomationWorkflowSchemaVersion ||
            command.ConfirmedProposalId == Guid.Empty ||
            command.PlanId == Guid.Empty ||
            command.PlanOperationId == Guid.Empty ||
            command.BindingId == Guid.Empty ||
            command.AssignmentOperationId == Guid.Empty ||
            command.PromotionOperationId == Guid.Empty ||
            command.ExpectedPlanRevision < 0 ||
            command.ExpectedAssignmentRevision < 0 ||
            command.OccurredAtUtc.Offset != TimeSpan.Zero)
        {
            throw new InvalidDataException("The local automation workflow envelope is invalid.");
        }

        ValidateAutomationProposal(command.Proposal);
    }

    private static void ValidateAutomationProposal(AutomationPlanProposalDto? proposal)
    {
        if (proposal is null ||
            proposal.ProposalId == Guid.Empty ||
            !Enum.IsDefined(proposal.DetectedLanguage) ||
            !Enum.IsDefined(proposal.ExecutionPolicy) ||
            proposal.Confidence is < 0 or > 1)
        {
            throw new InvalidDataException("The local automation proposal metadata is invalid.");
        }

        ValidateBoundedRequiredText(
            proposal.OriginalUserText,
            PipeProtocolConstants.MaximumAutomationIntentTextLength,
            "automation intent");
        ValidateBoundedRequiredText(
            proposal.HumanReadableSummary,
            PipeProtocolConstants.MaximumAutomationSummaryLength,
            "automation summary");
        if (proposal.HumanReadableSummary.Any(char.IsControl))
        {
            throw new InvalidDataException("The automation summary contains control characters.");
        }

        if (proposal.Steps is null ||
            proposal.RequiredPermissions is null ||
            proposal.MissingInformation is null ||
            proposal.Warnings is null)
        {
            throw new InvalidDataException("The local automation proposal collections are missing.");
        }

        if (proposal.Steps.Count > PipeProtocolConstants.MaximumSequenceActions ||
            proposal.RequiredPermissions.Count > Enum.GetValues<AutomationPermissionRequirementDto>().Length ||
            proposal.MissingInformation.Count > Enum.GetValues<AutomationMissingInformationDto>().Length ||
            proposal.Warnings.Count > Enum.GetValues<AutomationPlanWarningDto>().Length)
        {
            throw new InvalidDataException("The local automation proposal exceeds collection limits.");
        }

        ValidateDistinctEnums(proposal.RequiredPermissions, "automation permission");
        ValidateDistinctEnums(proposal.MissingInformation, "missing automation information");
        ValidateDistinctEnums(proposal.Warnings, "automation warning");
        if (proposal.Steps.Count == 0 &&
            !proposal.MissingInformation.Contains(AutomationMissingInformationDto.Action))
        {
            throw new InvalidDataException("The automation proposal has no action.");
        }

        if (proposal.DetectedTrigger is null &&
            !proposal.MissingInformation.Contains(AutomationMissingInformationDto.Trigger))
        {
            throw new InvalidDataException("The automation proposal has no trigger.");
        }

        ValidateAutomationTrigger(proposal.DetectedTrigger);
        ValidateAutomationSteps(proposal.Steps, proposal.MissingInformation, proposal.RequiredPermissions);
    }

    private static void ValidateAutomationTrigger(AutomationTriggerProposalDto? trigger)
    {
        if (trigger is null)
        {
            return;
        }

        if (!Enum.IsDefined(trigger.Kind))
        {
            throw new InvalidDataException("The automation trigger kind is invalid.");
        }

        if (trigger.DeviceId is not null)
        {
            ValidateRequiredDeviceId(trigger.DeviceId);
        }

        if (trigger.ApplicationReferenceId is not null)
        {
            ValidateAutomationReference(trigger.ApplicationReferenceId, "trigger application reference");
        }

        var validShape = trigger.Kind switch
        {
            AutomationPlanTriggerKindDto.Press or AutomationPlanTriggerKindDto.Hold =>
                trigger.DeviceId is not null && trigger.ScanCode is > 0 && trigger.VirtualKey is > 0 &&
                trigger.IsExtended.HasValue && trigger.ApplicationReferenceId is null,
            AutomationPlanTriggerKindDto.AppStarted =>
                trigger.ApplicationReferenceId is not null && trigger.DeviceId is null &&
                trigger.ScanCode is null && trigger.VirtualKey is null && trigger.IsExtended is null,
            AutomationPlanTriggerKindDto.ManualButton =>
                trigger.DeviceId is null && trigger.ScanCode is null && trigger.VirtualKey is null &&
                trigger.IsExtended is null && trigger.ApplicationReferenceId is null,
            _ => false,
        };
        if (!validShape)
        {
            throw new InvalidDataException("The automation trigger payload is invalid.");
        }
    }

    private static void ValidateAutomationSteps(
        IReadOnlyList<AutomationPlanStepDto> steps,
        IReadOnlyList<AutomationMissingInformationDto> missingInformation,
        IReadOnlyList<AutomationPermissionRequirementDto> permissions)
    {
        var seen = new HashSet<Guid>();
        var expectedPermissions = new HashSet<AutomationPermissionRequirementDto>();
        var totalTimeout = 0;
        for (var index = 0; index < steps.Count; index++)
        {
            var step = steps[index];
            if (step is null || step.StepId == Guid.Empty || !seen.Add(step.StepId) ||
                !Enum.IsDefined(step.ActionType) ||
                step.RunMode != AutomationPlanRunModeDto.Sequential ||
                step.TimeoutMilliseconds is <= 0 or > 30_000)
            {
                throw new InvalidDataException("An automation step is invalid.");
            }

            if (step.DependsOn is null)
            {
                throw new InvalidDataException("An automation step dependency list is missing.");
            }

            if (step.DependsOn.Count > PipeProtocolConstants.MaximumSequenceActions ||
                step.DependsOn.Distinct().Count() != step.DependsOn.Count ||
                step.DependsOn.Any(id => id == Guid.Empty || !seen.Contains(id)))
            {
                throw new InvalidDataException("An automation step dependency is invalid.");
            }

            totalTimeout += step.TimeoutMilliseconds;
            if (totalTimeout > 120_000)
            {
                throw new InvalidDataException("The automation plan timeout is too large.");
            }

            if (step.TextValue is not null)
            {
                ValidateBoundedRequiredText(step.TextValue, 500, "automation text");
                if (step.TextValue.Any(char.IsControl))
                {
                    throw new InvalidDataException("Automation text contains control characters.");
                }
            }

            if (step.ApplicationReferenceId is not null)
            {
                ValidateAutomationReference(step.ApplicationReferenceId, "application reference");
            }

            if (step.MediaReferenceId is not null)
            {
                ValidateAutomationReference(step.MediaReferenceId, "media reference");
            }

            var validParameters = step.ActionType switch
            {
                AutomationPlanActionTypeDto.OpenNotepad =>
                    step.TextValue is null && step.ApplicationReferenceId is null && step.MediaReferenceId is null,
                AutomationPlanActionTypeDto.OpenApplication =>
                    step.TextValue is null && step.MediaReferenceId is null &&
                    (step.ApplicationReferenceId is not null ||
                     missingInformation.Contains(AutomationMissingInformationDto.Application)),
                AutomationPlanActionTypeDto.PlayAudio =>
                    step.TextValue is null && step.ApplicationReferenceId is null &&
                    (step.MediaReferenceId is not null ||
                     missingInformation.Contains(AutomationMissingInformationDto.Audio)),
                AutomationPlanActionTypeDto.PlayVideo =>
                    step.TextValue is null && step.ApplicationReferenceId is null &&
                    (step.MediaReferenceId is not null ||
                     missingInformation.Contains(AutomationMissingInformationDto.Video)),
                AutomationPlanActionTypeDto.InsertText =>
                    step.TextValue is not null && step.ApplicationReferenceId is null && step.MediaReferenceId is null,
                AutomationPlanActionTypeDto.WaitForMediaCompletion =>
                    step.TextValue is null && step.ApplicationReferenceId is null && step.MediaReferenceId is null &&
                    index > 0 && steps[index - 1]?.ActionType == AutomationPlanActionTypeDto.PlayAudio,
                _ => false,
            };
            if (!validParameters)
            {
                throw new InvalidDataException("An automation step payload is invalid.");
            }

            _ = step.ActionType switch
            {
                AutomationPlanActionTypeDto.OpenNotepad or AutomationPlanActionTypeDto.OpenApplication =>
                    expectedPermissions.Add(AutomationPermissionRequirementDto.LaunchApplication),
                AutomationPlanActionTypeDto.PlayAudio =>
                    expectedPermissions.Add(AutomationPermissionRequirementDto.ReadLocalAudio),
                AutomationPlanActionTypeDto.InsertText =>
                    expectedPermissions.Add(AutomationPermissionRequirementDto.InsertForegroundText),
                AutomationPlanActionTypeDto.PlayVideo =>
                    expectedPermissions.Add(AutomationPermissionRequirementDto.ReadLocalVideo),
                _ => false,
            };
        }

        if (!expectedPermissions.Order().SequenceEqual(permissions.Order()))
        {
            throw new InvalidDataException("Automation permissions do not match the proposed steps.");
        }
    }

    private static void ValidateDistinctEnums<TEnum>(IReadOnlyList<TEnum> values, string fieldName)
        where TEnum : struct, Enum
    {
        if (values.Any(value => !Enum.IsDefined(value)) || values.Distinct().Count() != values.Count)
        {
            throw new InvalidDataException($"The {fieldName} list is invalid.");
        }
    }

    private static void ValidateAutomationReference(string value, string fieldName)
    {
        ValidateBoundedRequiredText(value, PipeProtocolConstants.MaximumAutomationReferenceLength, fieldName);
        if (value.Any(char.IsControl))
        {
            throw new InvalidDataException($"The {fieldName} contains control characters.");
        }
    }

    private static void ValidateSnapshot(AgentSnapshotDto snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot.Devices);
        ArgumentNullException.ThrowIfNull(snapshot.Bindings);
        ArgumentNullException.ThrowIfNull(snapshot.Diagnostics);
        ArgumentNullException.ThrowIfNull(snapshot.Diagnostics.PressedKeys);

        if (!Enum.IsDefined(snapshot.Mode))
        {
            throw new InvalidDataException("The snapshot contains an invalid operating mode.");
        }

        if (snapshot.Devices.Count > PipeProtocolConstants.MaximumDevicesPerSnapshot)
        {
            throw new InvalidDataException("The snapshot contains too many devices.");
        }

        if (snapshot.Bindings.Count > PipeProtocolConstants.MaximumBindingsPerSnapshot)
        {
            throw new InvalidDataException("The snapshot contains too many bindings.");
        }

        if (snapshot.GlobalKeyOverrideEnabled && !snapshot.GlobalKeyOverrideAvailable)
        {
            throw new InvalidDataException("Global key override cannot be enabled when its hook is unavailable.");
        }

        if (snapshot.SelectedDeviceId is not null)
        {
            ValidateRequiredDeviceId(snapshot.SelectedDeviceId);
        }

        foreach (var device in snapshot.Devices)
        {
            ArgumentNullException.ThrowIfNull(device);
            ValidateRequiredDeviceId(device.Id);
            ValidateBoundedRequiredText(device.DisplayName, 512, "device display name");
            if (device.Nickname is { } nickname)
            {
                ValidateBoundedRequiredText(nickname, 64, "device nickname");
            }

            ValidateBoundedRequiredText(device.LayoutId, 80, "device layout identifier");
            ValidateBoundedRequiredText(device.KeyboardType, 128, "keyboard type");
        }

        foreach (var binding in snapshot.Bindings)
        {
            ArgumentNullException.ThrowIfNull(binding);
            ValidateBinding(binding);
        }

        if (snapshot.Automation is { } automation)
        {
            ValidateAutomationCatalog(automation);
        }

        if (snapshot.CapturedKey is { } capturedKey)
        {
            ValidateKeyEvent(capturedKey, "captured key");
        }

        if (snapshot.Diagnostics.LastKeyEvent is { } lastKeyEvent)
        {
            ValidateKeyEvent(lastKeyEvent, "last key event");
        }

        if (snapshot.Diagnostics.PressedKeys.Count > PipeProtocolConstants.MaximumPressedKeysPerSnapshot)
        {
            throw new InvalidDataException("The snapshot contains too many pressed keys.");
        }

        foreach (var pressedKey in snapshot.Diagnostics.PressedKeys)
        {
            ValidateKeyEvent(pressedKey, "pressed key");
            if (pressedKey.Transition != KeyTransitionDto.Down || pressedKey.IsRepeat)
            {
                throw new InvalidDataException("Pressed-key state must contain non-repeat key-down events only.");
            }
        }

        if (snapshot.Diagnostics.InputSequence < 0 ||
            snapshot.Diagnostics.LastNonRepeatKeyDownSequence < 0 ||
            snapshot.Diagnostics.LastNonRepeatKeyDownSequence > snapshot.Diagnostics.InputSequence)
        {
            throw new InvalidDataException("Input sequence values are invalid.");
        }

        if (snapshot.Diagnostics.LastNonRepeatKeyDown is { } lastNonRepeatKeyDown)
        {
            ValidateKeyEvent(lastNonRepeatKeyDown, "last non-repeat key-down");
            if (lastNonRepeatKeyDown.Transition != KeyTransitionDto.Down || lastNonRepeatKeyDown.IsRepeat)
            {
                throw new InvalidDataException("The last non-repeat key-down is invalid.");
            }
        }

        ValidateOptionalDiagnosticText(snapshot.Diagnostics.RecentError, "recent error");
        if (snapshot.Diagnostics.AgentProcessId <= 0)
        {
            throw new InvalidDataException("Agent process ID must be positive.");
        }

        if (snapshot.Diagnostics.QueueLength < 0)
        {
            throw new InvalidDataException("Queue length cannot be negative.");
        }

        if (snapshot.Diagnostics.DroppedInputEvents < 0)
        {
            throw new InvalidDataException("Dropped input event count cannot be negative.");
        }

        if (snapshot.Diagnostics.ActionQueueLength is < 0 or > PipeProtocolConstants.MaximumPendingActions)
        {
            throw new InvalidDataException("Action queue length is invalid.");
        }

        if (snapshot.Diagnostics.DroppedActions < 0)
        {
            throw new InvalidDataException("Dropped action count cannot be negative.");
        }

        if (snapshot.Diagnostics.LastActionResult is { } actionResult)
        {
            if (!Enum.IsDefined(actionResult.Status))
            {
                throw new InvalidDataException("The action result contains an invalid status.");
            }

            ValidateBoundedRequiredText(
                actionResult.Message,
                PipeProtocolConstants.MaximumDiagnosticTextLength,
                "action result message");
            ValidateOptionalDiagnosticText(actionResult.ErrorCode, "action result error code");
        }
    }

    private static void ValidateProfileMutation(AgentRequest request, bool requireLayer, bool requireName)
    {
        if (request.ProfileId.GetValueOrDefault() == Guid.Empty || request.ExpectedRevision is null or < 1)
        {
            throw new InvalidDataException("A profile mutation requires a profile and positive revision.");
        }

        if (requireLayer && request.LayerId.GetValueOrDefault() == Guid.Empty)
        {
            throw new InvalidDataException("A layer mutation requires a non-empty layer identifier.");
        }

        if (requireName)
        {
            ValidateAutomationName(request.Name);
        }
    }

    private static void ValidateAutomationName(string? name)
    {
        ValidateBoundedRequiredText(name, 64, "automation name");
        if (!string.Equals(name, name!.Trim(), StringComparison.Ordinal) || name.Any(char.IsControl))
        {
            throw new InvalidDataException("The automation name is invalid.");
        }
    }

    private static void ValidateAutomationCatalog(AutomationCatalogDto catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog.Profiles);
        if (catalog.SelectedProfileId == Guid.Empty || catalog.Profiles.Count is < 1 or > PipeProtocolConstants.MaximumAutomationProfiles)
        {
            throw new InvalidDataException("The automation-profile catalog is invalid.");
        }

        if (catalog.Profiles.Select(profile => profile.Id).Distinct().Count() != catalog.Profiles.Count ||
            !catalog.Profiles.Any(profile => profile.Id == catalog.SelectedProfileId))
        {
            throw new InvalidDataException("The automation-profile selection is invalid.");
        }

        foreach (var profile in catalog.Profiles)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentNullException.ThrowIfNull(profile.Layers);
            ValidateAutomationName(profile.Name);
            if (profile.Id == Guid.Empty || profile.Version != 1 || profile.Revision < 1 ||
                profile.Layers.Count is < 1 or > PipeProtocolConstants.MaximumAutomationLayers ||
                profile.Layers.Select(layer => layer.Id).Distinct().Count() != profile.Layers.Count ||
                !profile.Layers.Any(layer => layer.Id == profile.DefaultLayerId && layer.IsEnabled) ||
                !profile.Layers.Any(layer => layer.Id == profile.ActiveLayerId && layer.IsEnabled))
            {
                throw new InvalidDataException("An automation profile is invalid.");
            }

            foreach (var layer in profile.Layers)
            {
                ArgumentNullException.ThrowIfNull(layer);
                ValidateAutomationName(layer.Name);
                if (layer.Id == Guid.Empty || layer.BindingCount is < 0 or > PipeProtocolConstants.MaximumBindingsPerSnapshot)
                {
                    throw new InvalidDataException("An automation layer is invalid.");
                }
            }
        }
    }

    private static void ValidateBinding(BindingDto binding)
    {
        if (binding.Id == Guid.Empty)
        {
            throw new InvalidDataException("A binding identifier cannot be empty.");
        }

        ValidateRequiredDeviceId(binding.DeviceId);
        ArgumentNullException.ThrowIfNull(binding.Trigger);

        if (!Enum.IsDefined(binding.ActionKind))
        {
            throw new InvalidDataException("The binding contains an unsupported action kind.");
        }

        if (binding.ActionKind == BindingActionKindDto.Sequence)
        {
            if (binding.ExecutablePath is not null || binding.AudioFilePath is not null || binding.TextValue is not null ||
                binding.WebsiteUrl is not null || binding.MediaReferenceId is not null || binding.MediaKind is not null ||
                binding.SequenceActions is not { Count: >= 2 and <= PipeProtocolConstants.MaximumSequenceActions } sequenceActions)
            {
                throw new InvalidDataException("A sequence binding requires two to eight leaf actions and no root payload.");
            }

            var textActionCount = 0;
            var totalDelayMilliseconds = 0;
            for (var index = 0; index < sequenceActions.Count; index++)
            {
                var action = sequenceActions[index];
                ArgumentNullException.ThrowIfNull(action);
                if (action.ActionKind is BindingActionKindDto.Sequence or BindingActionKindDto.NotepadText ||
                    !Enum.IsDefined(action.ActionKind))
                {
                    throw new InvalidDataException("Nested, target-bound or unknown sequence actions are not permitted.");
                }

                ValidateLeafAction(
                    action.ActionKind,
                    action.ExecutablePath,
                    action.AudioFilePath,
                    action.TextValue,
                    action.DelayMilliseconds,
                    websiteUrl: null);
                if (action.ActionKind == BindingActionKindDto.Text)
                {
                    textActionCount++;
                    var isReviewedNotepadTextSequence =
                        sequenceActions.Count == 3 &&
                        index == 2 &&
                        sequenceActions[0].ActionKind == BindingActionKindDto.Notepad &&
                        sequenceActions[1].ActionKind == BindingActionKindDto.Delay;
                    if ((index != 0 && !isReviewedNotepadTextSequence) || textActionCount > 1)
                    {
                        throw new InvalidDataException(
                            "A sequence text action requires the first position or the reviewed Notepad-delay-text shape.");
                    }
                }

                if (action.ActionKind == BindingActionKindDto.Delay)
                {
                    totalDelayMilliseconds += action.DelayMilliseconds!.Value;
                    if (totalDelayMilliseconds > PipeProtocolConstants.MaximumSequenceDelayMilliseconds)
                    {
                        throw new InvalidDataException("The combined sequence delay is too long.");
                    }
                }
            }
        }
        else
        {
            if (binding.SequenceActions is not null)
            {
                throw new InvalidDataException("A leaf binding cannot contain sequence actions.");
            }

            if (binding.ActionKind == BindingActionKindDto.Delay)
            {
                throw new InvalidDataException("A delay is permitted inside a sequence only.");
            }

            if (binding.ActionKind == BindingActionKindDto.ControlledMedia)
            {
                ValidateControlledMedia(binding);
            }
            else
            {
                if (binding.MediaReferenceId is not null || binding.MediaKind is not null)
                {
                    throw new InvalidDataException(
                        "Only a controlled-media action may contain a media reference.");
                }

                ValidateLeafAction(
                    binding.ActionKind,
                    binding.ExecutablePath,
                    binding.AudioFilePath,
                    binding.TextValue,
                    delayMilliseconds: null,
                    websiteUrl: binding.WebsiteUrl);
            }
        }

        if (!Enum.IsDefined(binding.Trigger.Transition))
        {
            throw new InvalidDataException("The binding contains an invalid key transition.");
        }

        if (binding.Trigger.ScanCode == 0 || binding.Trigger.VirtualKey == 0)
        {
            throw new InvalidDataException("The binding contains an invalid physical key code.");
        }

        if (binding.AllowRepeat)
        {
            throw new InvalidDataException("Repeat-enabled bindings are not permitted.");
        }

        ValidateModifiers(binding.Trigger.Modifiers, "binding");
    }

    private static void ValidateControlledMedia(BindingDto binding)
    {
        if (binding.ExecutablePath is not null || binding.AudioFilePath is not null ||
            binding.TextValue is not null || binding.WebsiteUrl is not null ||
            binding.SequenceActions is not null || binding.MediaKind is null ||
            !Enum.IsDefined(binding.MediaKind.Value))
        {
            throw new InvalidDataException("The controlled-media payload is invalid.");
        }

        ValidateBoundedRequiredText(
            binding.MediaReferenceId,
            PipeProtocolConstants.MaximumAutomationReferenceLength,
            "controlled media reference");
        var expectedPrefix = binding.MediaKind == LocalMediaKindDto.Audio ? "aud_" : "vid_";
        if (binding.MediaReferenceId!.Length != 36 ||
            !binding.MediaReferenceId.StartsWith(expectedPrefix, StringComparison.Ordinal) ||
            !binding.MediaReferenceId[4..].All(character =>
                character is >= '0' and <= '9' or >= 'a' and <= 'f'))
        {
            throw new InvalidDataException(
                "The controlled media reference does not match its kind.");
        }
    }

    private static void ValidateLeafAction(
        BindingActionKindDto actionKind,
        string? executablePath,
        string? audioFilePath,
        string? textValue,
        int? delayMilliseconds,
        string? websiteUrl)
    {
        if (actionKind == BindingActionKindDto.Notepad)
        {
            if (executablePath is not null || audioFilePath is not null || textValue is not null ||
                delayMilliseconds is not null || websiteUrl is not null)
            {
                throw new InvalidDataException("The built-in Notepad action cannot override its executable path.");
            }
        }
        else if (actionKind == BindingActionKindDto.Application)
        {
            ValidateApprovedExecutablePath(executablePath);
            if (audioFilePath is not null || textValue is not null || delayMilliseconds is not null || websiteUrl is not null)
            {
                throw new InvalidDataException("An application action cannot contain an audio path.");
            }
        }
        else if (actionKind == BindingActionKindDto.Audio)
        {
            ValidateApprovedAudioFilePath(audioFilePath);
            if (executablePath is not null || textValue is not null || delayMilliseconds is not null || websiteUrl is not null)
            {
                throw new InvalidDataException("An audio action cannot contain an executable path.");
            }
        }
        else if (actionKind is BindingActionKindDto.Text or BindingActionKindDto.NotepadText)
        {
            ValidateBoundedRequiredText(textValue, 500, "approved text value");
            if (textValue!.Any(char.IsControl) || executablePath is not null || audioFilePath is not null ||
                delayMilliseconds is not null || websiteUrl is not null)
            {
                throw new InvalidDataException("The reviewed text action payload is invalid.");
            }
        }
        else if (actionKind == BindingActionKindDto.Delay)
        {
            if (delayMilliseconds is < PipeProtocolConstants.MinimumDelayMilliseconds or
                    > PipeProtocolConstants.MaximumDelayMilliseconds ||
                executablePath is not null || audioFilePath is not null || textValue is not null || websiteUrl is not null)
            {
                throw new InvalidDataException("The delay action payload is invalid.");
            }
        }
        else if (actionKind == BindingActionKindDto.Website)
        {
            ValidateApprovedWebsiteUrl(websiteUrl);
            if (executablePath is not null || audioFilePath is not null || textValue is not null ||
                delayMilliseconds is not null)
            {
                throw new InvalidDataException("A website action cannot contain another action payload.");
            }
        }
        else
        {
            throw new InvalidDataException("The action kind is not a supported leaf action.");
        }
    }

    private static void ValidateApprovedExecutablePath(string? executablePath)
    {
        ValidateBoundedRequiredText(
            executablePath,
            PipeProtocolConstants.MaximumExecutablePathLength,
            "approved executable path");
        var approvedPath = executablePath!;

        if (!Path.IsPathFullyQualified(approvedPath) ||
            approvedPath.StartsWith(@"\\", StringComparison.Ordinal) ||
            !string.Equals(Path.GetExtension(approvedPath), ".exe", StringComparison.OrdinalIgnoreCase) ||
            approvedPath.Any(char.IsControl))
        {
            throw new InvalidDataException("The approved executable path must identify a local executable file.");
        }

        var executableName = Path.GetFileName(approvedPath);
        if (executableName.Equals("cmd.exe", StringComparison.OrdinalIgnoreCase) ||
            executableName.Equals("powershell.exe", StringComparison.OrdinalIgnoreCase) ||
            executableName.Equals("pwsh.exe", StringComparison.OrdinalIgnoreCase) ||
            executableName.Equals("wscript.exe", StringComparison.OrdinalIgnoreCase) ||
            executableName.Equals("cscript.exe", StringComparison.OrdinalIgnoreCase) ||
            executableName.Equals("mshta.exe", StringComparison.OrdinalIgnoreCase) ||
            executableName.Equals("rundll32.exe", StringComparison.OrdinalIgnoreCase) ||
            executableName.Equals("regsvr32.exe", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Command interpreters and script hosts cannot be assigned to a key.");
        }
    }

    private static void ValidateApprovedAudioFilePath(string? audioFilePath)
    {
        ValidateBoundedRequiredText(
            audioFilePath,
            PipeProtocolConstants.MaximumExecutablePathLength,
            "approved audio file path");
        var approvedPath = audioFilePath!;
        var extension = Path.GetExtension(approvedPath);
        if (!Path.IsPathFullyQualified(approvedPath) ||
            approvedPath.StartsWith(@"\\", StringComparison.Ordinal) ||
            approvedPath.Any(char.IsControl) ||
            (!extension.Equals(".wav", StringComparison.OrdinalIgnoreCase) &&
             !extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase) &&
             !extension.Equals(".wma", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidDataException("The approved audio path must identify a supported local audio file.");
        }
    }

    private static void ValidateApprovedWebsiteUrl(string? websiteUrl)
    {
        ValidateBoundedRequiredText(
            websiteUrl,
            PipeProtocolConstants.MaximumWebsiteUrlLength,
            "approved website URL");
        if (websiteUrl!.Any(char.IsControl) ||
            !Uri.TryCreate(websiteUrl, UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(uri.Host) ||
            !string.IsNullOrEmpty(uri.UserInfo) ||
            Uri.CheckHostName(uri.Host) == UriHostNameType.Unknown ||
            !string.Equals(uri.AbsoluteUri, websiteUrl, StringComparison.Ordinal))
        {
            throw new InvalidDataException("The website URL must be normalized HTTPS without credentials.");
        }
    }

    private static void ValidateKeyEvent(NormalizedKeyEventDto keyEvent, string fieldName)
    {
        ValidateRequiredDeviceId(keyEvent.DeviceId);
        if (!Enum.IsDefined(keyEvent.Transition))
        {
            throw new InvalidDataException($"The {fieldName} contains an invalid transition.");
        }

        ValidateModifiers(keyEvent.Modifiers, fieldName);
    }

    private static void ValidateModifiers(KeyModifiersDto modifiers, string fieldName)
    {
        const KeyModifiersDto knownModifiers =
            KeyModifiersDto.Shift |
            KeyModifiersDto.Control |
            KeyModifiersDto.Alt |
            KeyModifiersDto.Windows |
            KeyModifiersDto.NumLock;

        if ((modifiers & ~knownModifiers) != KeyModifiersDto.None)
        {
            throw new InvalidDataException($"The {fieldName} contains unknown modifier flags.");
        }
    }

    private static void ValidateRequiredDeviceId(string? deviceId) =>
        ValidateBoundedRequiredText(
            deviceId,
            PipeProtocolConstants.MaximumDeviceIdLength,
            "device identifier");

    private static void ValidateOptionalDiagnosticText(string? value, string fieldName)
    {
        if (value is not null && value.Length > PipeProtocolConstants.MaximumDiagnosticTextLength)
        {
            throw new InvalidDataException($"The {fieldName} is too long.");
        }
    }

    private static void ValidateBoundedRequiredText(string? value, int maximumLength, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maximumLength)
        {
            throw new InvalidDataException($"The {fieldName} is missing or too long.");
        }
    }
}
