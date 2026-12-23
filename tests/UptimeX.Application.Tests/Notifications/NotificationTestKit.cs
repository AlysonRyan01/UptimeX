using UptimeX.Application.Notifications;
using UptimeX.Application.Tests.Fakes;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Application.Tests.Notifications;

/// <summary>Cenário comum dos testes de aviso: organização com usuários, endpoint e incidente.</summary>
public sealed class NotificationTestKit
{
    public static readonly DateTimeOffset Now = new(2026, 12, 22, 15, 0, 0, TimeSpan.Zero);

    public NotificationTestKit()
    {
        Notifications = new InMemoryNotificationRepository(Users, Preferences);
        Planner = new NotificationPlanner(Notifications);
        Incidents.Endpoints = Endpoints;
        Time = new FixedTimeProvider(Now);
    }

    public Guid Tenant { get; } = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public InMemoryUserRepository Users { get; } = new();

    public InMemoryNotificationPreferenceRepository Preferences { get; } = new();

    public InMemoryNotificationRepository Notifications { get; }

    public InMemoryIncidentRepository Incidents { get; } = new();

    public InMemoryEndpointRepository Endpoints { get; } = new();

    public FakeWhatsAppSender Sender { get; } = new();

    public FakeUnitOfWork Unit { get; } = new();

    public FixedTimeProvider Time { get; }

    public NotificationPlanner Planner { get; }

    public NotificationSettings Settings { get; set; } = NotificationSettings.Default;

    public User AddUser(string name = "Ana", Guid? tenant = null, string number = "5511999990000")
    {
        var user = User.Register(tenant ?? Tenant, name, $"{Guid.NewGuid():N}@exemplo.com", number, "hash", Now).Value;
        Users.Users.Add(user);
        return user;
    }

    public Endpoint AddEndpoint(string name = "API de pagamentos")
    {
        var endpoint = Endpoint.Create(
            Tenant, name, "https://segredo.exemplo.com/token?x=1", EndpointHttpMethod.GET, 60, 10, [200], true, null, Now).Value;
        Endpoints.Add(endpoint);
        return endpoint;
    }

    public Incident OpenIncident(Endpoint endpoint, DateTimeOffset? startedAt = null)
    {
        var incident = Incident.Open(Tenant, endpoint.Id, startedAt ?? Now, "tempo esgotado", Now);
        Incidents.Add(incident);
        return incident;
    }

    public NotificationDelivery Delivery() =>
        new(Notifications, Incidents, Users, Sender, Planner, Unit, Time, Settings);

    public Notification AddNotification(Incident incident, User user, NotificationKind kind = NotificationKind.Open)
    {
        var notification = Notification.Create(Tenant, incident.Id, user.Id, kind, Time.Now);
        Notifications.Add(notification);
        return notification;
    }
}
