using KeyDeckStudio.Core.Actions;

namespace KeyDeckStudio.Application.Abstractions;

/// <summary>Schedules reviewed actions for bounded background execution.</summary>
public interface IActionScheduler
{
    /// <summary>Attempts to enqueue one binding action without blocking input processing.</summary>
    /// <param name="bindingId">Binding that matched the physical input event.</param>
    /// <param name="action">Reviewed action to execute.</param>
    /// <returns><see langword="true"/> when accepted by the bounded queue.</returns>
    bool TrySchedule(Guid bindingId, BindingAction action);
}
