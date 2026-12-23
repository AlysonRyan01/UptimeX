namespace UptimeX.Domain.Entities;

/// <summary>Preferência de avisos do usuário; sem linha, vale o padrão (avisos ligados).</summary>
public sealed class NotificationPreference
{
    private NotificationPreference()
    {
    }

    public Guid UserId { get; private set; }

    public Guid TenantId { get; private set; }

    public bool IncidentAlertsEnabled { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static NotificationPreference Create(Guid tenantId, Guid userId, bool incidentAlertsEnabled, DateTimeOffset now) =>
        new()
        {
            UserId = userId,
            TenantId = tenantId,
            IncidentAlertsEnabled = incidentAlertsEnabled,
            UpdatedAtUtc = now
        };

    public void SetIncidentAlerts(bool enabled, DateTimeOffset now)
    {
        IncidentAlertsEnabled = enabled;
        UpdatedAtUtc = now;
    }
}
