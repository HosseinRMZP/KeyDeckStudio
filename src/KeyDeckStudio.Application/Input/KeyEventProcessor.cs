using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Core.Runtime;

namespace KeyDeckStudio.Application.Input;

/// <summary>
/// Applies capture, emergency, device-routing, repeat, and mode rules before launching actions.
/// </summary>
public sealed class KeyEventProcessor
{
    /// <summary>Maximum bindings evaluated for one device event.</summary>
    public const int MaximumBindingsPerDevice = 256;

    private readonly IBindingRepository _bindingRepository;
    private readonly IActionScheduler _actionScheduler;
    private readonly IRuntimeStateStore _runtimeState;
    private readonly EmergencyShortcutDetector _emergencyShortcutDetector;

    /// <summary>
    /// Initializes the Phase 1 event processor.
    /// </summary>
    /// <param name="bindingRepository">Binding persistence abstraction.</param>
    /// <param name="actionScheduler">Bounded background action scheduler.</param>
    /// <param name="runtimeState">Thread-safe runtime state.</param>
    /// <param name="emergencyShortcutDetector">Fixed emergency shortcut detector.</param>
    public KeyEventProcessor(
        IBindingRepository bindingRepository,
        IActionScheduler actionScheduler,
        IRuntimeStateStore runtimeState,
        EmergencyShortcutDetector emergencyShortcutDetector)
    {
        ArgumentNullException.ThrowIfNull(bindingRepository);
        ArgumentNullException.ThrowIfNull(actionScheduler);
        ArgumentNullException.ThrowIfNull(runtimeState);
        ArgumentNullException.ThrowIfNull(emergencyShortcutDetector);

        _bindingRepository = bindingRepository;
        _actionScheduler = actionScheduler;
        _runtimeState = runtimeState;
        _emergencyShortcutDetector = emergencyShortcutDetector;
    }

    /// <summary>
    /// Processes one normalized event without retaining keyboard history.
    /// </summary>
    /// <param name="keyEvent">Event to process.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A bounded processing result.</returns>
    public async Task<KeyEventProcessingResult> ProcessAsync(
        NormalizedKeyEvent keyEvent,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyEvent.DeviceId);
        cancellationToken.ThrowIfCancellationRequested();

        _runtimeState.ObserveKeyEvent(keyEvent);

        if (_emergencyShortcutDetector.IsEmergencyShortcut(keyEvent))
        {
            var resultingMode = _runtimeState.ToggleEmergencyMode();
            return new KeyEventProcessingResult(
                KeyEventProcessingOutcome.EmergencyModeChanged,
                OperatingMode: resultingMode);
        }

        if (_runtimeState.TryCompleteCapture(keyEvent))
        {
            return new KeyEventProcessingResult(KeyEventProcessingOutcome.Captured);
        }

        var snapshot = _runtimeState.GetSnapshot();
        if (snapshot.Mode != GlobalOperatingMode.Enabled)
        {
            return new KeyEventProcessingResult(KeyEventProcessingOutcome.IgnoredByMode);
        }

        if (!string.Equals(snapshot.SelectedDeviceId, keyEvent.DeviceId, StringComparison.Ordinal))
        {
            return new KeyEventProcessingResult(KeyEventProcessingOutcome.IgnoredByDeviceSelection);
        }

        var bindings = await _bindingRepository.GetForDeviceAsync(
            keyEvent.DeviceId,
            MaximumBindingsPerDevice,
            cancellationToken);

        KeyBinding? repeatSuppressedBinding = null;

        foreach (var binding in bindings.Take(MaximumBindingsPerDevice))
        {
            if (!binding.Matches(keyEvent))
            {
                continue;
            }

            if (keyEvent.IsRepeat && !binding.AllowRepeat)
            {
                repeatSuppressedBinding ??= binding;
                continue;
            }

            if (_runtimeState.GetSnapshot().Mode != GlobalOperatingMode.Enabled)
            {
                return new KeyEventProcessingResult(KeyEventProcessingOutcome.IgnoredByMode);
            }

            if (_actionScheduler.TrySchedule(binding.Id, binding.Action))
            {
                return new KeyEventProcessingResult(
                    KeyEventProcessingOutcome.ActionScheduled,
                    binding.Id);
            }

            var rejected = ActionExecutionResult.Failure(
                "action_queue_full",
                "The bounded action queue is full; the action was not scheduled.");
            _runtimeState.RecordActionResult(rejected);
            return new KeyEventProcessingResult(
                KeyEventProcessingOutcome.ActionQueueFull,
                binding.Id,
                rejected);
        }

        return repeatSuppressedBinding is null
            ? new KeyEventProcessingResult(KeyEventProcessingOutcome.NoBinding)
            : new KeyEventProcessingResult(
                KeyEventProcessingOutcome.IgnoredRepeat,
                repeatSuppressedBinding.Id);
    }
}
