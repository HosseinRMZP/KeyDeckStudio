using KeyDeckStudio.Core.Actions;

namespace KeyDeckStudio.Agent.Runtime;

internal sealed record ScheduledBindingAction(
    Guid BindingId,
    BindingAction Action,
    long Generation);
