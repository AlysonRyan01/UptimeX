using UptimeX.Application.Abstractions;
using UptimeX.Application.Incidents.Commands.ResolveIncident;
using UptimeX.Application.Notifications;
using UptimeX.Application.Incidents.Commands.UpdateIncidentDescription;
using UptimeX.Application.Tests.Fakes;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Application.Tests.Incidents;

public sealed class ResolveIncidentHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _user = Guid.NewGuid();
    private readonly InMemoryEndpointRepository _endpoints = new();
    private readonly InMemoryIncidentRepository _incidents = new();
    private readonly FakeUnitOfWork _unit = new();
    private readonly FixedTimeProvider _time = new(Now);

    private Incident Seed(Guid? tenant = null)
    {
        var endpoint = Endpoint.Create(tenant ?? _tenant, "api", "https://api.exemplo.com", EndpointHttpMethod.GET, 60, 10, [200], true, null, Now.AddDays(-1)).Value;
        _endpoints.Add(endpoint);
        _incidents.Endpoints = _endpoints;
        var incident = Incident.Open(endpoint.TenantId, endpoint.Id, Now.AddHours(-1), "falha", Now.AddHours(-1));
        _incidents.Add(incident);
        return incident;
    }

    private ResolveIncidentHandler Resolve(Guid? tenant = null) =>
        new(new ResolveIncidentValidator(), _incidents, new NotificationPlanner(new InMemoryNotificationRepository(new InMemoryUserRepository(), new InMemoryNotificationPreferenceRepository())), new FakeCurrentUser(tenant ?? _tenant, _user), _unit, new FakeDashboardNotifier(), _time);

    private UpdateIncidentDescriptionHandler Update() =>
        new(new UpdateIncidentDescriptionValidator(), _incidents, new FakeCurrentUser(_tenant, _user), _unit, _time);

    [Fact]
    public async Task Resolve_Succeeds_RecordsUserAndDescription()
    {
        _incidents.UserNames[_user] = "Maria Silva";
        var incident = Seed();

        var result = await Resolve().HandleAsync(new(incident.Id, " causa: deploy "));

        Assert.True(result.IsSuccess);
        Assert.Equal(IncidentStatus.ResolvedManually, result.Value.Status);
        Assert.Equal("causa: deploy", result.Value.Description);
        Assert.Equal(Now, result.Value.EndedAt);
        Assert.False(result.Value.IsOngoing);
        Assert.Equal(_user, incident.ResolvedByUserId);
        Assert.Equal("Maria Silva", result.Value.ResolvedBy?.Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task Resolve_WithoutDescription_FailsValidation_AndKeepsIncidentOpen(string? description)
    {
        var incident = Seed();

        var result = await Resolve().HandleAsync(new(incident.Id, description));

        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("description", result.Error.Errors.Keys);
        Assert.True(incident.IsOpen);
        Assert.Equal(0, _unit.SaveChangesCalls);
    }

    [Fact]
    public async Task Resolve_WithOverLimitDescription_FailsValidation()
    {
        var incident = Seed();

        var result = await Resolve().HandleAsync(new(incident.Id, new string('a', 1001)));

        Assert.Contains("description", result.Error.Errors.Keys);
        Assert.True(incident.IsOpen);
    }

    [Fact]
    public async Task Resolve_OtherTenantOrUnknown_IsNotFound()
    {
        var incident = Seed(Guid.NewGuid());

        var foreign = await Resolve().HandleAsync(new(incident.Id, "x"));
        var unknown = await Resolve().HandleAsync(new(Guid.NewGuid(), "x"));

        Assert.Equal(ErrorType.NotFound, foreign.Error.Type);
        Assert.Equal(ErrorType.NotFound, unknown.Error.Type);
        Assert.True(incident.IsOpen);
    }

    [Fact]
    public async Task Resolve_AlreadyClosed_ReturnsConflict_AndKeepsDescription()
    {
        var incident = Seed();
        incident.ResolveAutomatically(Now.AddMinutes(-5));

        var result = await Resolve().HandleAsync(new(incident.Id, "tarde demais"));

        Assert.Equal(ErrorType.Conflict, result.Error.Type);
        Assert.Equal("incident_already_closed", result.Error.Code);
        Assert.Null(incident.Description);
    }

    [Fact]
    public async Task Resolve_ConcurrencyConflictOnSave_BecomesTheSameConflict()
    {
        var incident = Seed();
        _unit.ThrowOnSave = new ConcurrencyConflictException();

        var result = await Resolve().HandleAsync(new(incident.Id, "x"));

        Assert.Equal("incident_already_closed", result.Error.Code);
    }

    [Fact]
    public async Task UpdateDescription_WorksOnClosedIncident_WithoutChangingStatusOrEnd()
    {
        var incident = Seed();
        incident.ResolveAutomatically(Now.AddMinutes(-5));
        var end = incident.EndedAtUtc;

        var result = await Update().HandleAsync(new(incident.Id, "causa raiz: rede"));

        Assert.True(result.IsSuccess);
        Assert.Equal("causa raiz: rede", result.Value.Description);
        Assert.Equal(IncidentStatus.ResolvedAutomatically, result.Value.Status);
        Assert.Equal(end, result.Value.EndedAt);
        Assert.Null(incident.ResolvedByUserId);
    }

    [Fact]
    public async Task UpdateDescription_Validates_AndHidesOtherTenants()
    {
        var mine = Seed();
        var foreign = Seed(Guid.NewGuid());

        var empty = await Update().HandleAsync(new(mine.Id, ""));
        var tooLong = await Update().HandleAsync(new(mine.Id, new string('a', 1001)));
        var other = await Update().HandleAsync(new(foreign.Id, "x"));

        Assert.Contains("description", empty.Error.Errors.Keys);
        Assert.Contains("description", tooLong.Error.Errors.Keys);
        Assert.Equal(ErrorType.NotFound, other.Error.Type);
        Assert.Null(mine.Description);
    }
}
