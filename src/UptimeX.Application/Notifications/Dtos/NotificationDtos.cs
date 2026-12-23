using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Notifications.Dtos;

public sealed record NotificationPreferencesDto(bool IncidentAlertsEnabled, IReadOnlyList<Guid> MutedEndpointIds);

/// <summary>Aviso de um incidente; nunca expõe o número de telefone do destinatário.</summary>
public sealed record NotificationDto(
    Guid Id,
    string Kind,
    string Status,
    string RecipientName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SentAt,
    int Attempts,
    string? FailureReason)
{
    public static NotificationDto FromView(NotificationView view) =>
        new(
            view.Notification.Id,
            view.Notification.Kind.ToString(),
            view.Notification.Status.ToString(),
            view.RecipientName,
            view.Notification.CreatedAtUtc,
            view.Notification.SentAtUtc,
            view.Notification.Attempts,
            view.Notification.FailureReason);
}

public sealed record NotificationListDto(IReadOnlyList<NotificationDto> Items);
