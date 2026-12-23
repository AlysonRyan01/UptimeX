using UptimeX.Application.Dashboard.Queries.GetDashboard;
using UptimeX.Application.Tests.Fakes;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Tests.Dashboard;

public sealed class GetDashboardHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly InMemoryEndpointRepository _endpoints = new();
    private readonly InMemoryCheckResultRepository _checks = new();
    private readonly InMemoryIncidentRepository _incidents = new();

    private GetDashboardHandler Handler() =>
        new(new GetDashboardQueryValidator(), _endpoints, _checks, _incidents, new FakeCurrentUser(_tenant), new FixedTimeProvider(Now));

    private void Check(int responseTimeMs, TimeSpan age, Guid? tenant = null) =>
        _checks.Add(CheckResult.Success(tenant ?? _tenant, Guid.NewGuid(), CheckOrigin.Automatic, Now - age, responseTimeMs, 200, responseTimeMs));

    [Theory]
    [InlineData(null, "24h", 1)]
    [InlineData("24h", "24h", 1)]
    [InlineData("7d", "7d", 7)]
    [InlineData("30d", "30d", 30)]
    public async Task Period_DefaultsTo24Hours_AndDefinesTheWindow(string? requested, string expected, int days)
    {
        var result = await Handler().HandleAsync(new(requested));

        Assert.Equal(expected, result.Value.Period);
        Assert.Equal(Now.AddDays(-days), result.Value.From);
        Assert.Equal(Now, result.Value.To);
        Assert.Equal((Now.AddDays(-days), Now), _checks.AveragedPeriod);
    }

    [Fact]
    public async Task UnknownPeriod_IsAFieldError()
    {
        var result = await Handler().HandleAsync(new("1y"));

        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("period", result.Error.Errors.Keys);
    }

    [Fact]
    public async Task WithoutData_MetricsAreNull()
    {
        var result = await Handler().HandleAsync(new(null));

        Assert.Null(result.Value.AvailabilityPercent);
        Assert.Null(result.Value.AverageResponseTimeMs);
        Assert.Equal(0, result.Value.Endpoints.Total);
    }

    [Fact]
    public async Task Metrics_ComeFromTheOrganizationData()
    {
        _endpoints.StateCounts = new EndpointStateCounts(Online: 3, Offline: 1, Waiting: 2, Paused: 4);
        _incidents.AvailabilityRows.Add(new EndpointAvailabilityRow(Guid.NewGuid(), 100, 0, 0));
        _incidents.AvailabilityRows.Add(new EndpointAvailabilityRow(Guid.NewGuid(), 100, 50, 1));
        Check(100, TimeSpan.FromHours(1));
        Check(101, TimeSpan.FromHours(2));
        Check(101, TimeSpan.FromHours(3));
        Check(9000, TimeSpan.FromDays(2));
        Check(9000, TimeSpan.FromHours(1), Guid.NewGuid());

        var result = await Handler().HandleAsync(new(null));

        Assert.Equal(10, result.Value.Endpoints.Total);
        Assert.Equal(75, result.Value.AvailabilityPercent);
        Assert.Equal(100.67, result.Value.AverageResponseTimeMs);
    }

    [Fact]
    public async Task Lists_AreLimited_AndTheIncidentCountIsTheTotal()
    {
        for (var i = 0; i < 12; i++)
        {
            _incidents.Add(Incident.Open(_tenant, Guid.NewGuid(), Now.AddMinutes(-i - 1), "falha", Now));
        }

        for (var i = 0; i < 25; i++)
        {
            Check(100, TimeSpan.FromMinutes(i));
        }

        var result = await Handler().HandleAsync(new(null));

        Assert.Equal(12, result.Value.ActiveIncidentCount);
        Assert.Equal(10, result.Value.ActiveIncidents.Count);
        Assert.Equal(60, result.Value.ActiveIncidents[0].DurationSeconds);
        Assert.Equal(20, result.Value.RecentChecks.Count);
    }
}
