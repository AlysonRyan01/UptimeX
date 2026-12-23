using UptimeX.Application.Incidents.Queries.GetIncident;
using UptimeX.Application.Incidents.Queries.ListIncidents;
using UptimeX.Application.Tests.Fakes;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Application.Tests.Incidents;

public sealed class ListIncidentsHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _tenant = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly InMemoryEndpointRepository _endpoints = new();
    private readonly InMemoryIncidentRepository _incidents = new();
    private readonly FixedTimeProvider _time = new(Now);

    public ListIncidentsHandlerTests()
    {
        _incidents.Endpoints = _endpoints;
    }

    private Endpoint SeedEndpoint(Guid? tenant = null, bool active = true)
    {
        var endpoint = Endpoint.Create(
            tenant ?? _tenant, "api", "https://api.exemplo.com", EndpointHttpMethod.GET, 60, 10, [200], active, null, Now).Value;
        _endpoints.Add(endpoint);
        return endpoint;
    }

    private ListIncidentsHandler Handler(Guid? tenant = null) =>
        new(new ListIncidentsQueryValidator(), _endpoints, _incidents, new FakeCurrentUser(tenant ?? _tenant), _time);

    private static ListIncidentsQuery Query(
        Guid? endpointId = null,
        string? status = null,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        int? page = null,
        int? pageSize = null) =>
        new(endpointId, status, from, to, page, pageSize);

    private Incident SeedIncident(Endpoint endpoint, DateTimeOffset start, DateTimeOffset? end = null)
    {
        var incident = Incident.Open(endpoint.TenantId, endpoint.Id, start, "o destino não respondeu", start);
        if (end is not null)
        {
            incident.ResolveAutomatically(end.Value);
        }

        _incidents.Add(incident);
        return incident;
    }

    [Theory]
    [InlineData(0, null, "page")]
    [InlineData(1, 0, "pageSize")]
    [InlineData(1, 101, "pageSize")]
    public async Task InvalidPaging_ReturnsFieldErrors(int page, int? pageSize, string field)
    {
        var result = await Handler().HandleAsync(Query(page: page, pageSize: pageSize));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains(field, result.Error.Errors.Keys);
    }

    [Fact]
    public async Task UnknownStatus_ReturnsFieldError()
    {
        var result = await Handler().HandleAsync(Query(status: "x"));

        Assert.Contains("status", result.Error.Errors.Keys);
    }

    [Fact]
    public async Task FromAfterTo_AndPeriodLongerThanOneYear_ReturnFieldErrors()
    {
        var inverted = await Handler().HandleAsync(Query(from: Now, to: Now.AddDays(-1)));
        var tooLong = await Handler().HandleAsync(Query(from: Now.AddDays(-400), to: Now));

        Assert.Contains("from", inverted.Error.Errors.Keys);
        Assert.Contains("from", tooLong.Error.Errors.Keys);
    }

    [Fact]
    public async Task EndpointScopedList_ForUnknownOrOtherTenantEndpoint_IsNotFound()
    {
        var foreign = SeedEndpoint(Guid.NewGuid());

        var unknown = await Handler().HandleForEndpointAsync(Query(endpointId: Guid.NewGuid()));
        var otherTenant = await Handler().HandleForEndpointAsync(Query(endpointId: foreign.Id));

        Assert.Equal(ErrorType.NotFound, unknown.Error.Type);
        Assert.Equal(ErrorType.NotFound, otherTenant.Error.Type);
    }

    [Fact]
    public async Task OrganizationList_UnknownEndpointFilter_IsJustEmpty()
    {
        SeedIncident(SeedEndpoint(), Now.AddHours(-2));

        var result = await Handler().HandleAsync(Query(endpointId: Guid.NewGuid()));

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
        Assert.Equal(0, result.Value.TotalCount);
    }

    [Fact]
    public async Task List_MapsOngoingAndClosedIncidents_NewestFirst_OnlyOwnTenant()
    {
        var endpoint = SeedEndpoint();
        var foreign = SeedEndpoint(Guid.NewGuid());
        SeedIncident(foreign, Now.AddHours(-1));
        SeedIncident(endpoint, Now.AddHours(-10), Now.AddHours(-9));
        SeedIncident(endpoint, Now.AddHours(-2));

        var result = await Handler().HandleAsync(Query());

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.TotalCount);
        var ongoing = result.Value.Items[0];
        var closed = result.Value.Items[1];
        Assert.True(ongoing.IsOngoing);
        Assert.Equal(IncidentStatus.Open, ongoing.Status);
        Assert.Equal(7200, ongoing.DurationSeconds);
        Assert.Null(ongoing.EndedAt);
        Assert.False(ongoing.MonitoringPaused);
        Assert.Equal("api", ongoing.EndpointName);
        Assert.False(closed.IsOngoing);
        Assert.Equal(3600, closed.DurationSeconds);
        Assert.Equal(IncidentStatus.ResolvedAutomatically, closed.Status);
        Assert.Equal(Now.AddHours(-9), closed.EndedAt);
    }

    [Fact]
    public async Task OpenIncident_OfInactiveEndpoint_IsMarkedAsMonitoringPaused()
    {
        var endpoint = SeedEndpoint(active: false);
        SeedIncident(endpoint, Now.AddHours(-1));

        var result = await Handler().HandleAsync(Query());

        Assert.True(result.Value.Items.Single().MonitoringPaused);
    }

    [Fact]
    public async Task StatusFilter_SeparatesOpenFromClosed_AndPaginationWorks()
    {
        var endpoint = SeedEndpoint();
        SeedIncident(endpoint, Now.AddHours(-5), Now.AddHours(-4));
        SeedIncident(endpoint, Now.AddHours(-3), Now.AddHours(-2));
        SeedIncident(endpoint, Now.AddHours(-1));

        var open = await Handler().HandleAsync(Query(status: "open"));
        var closed = await Handler().HandleAsync(Query(status: "CLOSED", pageSize: 1, page: 2));

        Assert.Single(open.Value.Items);
        Assert.Equal(2, closed.Value.TotalCount);
        Assert.Single(closed.Value.Items);
        Assert.Equal(2, closed.Value.Page);
    }

    [Fact]
    public async Task GetIncident_FromOtherTenant_IsNotFound_AndOwnIsReturned()
    {
        var own = SeedEndpoint();
        var mine = SeedIncident(own, Now.AddHours(-1));
        var foreign = SeedIncident(SeedEndpoint(Guid.NewGuid()), Now.AddHours(-1));
        var handler = new GetIncidentHandler(_incidents, new FakeCurrentUser(_tenant), _time);

        var found = await handler.HandleAsync(mine.Id);
        var denied = await handler.HandleAsync(foreign.Id);
        var unknown = await handler.HandleAsync(Guid.NewGuid());

        Assert.True(found.IsSuccess);
        Assert.Equal(mine.Id, found.Value.Id);
        Assert.Equal(ErrorType.NotFound, denied.Error.Type);
        Assert.Equal(denied.Error, unknown.Error);
    }
}
