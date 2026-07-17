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
                break;
            case AgentRequestKind.DeleteBinding:
                RejectUnexpectedPayload(request, allowBindingId: true);
                if (request.BindingId.GetValueOrDefault() == Guid.Empty)
                {
                    throw new InvalidDataException("DeleteBinding requires a non-empty binding identifier.");
                }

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
        bool allowBindingId = false)
    {
        if ((!allowMode && request.Mode is not null) ||
            (!allowDeviceId && request.DeviceId is not null) ||
            (!allowBinding && request.Binding is not null) ||
            (!allowBindingId && request.BindingId is not null))
        {
            throw new InvalidDataException("The request contains a payload that is not valid for its operation.");
        }
    }

    private static void ValidateSnapshot(AgentSnapshotDto snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot.Devices);
        ArgumentNullException.ThrowIfNull(snapshot.Bindings);
        ArgumentNullException.ThrowIfNull(snapshot.Diagnostics);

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

        if (snapshot.SelectedDeviceId is not null)
        {
            ValidateRequiredDeviceId(snapshot.SelectedDeviceId);
        }

        foreach (var device in snapshot.Devices)
        {
            ArgumentNullException.ThrowIfNull(device);
            ValidateRequiredDeviceId(device.Id);
            ValidateBoundedRequiredText(device.DisplayName, 512, "device display name");
            ValidateBoundedRequiredText(device.KeyboardType, 128, "keyboard type");
        }

        foreach (var binding in snapshot.Bindings)
        {
            ArgumentNullException.ThrowIfNull(binding);
            ValidateBinding(binding);
        }

        if (snapshot.CapturedKey is { } capturedKey)
        {
            ValidateKeyEvent(capturedKey, "captured key");
        }

        if (snapshot.Diagnostics.LastKeyEvent is { } lastKeyEvent)
        {
            ValidateKeyEvent(lastKeyEvent, "last key event");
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

    private static void ValidateBinding(BindingDto binding)
    {
        if (binding.Id == Guid.Empty)
        {
            throw new InvalidDataException("A binding identifier cannot be empty.");
        }

        ValidateRequiredDeviceId(binding.DeviceId);
        ArgumentNullException.ThrowIfNull(binding.Trigger);

        if (!Enum.IsDefined(binding.ActionKind) || binding.ActionKind != BindingActionKindDto.Notepad)
        {
            throw new InvalidDataException("The Phase 1 contract only permits the Notepad action.");
        }

        if (!Enum.IsDefined(binding.Trigger.Transition))
        {
            throw new InvalidDataException("The binding contains an invalid key transition.");
        }

        ValidateModifiers(binding.Trigger.Modifiers, "binding");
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
