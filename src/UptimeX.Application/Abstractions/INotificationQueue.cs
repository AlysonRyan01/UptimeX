namespace UptimeX.Application.Abstractions;

/// <summary>Fila de transporte dos avisos (RabbitMQ). Só carrega o id; o estado vive no banco.</summary>
public interface INotificationQueue
{
    Task PublishAsync(Guid notificationId, CancellationToken cancellationToken = default);
}
