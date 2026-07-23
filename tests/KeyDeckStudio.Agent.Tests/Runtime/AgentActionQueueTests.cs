using KeyDeckStudio.Agent.Runtime;
using KeyDeckStudio.Application.Runtime;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Runtime;

namespace KeyDeckStudio.Agent.Tests.Runtime;

public sealed class AgentActionQueueTests
{
    [Fact]
    public void FullQueueRejectsNewActionAndCountsDrop()
    {
        var state = new InMemoryRuntimeStateStore();
        using var queue = new AgentActionQueue(state);

        for (var index = 0; index < AgentActionQueue.Capacity; index++)
        {
            Assert.True(queue.TrySchedule(Guid.NewGuid(), LaunchApplicationAction.CreateNotepad()));
        }

        Assert.False(queue.TrySchedule(Guid.NewGuid(), LaunchApplicationAction.CreateNotepad()));
        Assert.Equal(AgentActionQueue.Capacity, queue.Count);
        Assert.Equal(1, queue.DroppedCount);
    }

    [Fact]
    public void DisabledModeInvalidatesAlreadyQueuedActions()
    {
        var state = new InMemoryRuntimeStateStore();
        using var queue = new AgentActionQueue(state);
        Assert.True(queue.TrySchedule(Guid.NewGuid(), LaunchApplicationAction.CreateNotepad()));
        Assert.True(queue.Reader.TryRead(out var scheduled));

        state.SetMode(GlobalOperatingMode.Disabled);

        Assert.Null(queue.TryBeginExecution(scheduled, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void PausedModeCancelsActiveAction()
    {
        var state = new InMemoryRuntimeStateStore();
        using var queue = new AgentActionQueue(state);
        Assert.True(queue.TrySchedule(Guid.NewGuid(), new DelayAction(5_000)));
        Assert.True(queue.Reader.TryRead(out var scheduled));
        var cancellation = Assert.IsAssignableFrom<CancellationTokenSource>(
            queue.TryBeginExecution(scheduled, TestContext.Current.CancellationToken));

        state.SetMode(GlobalOperatingMode.Paused);

        Assert.True(cancellation.IsCancellationRequested);
        queue.CompleteExecution(cancellation);
    }

    [Fact]
    public void ConfigurationChangeInvalidatesQueuedAndActiveActions()
    {
        var state = new InMemoryRuntimeStateStore();
        using var queue = new AgentActionQueue(state);
        Assert.True(queue.TrySchedule(Guid.NewGuid(), new DelayAction(5_000)));
        Assert.True(queue.Reader.TryRead(out var activeScheduled));
        var cancellation = Assert.IsAssignableFrom<CancellationTokenSource>(
            queue.TryBeginExecution(activeScheduled, TestContext.Current.CancellationToken));
        Assert.True(queue.TrySchedule(Guid.NewGuid(), LaunchApplicationAction.CreateNotepad()));
        Assert.True(queue.Reader.TryRead(out var queuedScheduled));

        queue.InvalidateConfiguration();

        Assert.True(cancellation.IsCancellationRequested);
        Assert.Null(queue.TryBeginExecution(queuedScheduled, TestContext.Current.CancellationToken));
        queue.CompleteExecution(cancellation);
    }
}
