using UptimeX.Application.Endpoints.Commands.CreateEndpoint;
using UptimeX.Application.Endpoints.Commands.DeleteEndpoint;
using UptimeX.Application.Endpoints.Commands.SetEndpointStatus;
using UptimeX.Application.Tests.Fakes;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Application.Tests.Incidents;

public sealed class EndpointLifecycleIncidentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly InMemoryEndpointRepository _endpoints = new();
    private readonly InMemoryEndpointHealthRepository _health = new();
    private readonly InMemoryIncidentRepository _incidents = new();
    private readonly InMemoryEndpointPauseRepository _pauses = new();
    private readonly FakeUnitOfWork _unit = new();
    private readonly FixedTimeProvider _time = new(Now);

    private Endpoint Seed(bool active = true)
    {
        var endpoint = Endpoint.Create(_tenant, "api", "https://api.exemplo.com", EndpointHttpMethod.GET, 60, 10, [200], active, null, Now.AddDays(-1)).Value;
        _endpoints.Add(endpoint);
        _health.Add(EndpointHealth.Create(endpoint.Id, _tenant));
        return endpoint;
    }

    private Incident SeedOpenIncident(Endpoint endpoint)
    {
        var incident = Incident.Open(_tenant, endpoint.Id, Now.AddHours(-2), "falha", Now.AddHours(-2));
        _incidents.Add(incident);
        return incident;
    }

    private SetEndpointStatusHandler Status() =>
        new(new SetEndpointStatusValidator(), _endpoints, _health, _incidents, _pauses, new FakeCurrentUser(_tenant), _unit, new FakeDashboardNotifier(), _time);

    private DeleteEndpointHandler Delete() =>
        new(_endpoints, _incidents, new FakeCurrentUser(_tenant), _unit, new FakeDashboardNotifier(), _time);

    [Fact]
    public async Task Deactivating_AddsPause_AndKeepsIncidentOpen()
    {
        var endpoint = Seed();
        var incident = SeedOpenIncident(endpoint);

        var result = await Status().HandleAsync(new(endpoint.Id, false));

        Assert.True(result.IsSuccess);
        var pause = Assert.Single(_pauses.All);
        Assert.Equal(Now, pause.StartedAtUtc);
        Assert.Null(pause.EndedAtUtc);
        Assert.True(incident.IsOpen);
    }

    [Fact]
    public async Task Reactivating_EndsPause_ClosesIncident_AndResetsHealth()
    {
        var endpoint = Seed(active: false);
        _pauses.Add(EndpointPause.Start(_tenant, endpoint.Id, Now.AddHours(-1)));
        var incident = SeedOpenIncident(endpoint);

        var result = await Status().HandleAsync(new(endpoint.Id, true));

        Assert.True(result.IsSuccess);
        Assert.Equal(Now, _pauses.All.Single().EndedAtUtc);
        Assert.Equal(IncidentStatus.ClosedByReactivation, incident.Status);
        Assert.Equal(Now, incident.EndedAtUtc);
        Assert.Equal(EndpointHealthState.Waiting, result.Value.Health.State);
    }

    [Fact]
    public async Task Reactivating_WithoutIncident_OnlyEndsPause()
    {
        var endpoint = Seed(active: false);
        _pauses.Add(EndpointPause.Start(_tenant, endpoint.Id, Now.AddHours(-1)));

        var result = await Status().HandleAsync(new(endpoint.Id, true));

        Assert.True(result.IsSuccess);
        Assert.Empty(_incidents.All);
        Assert.NotNull(_pauses.All.Single().EndedAtUtc);
    }

    [Fact]
    public async Task Deleting_ClosesOpenIncidentAsClosedByDeletion()
    {
        var endpoint = Seed();
        var incident = SeedOpenIncident(endpoint);

        var result = await Delete().HandleAsync(new(endpoint.Id));

        Assert.True(result.IsSuccess);
        Assert.Equal(IncidentStatus.ClosedByDeletion, incident.Status);
        Assert.Equal(Now, incident.EndedAtUtc);
    }

    [Fact]
    public async Task Deleting_UnknownEndpoint_ChangesNothing()
    {
        var endpoint = Seed();
        var incident = SeedOpenIncident(endpoint);
        var before = _unit.SaveChangesCalls;

        var result = await Delete().HandleAsync(new(Guid.NewGuid()));

        Assert.True(result.IsFailure);
        Assert.True(incident.IsOpen);
        Assert.Equal(before, _unit.SaveChangesCalls);
    }

    [Fact]
    public async Task CreatingInactiveEndpoint_AddsOpenPause_ButActiveOneDoesNot()
    {
        var handler = new CreateEndpointHandler(
            new CreateEndpointValidator(), _endpoints, new InMemoryEndpointGroupRepository(), _pauses, new FakeCurrentUser(_tenant), _unit, new FakeDashboardNotifier(), _time);

        var inactive = await handler.HandleAsync(new("a", "https://a.exemplo.com", "GET", 60, 10, [200], false, null));
        var active = await handler.HandleAsync(new("b", "https://b.exemplo.com", "GET", 60, 10, [200], true, null));

        Assert.True(inactive.IsSuccess && active.IsSuccess);
        var pause = Assert.Single(_pauses.All);
        Assert.Equal(inactive.Value.Id, pause.EndpointId);
        Assert.Equal(Now, pause.StartedAtUtc);
    }
}
