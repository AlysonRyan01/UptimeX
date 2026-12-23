using UptimeX.Application.Incidents.Queries.GetAvailability;
using UptimeX.Application.Tests.Fakes;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Tests.Incidents;

public sealed class AvailabilityHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly InMemoryEndpointRepository _endpoints = new();
    private readonly InMemoryIncidentRepository _incidents = new();
    private readonly FixedTimeProvider _time = new(Now);

    private Endpoint Seed(Guid? tenant = null)
    {
        var endpoint = Endpoint.Create(tenant ?? _tenant, "api", "https://api.exemplo.com", EndpointHttpMethod.GET, 60, 10, [200], true, null, Now.AddDays(-10)).Value;
        _endpoints.Add(endpoint);
        return endpoint;
    }

    private GetEndpointAvailabilityHandler ForEndpoint() =>
        new(new GetAvailabilityQueryValidator(), _endpoints, _incidents, new FakeCurrentUser(_tenant), _time);

    private GetOrganizationAvailabilityHandler ForOrganization() =>
        new(new GetAvailabilityQueryValidator(), _incidents, new FakeCurrentUser(_tenant), _time);

    [Fact]
    public async Task Defaults_ToLast24Hours()
    {
        var endpoint = Seed();

        var result = await ForEndpoint().HandleAsync(new(endpoint.Id, null, null));

        Assert.Equal(Now, result.Value.To);
        Assert.Equal(Now.AddHours(-24), result.Value.From);
    }

    [Fact]
    public async Task InvalidPeriods_ReturnFieldError()
    {
        var endpoint = Seed();

        var inverted = await ForEndpoint().HandleAsync(new(endpoint.Id, Now, Now.AddDays(-1)));
        var tooLong = await ForOrganization().HandleAsync(new(null, Now.AddDays(-400), Now));
        var limit = await ForOrganization().HandleAsync(new(null, Now.AddDays(-366), Now));

        Assert.Contains("from", inverted.Error.Errors.Keys);
        Assert.Contains("from", tooLong.Error.Errors.Keys);
        Assert.True(limit.IsSuccess);
    }

    [Fact]
    public async Task UnknownOrForeignEndpoint_IsNotFound()
    {
        var foreign = Seed(Guid.NewGuid());

        Assert.Equal(ErrorType.NotFound, (await ForEndpoint().HandleAsync(new(foreign.Id, null, null))).Error.Type);
        Assert.Equal(ErrorType.NotFound, (await ForEndpoint().HandleAsync(new(Guid.NewGuid(), null, null))).Error.Type);
    }

    [Theory]
    [InlineData(86400, 0, 100.0)]
    [InlineData(86400, 864, 99.0)]
    [InlineData(3, 1, 66.67)]
    [InlineData(86400, 90000, 0.0)]
    public async Task Percentage_IsRoundedToTwoDecimals_AndClamped(long monitored, long downtime, double expected)
    {
        var endpoint = Seed();
        _incidents.AvailabilityRows.Add(new EndpointAvailabilityRow(endpoint.Id, monitored, downtime, 1));

        var result = await ForEndpoint().HandleAsync(new(endpoint.Id, null, null));

        Assert.Equal(expected, result.Value.AvailabilityPercent);
    }

    [Fact]
    public async Task NoMonitoredTime_IsNull_ForEndpointAndOrganization()
    {
        var endpoint = Seed();

        var one = await ForEndpoint().HandleAsync(new(endpoint.Id, null, null));
        var org = await ForOrganization().HandleAsync(new(null, null, null));

        Assert.Null(one.Value.AvailabilityPercent);
        Assert.Equal(0, one.Value.MonitoredSeconds);
        Assert.Null(org.Value.AvailabilityPercent);
        Assert.Equal(0, org.Value.EndpointsConsidered);
    }

    [Fact]
    public async Task Organization_IsSimpleMean_WithSummedIncidentsAndDowntime()
    {
        _incidents.AvailabilityRows.Add(new EndpointAvailabilityRow(Guid.NewGuid(), 36000, 3600, 1));   // 90
        _incidents.AvailabilityRows.Add(new EndpointAvailabilityRow(Guid.NewGuid(), 18000, 3600, 2));   // 80
        _incidents.AvailabilityRows.Add(new EndpointAvailabilityRow(Guid.NewGuid(), 0, 0, 0));          // sem tempo monitorado

        var result = await ForOrganization().HandleAsync(new(null, null, null));

        Assert.Equal(85.0, result.Value.AvailabilityPercent);
        Assert.Equal(3, result.Value.IncidentCount);
        Assert.Equal(7200, result.Value.DowntimeSeconds);
        Assert.Equal(54000, result.Value.MonitoredSeconds);
        Assert.Equal(2, result.Value.EndpointsConsidered);
    }
}
