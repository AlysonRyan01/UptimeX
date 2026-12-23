using UptimeX.Application.Abstractions;
using UptimeX.Application.Notifications.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Notifications.Queries.ListIncidentNotifications;

/// <summary>Avisos de um incidente. Incidente alheio ou inexistente → NotFound idêntico.</summary>
public sealed class ListIncidentNotificationsHandler(
    IIncidentRepository incidentRepository,
    INotificationRepository notificationRepository,
    ICurrentUser currentUser)
{
    public async Task<Result<NotificationListDto>> HandleAsync(Guid incidentId, CancellationToken cancellationToken = default)
    {
        var incident = await incidentRepository.GetByIdAsync(currentUser.TenantId, incidentId, cancellationToken);
        if (incident is null)
        {
            return Result.Failure<NotificationListDto>(Error.NotFound());
        }

        var views = await notificationRepository.ListByIncidentAsync(currentUser.TenantId, incidentId, cancellationToken);
        return Result.Success(new NotificationListDto(views.Select(NotificationDto.FromView).ToList()));
    }
}
