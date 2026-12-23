using UptimeX.Application.Abstractions;
using UptimeX.Application.Notifications.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Notifications.Queries.GetPreferences;

/// <summary>Preferências do usuário autenticado; sem registro, vale o padrão (avisos ligados, nada silenciado).</summary>
public sealed class GetPreferencesHandler(
    INotificationPreferenceRepository preferenceRepository,
    ICurrentUser currentUser)
{
    public async Task<Result<NotificationPreferencesDto>> HandleAsync(CancellationToken cancellationToken = default)
    {
        var preference = await preferenceRepository.GetAsync(currentUser.TenantId, currentUser.UserId, cancellationToken);
        var muted = await preferenceRepository.GetMutedEndpointIdsAsync(currentUser.TenantId, currentUser.UserId, cancellationToken);
        return Result.Success(new NotificationPreferencesDto(preference?.IncidentAlertsEnabled ?? true, muted));
    }
}
