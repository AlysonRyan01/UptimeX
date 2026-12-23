using UptimeX.Application.Abstractions;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Application.Tests.Notifications;

public sealed class NotificationPlannerTests
{
    private readonly NotificationTestKit _kit = new();

    [Fact]
    public async Task Opening_PlansOneNoticePerEligibleUser_OfTheEndpointsOrganization()
    {
        var ana = _kit.AddUser("Ana");
        var bia = _kit.AddUser("Bia");
        _kit.AddUser("Outra org", tenant: Guid.NewGuid());
        var incident = _kit.OpenIncident(_kit.AddEndpoint());

        var count = await _kit.Planner.OnIncidentOpenedAsync(incident, NotificationTestKit.Now);

        Assert.Equal(2, count);
        Assert.Equal(2, _kit.Notifications.All.Count);
        Assert.All(_kit.Notifications.All, notice =>
        {
            Assert.Equal(NotificationKind.Open, notice.Kind);
            Assert.Equal(NotificationStatus.Pending, notice.Status);
            Assert.Equal(incident.Id, notice.IncidentId);
        });
        Assert.Contains(_kit.Notifications.All, notice => notice.UserId == ana.Id);
        Assert.Contains(_kit.Notifications.All, notice => notice.UserId == bia.Id);
    }

    [Fact]
    public async Task Opening_SkipsUsersWithAlertsOffOrEndpointMuted()
    {
        var off = _kit.AddUser("Desligado");
        var muted = _kit.AddUser("Silenciou");
        var normal = _kit.AddUser("Normal");
        var endpoint = _kit.AddEndpoint();
        _kit.Preferences.Preferences.Add(NotificationPreference.Create(_kit.Tenant, off.Id, false, NotificationTestKit.Now));
        _kit.Preferences.Muted.Add(MutedEndpoint.Create(_kit.Tenant, muted.Id, endpoint.Id, NotificationTestKit.Now));
        var incident = _kit.OpenIncident(endpoint);

        await _kit.Planner.OnIncidentOpenedAsync(incident, NotificationTestKit.Now);

        var notice = Assert.Single(_kit.Notifications.All);
        Assert.Equal(normal.Id, notice.UserId);
    }

    [Fact]
    public async Task Opening_MutedOtherEndpoint_StillNotifies()
    {
        var user = _kit.AddUser();
        _kit.Preferences.Preferences.Add(NotificationPreference.Create(_kit.Tenant, user.Id, true, NotificationTestKit.Now));
        _kit.Preferences.Muted.Add(MutedEndpoint.Create(_kit.Tenant, user.Id, Guid.NewGuid(), NotificationTestKit.Now));

        await _kit.Planner.OnIncidentOpenedAsync(_kit.OpenIncident(_kit.AddEndpoint()), NotificationTestKit.Now);

        Assert.Single(_kit.Notifications.All);
    }

    [Fact]
    public async Task Opening_WithNoRecipients_PlansNothing()
    {
        var count = await _kit.Planner.OnIncidentOpenedAsync(_kit.OpenIncident(_kit.AddEndpoint()), NotificationTestKit.Now);

        Assert.Equal(0, count);
        Assert.Empty(_kit.Notifications.All);
    }

    [Fact]
    public async Task Opening_PlannedTwice_ViolatesTheUniqueIndex()
    {
        _kit.AddUser();
        var incident = _kit.OpenIncident(_kit.AddEndpoint());
        await _kit.Planner.OnIncidentOpenedAsync(incident, NotificationTestKit.Now);

        await Assert.ThrowsAsync<UniqueConstraintViolationException>(
            () => _kit.Planner.OnIncidentOpenedAsync(incident, NotificationTestKit.Now));
    }

    [Fact]
    public async Task Resolution_OnlyForUsersWhoseOpeningWasSent()
    {
        var sent = _kit.AddUser("Recebeu");
        var pending = _kit.AddUser("Pendente");
        var failed = _kit.AddUser("Falhou");
        var notSent = _kit.AddUser("Nao enviado");
        var incident = _kit.OpenIncident(_kit.AddEndpoint());
        _kit.AddNotification(incident, sent).MarkSent(NotificationTestKit.Now);
        _kit.AddNotification(incident, pending);
        _kit.AddNotification(incident, failed).MarkFailed(Notification.ReasonRejectedByProvider);
        _kit.AddNotification(incident, notSent).MarkNotSent(Notification.ReasonProviderDisabled);
        incident.ResolveAutomatically(NotificationTestKit.Now.AddMinutes(5));

        var count = await _kit.Planner.OnIncidentResolvedAsync(incident, NotificationTestKit.Now);

        Assert.Equal(1, count);
        var resolution = Assert.Single(_kit.Notifications.All, notice => notice.Kind == NotificationKind.Resolution);
        Assert.Equal(sent.Id, resolution.UserId);
    }

    [Fact]
    public async Task Resolution_AfterManualResolve_StillPlans()
    {
        var user = _kit.AddUser();
        var incident = _kit.OpenIncident(_kit.AddEndpoint());
        _kit.AddNotification(incident, user).MarkSent(NotificationTestKit.Now);
        incident.ResolveManually("causa", user.Id, NotificationTestKit.Now.AddMinutes(5));

        Assert.Equal(1, await _kit.Planner.OnIncidentResolvedAsync(incident, NotificationTestKit.Now));
    }

    [Fact]
    public async Task Resolution_ForReactivationOrDeletion_PlansNothing()
    {
        var user = _kit.AddUser();
        var reactivated = _kit.OpenIncident(_kit.AddEndpoint("a"));
        var deleted = _kit.OpenIncident(_kit.AddEndpoint("b"));
        _kit.AddNotification(reactivated, user).MarkSent(NotificationTestKit.Now);
        _kit.AddNotification(deleted, user).MarkSent(NotificationTestKit.Now);
        reactivated.CloseByReactivation(NotificationTestKit.Now);
        deleted.CloseByDeletion(NotificationTestKit.Now);

        Assert.Equal(0, await _kit.Planner.OnIncidentResolvedAsync(reactivated, NotificationTestKit.Now));
        Assert.Equal(0, await _kit.Planner.OnIncidentResolvedAsync(deleted, NotificationTestKit.Now));
        Assert.DoesNotContain(_kit.Notifications.All, notice => notice.Kind == NotificationKind.Resolution);
    }

    [Fact]
    public async Task Resolution_WhenNobodyWasNotified_PlansNothing()
    {
        _kit.AddUser();
        var incident = _kit.OpenIncident(_kit.AddEndpoint());
        incident.ResolveAutomatically(NotificationTestKit.Now);

        Assert.Equal(0, await _kit.Planner.OnIncidentResolvedAsync(incident, NotificationTestKit.Now));
    }
}
