using Microsoft.Extensions.Logging;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Notifications;

/// <summary>
/// Decide quem será avisado e grava as linhas de aviso na mesma unidade de trabalho do incidente.
/// Não envia nada: o envio é feito depois, pela fila.
/// </summary>
public sealed class NotificationPlanner(
    INotificationRepository notificationRepository,
    ILogger<NotificationPlanner>? logger = null)
{
    /// <summary>Um aviso de abertura para cada usuário elegível (avisos ligados e endpoint não silenciado).</summary>
    public async Task<int> OnIncidentOpenedAsync(
        Incident incident,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var recipients = await notificationRepository.GetEligibleRecipientIdsAsync(
            incident.TenantId,
            incident.EndpointId,
            cancellationToken);

        foreach (var userId in recipients)
        {
            notificationRepository.Add(
                Notification.Create(incident.TenantId, incident.Id, userId, NotificationKind.Open, now));
        }

        logger?.LogInformation(
            "NotificationPlanned incident {IncidentId} kind {Kind} count {Count}",
            incident.Id,
            NotificationKind.Open,
            recipients.Count);
        return recipients.Count;
    }

    /// <summary>
    /// Aviso de resolução apenas para quem recebeu a abertura. Reativação e exclusão do endpoint não avisam.
    /// </summary>
    public async Task<int> OnIncidentResolvedAsync(
        Incident incident,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        if (!NotifiesOnResolution(incident))
        {
            return 0;
        }

        var recipients = await notificationRepository.GetSentOpenRecipientIdsAsync(
            incident.TenantId,
            incident.Id,
            cancellationToken);

        foreach (var userId in recipients)
        {
            notificationRepository.Add(
                Notification.Create(incident.TenantId, incident.Id, userId, NotificationKind.Resolution, now));
        }

        logger?.LogInformation(
            "NotificationPlanned incident {IncidentId} kind {Kind} count {Count}",
            incident.Id,
            NotificationKind.Resolution,
            recipients.Count);
        return recipients.Count;
    }

    /// <summary>Aviso de resolução para um único usuário (abertura enviada depois de o incidente já ter fechado).</summary>
    public void PlanResolutionFor(Incident incident, Guid userId, DateTimeOffset now)
    {
        if (!NotifiesOnResolution(incident))
        {
            return;
        }

        notificationRepository.Add(
            Notification.Create(incident.TenantId, incident.Id, userId, NotificationKind.Resolution, now));
        logger?.LogInformation(
            "NotificationPlanned incident {IncidentId} kind {Kind} count {Count}",
            incident.Id,
            NotificationKind.Resolution,
            1);
    }

    public static bool NotifiesOnResolution(Incident incident) =>
        incident.Status is IncidentStatus.ResolvedAutomatically or IncidentStatus.ResolvedManually;
}
