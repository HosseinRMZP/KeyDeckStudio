using System.Threading.Channels;
using KeyDeckStudio.Application.Abstractions;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Runtime;

namespace KeyDeckStudio.Agent.Runtime;

internal sealed class AgentActionQueue : IActionScheduler, IDisposable
{
    internal const int Capacity = 64;

    private readonly object gate = new();
    private readonly IRuntimeStateStore runtimeState;
    private readonly Channel<ScheduledBindingAction> channel;
    private CancellationTokenSource? activeCancellation;
    private long generation;
    private long droppedCount;
    private bool isDisposed;

    public AgentActionQueue(IRuntimeStateStore runtimeState)
    {
        this.runtimeState = runtimeState;
        channel = Channel.CreateBounded<ScheduledBindingAction>(
            new BoundedChannelOptions(Capacity)
            {
                AllowSynchronousContinuations = false,
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false,
            });
        runtimeState.ModeChanged += OnModeChanged;
    }

    public int Count => channel.Reader.CanCount ? channel.Reader.Count : 0;

    public long DroppedCount => Interlocked.Read(ref droppedCount);

    public ChannelReader<ScheduledBindingAction> Reader => channel.Reader;

    /// <summary>Invalidates queued and active work after an atomic profile/layer change.</summary>
    internal void InvalidateConfiguration()
    {
        CancellationTokenSource? cancellation;
        lock (gate)
        {
            if (isDisposed)
            {
                return;
            }

            generation++;
            cancellation = activeCancellation;
        }

        cancellation?.Cancel();
    }

    public bool TrySchedule(Guid bindingId, BindingAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (bindingId == Guid.Empty || runtimeState.GetSnapshot().Mode != GlobalOperatingMode.Enabled)
        {
            return false;
        }

        long currentGeneration;
        lock (gate)
        {
            if (isDisposed)
            {
                return false;
            }

            currentGeneration = generation;
        }

        if (channel.Writer.TryWrite(new ScheduledBindingAction(bindingId, action, currentGeneration)))
        {
            return true;
        }

        Interlocked.Increment(ref droppedCount);
        return false;
    }

    public CancellationTokenSource? TryBeginExecution(
        ScheduledBindingAction scheduled,
        CancellationToken stoppingToken)
    {
        lock (gate)
        {
            if (isDisposed || scheduled.Generation != generation ||
                runtimeState.GetSnapshot().Mode != GlobalOperatingMode.Enabled)
            {
                return null;
            }

            activeCancellation = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            return activeCancellation;
        }
    }

    public void CompleteExecution(CancellationTokenSource cancellation)
    {
        lock (gate)
        {
            if (ReferenceEquals(activeCancellation, cancellation))
            {
                activeCancellation = null;
            }
        }

        cancellation.Dispose();
    }

    public void Dispose()
    {
        CancellationTokenSource? cancellation;
        lock (gate)
        {
            if (isDisposed)
            {
                return;
            }

            isDisposed = true;
            generation++;
            cancellation = activeCancellation;
            channel.Writer.TryComplete();
        }

        runtimeState.ModeChanged -= OnModeChanged;
        cancellation?.Cancel();
    }

    private void OnModeChanged(GlobalOperatingMode mode)
    {
        if (mode == GlobalOperatingMode.Enabled)
        {
            return;
        }

        InvalidateConfiguration();
    }
}
