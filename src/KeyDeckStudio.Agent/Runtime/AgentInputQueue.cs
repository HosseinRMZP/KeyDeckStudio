using System.Threading.Channels;
using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Agent.Runtime;

internal sealed class AgentInputQueue
{
    private const int Capacity = 512;

    public AgentInputQueue()
    {
        Channel = System.Threading.Channels.Channel.CreateBounded<NormalizedKeyEvent>(
            new BoundedChannelOptions(Capacity)
            {
                AllowSynchronousContinuations = false,
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false,
            });
    }

    public Channel<NormalizedKeyEvent> Channel { get; }

    public int Count => Channel.Reader.CanCount ? Channel.Reader.Count : 0;
}
