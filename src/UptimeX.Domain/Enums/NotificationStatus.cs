namespace UptimeX.Domain.Enums;

/// <summary>Situação do aviso. Somente <see cref="Pending"/> ainda pode mudar.</summary>
public enum NotificationStatus
{
    Pending,
    Sent,
    Failed,
    NotSent
}
