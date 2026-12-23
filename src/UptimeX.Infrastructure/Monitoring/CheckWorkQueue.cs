using System.Threading.Channels;
using UptimeX.Application.Abstractions;

namespace UptimeX.Infrastructure.Monitoring;

public sealed class CheckWorkQueue(int capacity) : ICheckQueue
{
    private readonly Channel<CheckWork> _channel = Channel.CreateBounded<CheckWork>(
        new BoundedChannelOptions(capacity)
        {
            SingleWriter = false,
            SingleReader = false,
            FullMode = BoundedChannelFullMode.Wait
        });

    private int _outstanding;

    public ChannelReader<CheckWork> Reader => _channel.Reader;

    public int FreeCapacity => Math.Max(0, capacity - Volatile.Read(ref _outstanding));

    public bool TryEnqueue(CheckWork work)
    {
        if (Interlocked.Increment(ref _outstanding) > capacity)
        {
            Interlocked.Decrement(ref _outstanding);
            return false;
        }

        if (_channel.Writer.TryWrite(work))
        {
            return true;
        }

        Interlocked.Decrement(ref _outstanding);
        return false;
    }

    public void Complete() => Interlocked.Decrement(ref _outstanding);
}
