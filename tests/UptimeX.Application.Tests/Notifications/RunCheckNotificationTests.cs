using UptimeX.Application.Abstractions;
using UptimeX.Application.Incidents.Commands.ResolveIncident;
using UptimeX.Application.Monitoring;
using UptimeX.Application.Monitoring.Commands.RunCheck;
using UptimeX.Application.Tests.Fakes;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Application.Tests.Notifications;

public sealed class RunCheckNotificationTests
{
    private static readonly ProbeOutcome Failing = new(null, null, 30, CheckFailureCategory.Timeout);
    private static readonly ProbeOutcome Healthy = new(200, 100, 105, null);

    private readonly NotificationTestKit _kit = new();
    private readonly InMemoryEndpointHealthRepository _health = new();
    private readonly InMemoryCheckResultRepository _checks = new();
    private readonly FakeEndpointProbe _probe = new();

    private RunCheckHandler Handler() =>
        new(_kit.Endpoints, _health, _checks, _kit.Incidents, _kit.Planner, _probe, _kit.Unit, new FakeDashboardNotifier(), _kit.Time, new MonitoringOptions());

    private async Task CheckAsync(Endpoint endpoint, ProbeOutcome outcome)
    {
        _probe.Outcome = outcome;
        _kit.Time.Now = _kit.Time.Now.AddMinutes(1);
        await Handler().HandleAsync(new CheckWork(endpoint.Id, endpoint.TenantId, Guid.NewGuid(), CheckOrigin.Automatic));
    }

    private async Task OpenIncidentAsync(Endpoint endpoint)
    {
        for (var i = 0; i < 3; i++)
        {
            await CheckAsync(endpoint, Failing);
        }
    }

    [Fact]
    public async Task OpeningTheIncident_PlansNoticesInTheSameUnitOfWork()
    {
        var ana = _kit.AddUser("Ana");
        var bia = _kit.AddUser("Bia");
        var endpoint = _kit.AddEndpoint();

        await CheckAsync(endpoint, Failing);
        await CheckAsync(endpoint, Failing);
        Assert.Empty(_kit.Notifications.All);
        var savesBefore = _kit.Unit.SaveChangesCalls;
        await CheckAsync(endpoint, Failing);

        Assert.Equal(savesBefore + 1, _kit.Unit.SaveChangesCalls);
        Assert.Equal(2, _kit.Notifications.All.Count);
        Assert.Equal(
            new[] { ana.Id, bia.Id }.Order(),
            _kit.Notifications.All.Select(notice => notice.UserId).Order());
        Assert.All(_kit.Notifications.All, notice => Assert.Equal(_kit.Incidents.All.Single().Id, notice.IncidentId));
    }

    [Fact]
    public async Task FurtherFailures_PlanNothingNew()
    {
        _kit.AddUser();
        var endpoint = _kit.AddEndpoint();
        await OpenIncidentAsync(endpoint);

        await CheckAsync(endpoint, Failing);
        await CheckAsync(endpoint, Failing);

        Assert.Single(_kit.Notifications.All);
    }

    [Fact]
    public async Task WithoutRecipients_NothingIsPlanned_AndTheIncidentStillOpens()
    {
        var endpoint = _kit.AddEndpoint();

        await OpenIncidentAsync(endpoint);

        Assert.Empty(_kit.Notifications.All);
        Assert.Single(_kit.Incidents.All);
    }

    [Fact]
    public async Task ADiscardedCheck_PlansNothing()
    {
        _kit.AddUser();
        var endpoint = _kit.AddEndpoint();
        await CheckAsync(endpoint, Failing);
        await CheckAsync(endpoint, Failing);
        _kit.Unit.ThrowOnSave = new UniqueConstraintViolationException("UX_incidents_open_endpoint");

        await CheckAsync(endpoint, Failing);

        // A transação seria revertida; o fake não desfaz, mas o handler não deve ter lançado nem repetido o planejamento.
        Assert.Single(_kit.Notifications.All);
    }

    [Fact]
    public async Task Recovery_PlansResolutionOnlyForUsersWhoGotTheOpening()
    {
        var notified = _kit.AddUser("Recebeu");
        var failed = _kit.AddUser("Falhou");
        var endpoint = _kit.AddEndpoint();
        await OpenIncidentAsync(endpoint);
        foreach (var notice in _kit.Notifications.All)
        {
            if (notice.UserId == notified.Id)
            {
                notice.MarkSent(_kit.Time.Now);
            }
            else
            {
                notice.MarkFailed(Notification.ReasonRejectedByProvider);
            }
        }

        await CheckAsync(endpoint, Healthy);

        var resolution = Assert.Single(_kit.Notifications.All, notice => notice.Kind == NotificationKind.Resolution);
        Assert.Equal(notified.Id, resolution.UserId);
        Assert.NotEqual(failed.Id, resolution.UserId);
    }

    [Fact]
    public async Task ManualResolution_PlansResolutionNotices_InTheSameUnitOfWork()
    {
        var user = _kit.AddUser();
        var endpoint = _kit.AddEndpoint();
        var incident = _kit.OpenIncident(endpoint);
        _kit.AddNotification(incident, user).MarkSent(_kit.Time.Now);
        var handler = new ResolveIncidentHandler(
            new ResolveIncidentValidator(),
            _kit.Incidents,
            _kit.Planner,
            new FakeCurrentUser(_kit.Tenant, user.Id),
            _kit.Unit, new FakeDashboardNotifier(),
            _kit.Time);

        var result = await handler.HandleAsync(new ResolveIncidentCommand(incident.Id, "causa raiz"));

        Assert.True(result.IsSuccess);
        Assert.Single(_kit.Notifications.All, notice => notice.Kind == NotificationKind.Resolution && notice.UserId == user.Id);
        Assert.Equal(1, _kit.Unit.SaveChangesCalls);
    }

    [Fact]
    public async Task FailedManualResolution_PlansNothing()
    {
        var user = _kit.AddUser();
        var incident = _kit.OpenIncident(_kit.AddEndpoint());
        _kit.AddNotification(incident, user).MarkSent(_kit.Time.Now);
        var handler = new ResolveIncidentHandler(
            new ResolveIncidentValidator(), _kit.Incidents, _kit.Planner, new FakeCurrentUser(_kit.Tenant, user.Id), _kit.Unit, new FakeDashboardNotifier(), _kit.Time);

        var result = await handler.HandleAsync(new ResolveIncidentCommand(incident.Id, "  "));

        Assert.True(result.IsFailure);
        Assert.DoesNotContain(_kit.Notifications.All, notice => notice.Kind == NotificationKind.Resolution);
    }
}
