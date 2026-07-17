using System.Threading.Channels;
using KeyDeckStudio.Core.Input;

namespace KeyDeckStudio.Application.Input;

/// <summary>
/// Implements a fixed-capacity, nonblocking-producer key event buffer.
/// </summary>
public sealed class BoundedKeyEventBuffer : IKeyEventBuffer
{
    /// <summary>Largest permitted buffer capacity.</summary>
    public const int MaximumCapacity = 4_096;

    private readonly Channel<NormalizedKeyEvent> _channel;

    /// <summary>
    /// Initializes a bounded event buffer.
    /// </summary>
    /// <param name="capacity">Fixed event capacity.</param>
    public BoundedKeyEventBuffer(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(capacity, MaximumCapacity);

        Capacity = capacity;
        _channel = Channel.CreateBounded<NormalizedKeyEvent>(new BoundedChannelOptions(capacity)
        {
            AllowSynchronousContinuations = false,
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false,
        });
    }

    /// <inheritdoc />
    public int Capacity { get; }

    /// <inheritdoc />
    public bool TryEnqueue(NormalizedKeyEvent keyEvent) => _channel.Writer.TryWrite(keyEvent);

    /// <inheritdoc />
    public ValueTask<NormalizedKeyEvent> DequeueAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAsync(cancellationToken);
}
