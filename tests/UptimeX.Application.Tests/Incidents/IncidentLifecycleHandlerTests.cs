using UptimeX.Application.Abstractions;
using UptimeX.Application.Monitoring;
using UptimeX.Application.Monitoring.Commands.RunCheck;
using UptimeX.Application.Notifications;
using UptimeX.Application.Tests.Fakes;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Application.Tests.Incidents;

public sealed class IncidentLifecycleHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _tenant = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly InMemoryEndpointRepository _endpoints = new();
    private readonly InMemoryEndpointHealthRepository _health = new();
    private readonly InMemoryCheckResultRepository _checks = new();
    private readonly InMemoryIncidentRepository _incidents = new();
    private readonly FakeEndpointProbe _probe = new();
    private readonly FakeUnitOfWork _unit = new();
    private readonly FixedTimeProvider _time = new(Now);
    private readonly MonitoringOptions _options = new();
    private readonly InMemoryUserRepository _users = new();
    private readonly InMemoryNotificationPreferenceRepository _preferences = new();
    private readonly InMemoryNotificationRepository _notifications;

    public IncidentLifecycleHandlerTests() => _notifications = new(_users, _preferences);

    private static readonly ProbeOutcome Failing = new(null, null, 30, CheckFailureCategory.Timeout);
    private static readonly ProbeOutcome Healthy = new(200, 100, 105, null);

    private Endpoint SeedEndpoint()
    {
        var endpoint = Endpoint.Create(
            _tenant, "api", "https://api.exemplo.com", EndpointHttpMethod.GET, 60, 10, [200], true, null, Now).Value;
        _endpoints.Add(endpoint);
        return endpoint;
    }

    private RunCheckHandler Handler() =>
        new(_endpoints, _health, _checks, _incidents, new NotificationPlanner(_notifications), _probe, _unit, new FakeDashboardNotifier(), _time, _options);

    private async Task CheckAsync(Endpoint endpoint, ProbeOutcome outcome, int minutesLater = 0)
    {
        _probe.Outcome = outcome;
        _time.Now = _time.Now.AddMinutes(minutesLater);
        await Handler().HandleAsync(new CheckWork(endpoint.Id, endpoint.TenantId, Guid.NewGuid(), CheckOrigin.Automatic));
    }

    [Fact]
    public async Task ThirdConsecutiveFailure_OpensOneIncident_StartingAtTheFirstFailure()
    {
        var endpoint = SeedEndpoint();

        await CheckAsync(endpoint, Failing);
        await CheckAsync(endpoint, Failing, 1);
        Assert.Empty(_incidents.All);
        await CheckAsync(endpoint, Failing, 1);

        var incident = Assert.Single(_incidents.All);
        Assert.Equal(IncidentStatus.Open, incident.Status);
        Assert.Equal(Now, incident.StartedAtUtc);
        Assert.Equal(endpoint.Id, incident.EndpointId);
        Assert.Equal(_tenant, incident.TenantId);
        Assert.False(string.IsNullOrWhiteSpace(incident.FailureMessage));
    }

    [Fact]
    public async Task FailuresBelowThreshold_DoNotOpenIncident_AndSuccessKeepsNone()
    {
        var endpoint = SeedEndpoint();

        await CheckAsync(endpoint, Failing);
        await CheckAsync(endpoint, Failing, 1);
        await CheckAsync(endpoint, Healthy, 1);

        Assert.Empty(_incidents.All);
    }

    [Fact]
    public async Task MoreFailures_KeepTheSameSingleIncident()
    {
        var endpoint = SeedEndpoint();
        for (var i = 0; i < 6; i++)
        {
            await CheckAsync(endpoint, Failing, i == 0 ? 0 : 1);
        }

        var incident = Assert.Single(_incidents.All);
        Assert.Equal(Now, incident.StartedAtUtc);
    }

    [Fact]
    public async Task Recovery_ClosesTheIncidentAsResolvedAutomatically()
    {
        var endpoint = SeedEndpoint();
        await CheckAsync(endpoint, Failing);
        await CheckAsync(endpoint, Failing, 1);
        await CheckAsync(endpoint, Failing, 1);

        await CheckAsync(endpoint, Healthy, 5);

        var incident = Assert.Single(_incidents.All);
        Assert.Equal(IncidentStatus.ResolvedAutomatically, incident.Status);
        Assert.Equal(Now.AddMinutes(7), incident.EndedAtUtc);
        Assert.Equal(EndpointHealthState.Online, Assert.Single(_health.All).State);
    }

    [Fact]
    public async Task NewOutageAfterRecovery_OpensAnotherIncident()
    {
        var endpoint = SeedEndpoint();
        for (var i = 0; i < 3; i++)
        {
            await CheckAsync(endpoint, Failing, i == 0 ? 0 : 1);
        }

        await CheckAsync(endpoint, Healthy, 1);
        for (var i = 0; i < 3; i++)
        {
            await CheckAsync(endpoint, Failing, 1);
        }

        Assert.Equal(2, _incidents.All.Count);
        Assert.Single(_incidents.All, incident => incident.IsOpen);
        Assert.Single(_incidents.All, incident => incident.Status == IncidentStatus.ResolvedAutomatically);
        Assert.True(_incidents.All.Last().StartedAtUtc > _incidents.All.First().EndedAtUtc);
    }

    [Fact]
    public async Task ConcurrencyConflictOnSave_DiscardsTheCheck_WithoutThrowing_AndWithoutInternalError()
    {
        var endpoint = SeedEndpoint();
        await CheckAsync(endpoint, Failing);
        await CheckAsync(endpoint, Failing, 1);
        _unit.ThrowOnSave = new ConcurrencyConflictException();

        await CheckAsync(endpoint, Failing, 1);

        Assert.DoesNotContain(_checks.All, check => check.FailureCategory == CheckFailureCategory.InternalError);
        Assert.Equal(3, _checks.All.Count);
    }

    [Fact]
    public async Task UniqueViolationOnSave_DiscardsTheCheck_WithoutThrowing()
    {
        var endpoint = SeedEndpoint();
        _unit.ThrowOnSave = new UniqueConstraintViolationException("UX_incidents_open_endpoint");

        await CheckAsync(endpoint, Failing);

        Assert.DoesNotContain(_checks.All, check => check.FailureCategory == CheckFailureCategory.InternalError);
    }
}
