using System.Diagnostics;
using UptimeX.Application.Abstractions;
using UptimeX.Domain.Enums;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Monitoring;

/// <summary>Reivindica endpoints vencidos e os entrega à fila dos workers.</summary>
public sealed class CheckDispatcher(
    IEndpointHealthRepository healthRepository,
    ICheckQueue queue,
    TimeProvider timeProvider,
    MonitoringOptions options)
{
    private static readonly TimeSpan CapacityPollInterval = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// Uma passada do despachante. Se houver mais endpoints vencidos do que vagas na fila, continua
    /// reivindicando conforme os workers liberam vagas, dentro de um orçamento menor que o intervalo
    /// do job; o excedente fica para a próxima passada.
    /// </summary>
    public async Task<int> DispatchAsync(CancellationToken cancellationToken = default)
    {
        var budget = TimeSpan.FromSeconds(Math.Max(0, options.DispatchIntervalSeconds - 1));
        var clock = Stopwatch.StartNew();
        var enqueued = 0;

        while (!cancellationToken.IsCancellationRequested)
        {
            var free = queue.FreeCapacity;
            if (free <= 0)
            {
                if (enqueued == 0 || clock.Elapsed >= budget)
                {
                    break;
                }

                await Task.Delay(CapacityPollInterval, cancellationToken);
                continue;
            }

            var claimed = await healthRepository.ClaimDueAsync(
                timeProvider.GetUtcNow(),
                free,
                options.LeaseGraceSeconds,
                cancellationToken);

            foreach (var item in claimed)
            {
                if (queue.TryEnqueue(new CheckWork(item.EndpointId, item.TenantId, item.LeaseToken, CheckOrigin.Automatic)))
                {
                    enqueued++;
                }
            }

            // Menos itens do que vagas: não há mais vencidos. Sem orçamento: encerra a passada.
            if (claimed.Count < free || clock.Elapsed >= budget)
            {
                break;
            }
        }

        return enqueued;
    }
}
