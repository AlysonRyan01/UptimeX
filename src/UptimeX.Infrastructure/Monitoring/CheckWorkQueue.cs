using System.Threading.Channels;
using UptimeX.Application.Abstractions;

namespace UptimeX.Infrastructure.Monitoring;

/// <summary>Fila limitada em processo; as vagas contam itens enfileirados e em execução.</summary>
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

    /// <summary>Chamado pelo worker ao terminar um item.</summary>
    public void Complete() => Interlocked.Decrement(ref _outstanding);
}
