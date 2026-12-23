using Microsoft.Extensions.Logging;
using UptimeX.Application.Abstractions;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Notifications;

/// <summary>Esvazia o outbox: publica na fila os avisos pendentes e vencidos.</summary>
public sealed class NotificationPublisher(
    INotificationRepository notificationRepository,
    INotificationQueue queue,
    TimeProvider timeProvider,
    NotificationSettings settings,
    ILogger<NotificationPublisher>? logger = null)
{
    public const int BatchSize = 100;
    private const int MaxBatchesPerRun = 50;

    /// <summary>Publica o que estiver vencido e devolve a quantidade publicada.</summary>
    public async Task<int> PublishPendingAsync(CancellationToken cancellationToken = default)
    {
        var total = 0;
        for (var batch = 0; batch < MaxBatchesPerRun; batch++)
        {
            var now = timeProvider.GetUtcNow();
            var ids = await notificationRepository.ClaimPublishableAsync(
                now,
                now - settings.RepublishAfter,
                BatchSize,
                cancellationToken);
            if (ids.Count == 0)
            {
                break;
            }

            var published = 0;
            try
            {
                foreach (var id in ids)
                {
                    await queue.PublishAsync(id, cancellationToken);
                    published++;
                    logger?.LogInformation("NotificationPublished notification {NotificationId}", id);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Fila indisponível: devolve a reserva do que não saiu; o próximo ciclo tenta de novo.
                await notificationRepository.ReleaseClaimAsync(ids.Skip(published).ToList(), CancellationToken.None);
                logger?.LogWarning("NotificationPublishFailed ({ExceptionType})", exception.GetType().Name);
                total += published;
                return total;
            }

            total += published;
            if (ids.Count < BatchSize)
            {
                break;
            }
        }

        return total;
    }
}
