using Microsoft.Extensions.Logging;
using Quartz;
using UptimeX.Application.Notifications;

namespace UptimeX.Infrastructure.Monitoring.Jobs;

/// <summary>Publica na fila os avisos pendentes (outbox). Falhas são registradas e tentadas de novo no próximo ciclo.</summary>
[DisallowConcurrentExecution]
public sealed class PublishNotificationsJob(NotificationPublisher publisher, ILogger<PublishNotificationsJob> logger) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        try
        {
            await publisher.PublishPendingAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError("PublishError ({ExceptionType})", exception.GetType().Name);
        }
    }
}
