namespace UptimeX.Application.Abstractions;

public interface INotificationQueue
{
    Task PublishAsync(Guid notificationId, CancellationToken cancellationToken = default);
}
