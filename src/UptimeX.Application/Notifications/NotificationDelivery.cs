using Microsoft.Extensions.Logging;
using UptimeX.Application.Abstractions;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Notifications;

/// <summary>
/// Processa um aviso retirado da fila: confere se ainda faz sentido, envia pelo WhatsApp e grava o resultado.
/// Nunca lança por falha do provedor; o resultado vira estado do aviso.
/// </summary>
public sealed class NotificationDelivery(
    INotificationRepository notificationRepository,
    IIncidentRepository incidentRepository,
    IUserRepository userRepository,
    IWhatsAppSender sender,
    NotificationPlanner planner,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    NotificationSettings settings,
    ILogger<NotificationDelivery>? logger = null)
{
    private static readonly TimeSpan BaseBackoff = TimeSpan.FromSeconds(30);

    public async Task DeliverAsync(Guid notificationId, CancellationToken cancellationToken = default)
    {
        var notification = await notificationRepository.GetByIdAsync(notificationId, cancellationToken);
        if (notification is null || !notification.IsPending)
        {
            return;
        }

        try
        {
            await ProcessAsync(notification, cancellationToken);
        }
        catch (Exception exception) when (exception is ConcurrencyConflictException or UniqueConstraintViolationException)
        {
            // Outra instância já finalizou este aviso: não há nada a fazer.
            logger?.LogInformation("NotificationConflict notification {NotificationId}", notificationId);
        }
    }

    private async Task ProcessAsync(Notification notification, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        if (!sender.IsEnabled)
        {
            await FinishNotSentAsync(notification, Notification.ReasonProviderDisabled, cancellationToken);
            return;
        }

        var view = await incidentRepository.GetViewAsync(notification.TenantId, notification.IncidentId, cancellationToken);
        if (view is null || (notification.Kind == NotificationKind.Open && !view.Incident.IsOpen))
        {
            await FinishNotSentAsync(notification, Notification.ReasonIncidentClosedBeforeSend, cancellationToken);
            return;
        }

        var user = await userRepository.GetByIdAsync(notification.UserId, cancellationToken);
        if (user is null || user.OrganizationId != notification.TenantId)
        {
            await FinishNotSentAsync(notification, Notification.ReasonUserNotFound, cancellationToken);
            return;
        }

        var incident = view.Incident;
        var text = notification.Kind == NotificationKind.Open
            ? MessageBuilder.BuildOpening(view.EndpointName, incident.StartedAtUtc, incident.FailureMessage)
            : MessageBuilder.BuildResolution(
                view.EndpointName,
                incident.StartedAtUtc,
                incident.EndedAtUtc ?? now,
                incident.Status == IncidentStatus.ResolvedManually ? view.ResolvedByName ?? "um usuário" : null,
                !string.IsNullOrEmpty(incident.Description));

        var result = await sender.SendAsync(user.WhatsAppNumber, text, cancellationToken);

        switch (result)
        {
            case WhatsAppSendResult.Sent:
                notification.MarkSent(timeProvider.GetUtcNow());
                await unitOfWork.SaveChangesAsync(cancellationToken);
                logger?.LogInformation(
                    "NotificationSent notification {NotificationId} incident {IncidentId} kind {Kind} attempts {Attempts}",
                    notification.Id,
                    notification.IncidentId,
                    notification.Kind,
                    notification.Attempts);
                if (notification.Kind == NotificationKind.Open)
                {
                    await PlanLateResolutionAsync(notification, cancellationToken);
                }

                break;

            case WhatsAppSendResult.Rejected:
                notification.MarkFailed(Notification.ReasonRejectedByProvider);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                logger?.LogWarning(
                    "NotificationFailed notification {NotificationId} incident {IncidentId} reason {Reason}",
                    notification.Id,
                    notification.IncidentId,
                    Notification.ReasonRejectedByProvider);
                break;

            default:
                await HandleTransientAsync(notification, cancellationToken);
                break;
        }
    }

    private async Task HandleTransientAsync(Notification notification, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var deadline = notification.CreatedAtUtc + settings.RetryWindow;

        if (now >= deadline)
        {
            notification.MarkFailed(Notification.ReasonRetryWindowExpired);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            logger?.LogWarning(
                "NotificationFailed notification {NotificationId} incident {IncidentId} reason {Reason}",
                notification.Id,
                notification.IncidentId,
                Notification.ReasonRetryWindowExpired);
            return;
        }

        var delay = TimeSpan.FromTicks(Math.Min(
            BaseBackoff.Ticks * (1L << Math.Min(notification.Attempts, 20)),
            settings.MaxBackoff.Ticks));
        // A última tentativa acontece exatamente no fim da janela, para não estender o prazo de 15 minutos.
        delay = TimeSpan.FromTicks(Math.Min(delay.Ticks, (deadline - now).Ticks));

        notification.ScheduleRetry(now, delay);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger?.LogWarning(
            "NotificationRetry notification {NotificationId} incident {IncidentId} attempt {Attempt} delaySeconds {DelaySeconds}",
            notification.Id,
            notification.IncidentId,
            notification.Attempts,
            (int)delay.TotalSeconds);
    }

    private async Task FinishNotSentAsync(Notification notification, string reason, CancellationToken cancellationToken)
    {
        notification.MarkNotSent(reason);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger?.LogInformation(
            "NotificationNotSent notification {NotificationId} incident {IncidentId} reason {Reason}",
            notification.Id,
            notification.IncidentId,
            reason);
    }

    /// <summary>
    /// Se o incidente foi resolvido enquanto a abertura estava sendo enviada, o planejamento da resolução
    /// (que só considera aberturas já enviadas) não incluiu este usuário: planeja agora.
    /// </summary>
    private async Task PlanLateResolutionAsync(Notification opening, CancellationToken cancellationToken)
    {
        var view = await incidentRepository.GetViewAsync(opening.TenantId, opening.IncidentId, cancellationToken);
        if (view is null || !NotificationPlanner.NotifiesOnResolution(view.Incident))
        {
            return;
        }

        try
        {
            planner.PlanResolutionFor(view.Incident, opening.UserId, timeProvider.GetUtcNow());
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            // O planejamento da resolução já tinha incluído este usuário.
        }
    }
}
