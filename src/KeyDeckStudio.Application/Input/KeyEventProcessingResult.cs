using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Runtime;

namespace KeyDeckStudio.Application.Input;

/// <summary>
/// Reports the bounded outcome of processing one normalized key event.
/// </summary>
/// <param name="Outcome">Processing outcome.</param>
/// <param name="BindingId">Matched binding identifier, if any.</param>
/// <param name="ActionResult">Action result, if an action completed.</param>
/// <param name="OperatingMode">Resulting operating mode when the emergency shortcut was handled.</param>
public sealed record KeyEventProcessingResult(
    KeyEventProcessingOutcome Outcome,
    Guid? BindingId = null,
    ActionExecutionResult? ActionResult = null,
    GlobalOperatingMode? OperatingMode = null);
