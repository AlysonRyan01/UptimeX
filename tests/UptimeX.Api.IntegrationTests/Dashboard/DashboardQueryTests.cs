using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;

namespace UptimeX.Api.IntegrationTests.Dashboard;

[Collection("api")]
public sealed class DashboardQueryTests(DatabaseFixture fixture)
{
    private static async Task<JsonElement> DashboardAsync(HttpClient client, string query = "")
    {
        var response = await client.GetAsync($"/api/v1/dashboard{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.ReadJsonDocumentAsync()).RootElement;
    }

    private static int Count(JsonElement dashboard, string state) =>
        dashboard.GetProperty("endpoints").GetProperty(state).GetInt32();

    [Fact]
    public async Task EmptyOrganization_HasZeroCountsAndNoMetrics()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);

        var dashboard = await DashboardAsync(host.ClientFor(Guid.NewGuid()));

        Assert.Equal("24h", dashboard.GetProperty("period").GetString());
        Assert.Equal(0, Count(dashboard, "total"));
        Assert.Equal(JsonValueKind.Null, dashboard.GetProperty("availabilityPercent").ValueKind);
        Assert.Equal(JsonValueKind.Null, dashboard.GetProperty("averageResponseTimeMs").ValueKind);
        Assert.Empty(dashboard.GetProperty("activeIncidents").EnumerateArray());
        Assert.Empty(dashboard.GetProperty("recentChecks").EnumerateArray());
    }

    [Fact]
    public async Task Counts_CoverEveryState_AndIgnoreDeletedEndpoints()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        var broken = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");
        for (var i = 0; i < 3; i++)
        {
            host.Time.Advance(TimeSpan.FromSeconds(31));
            await host.RunCycleAsync();
        }

        await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200", active: false);
        var deleted = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        Assert.True((await client.DeleteAsync($"/api/v1/endpoints/{deleted}")).IsSuccessStatusCode);

        var dashboard = await DashboardAsync(client);

        Assert.Equal(4, Count(dashboard, "total"));
        Assert.Equal(1, Count(dashboard, "online"));
        Assert.Equal(1, Count(dashboard, "offline"));
        Assert.Equal(1, Count(dashboard, "waiting"));
        Assert.Equal(1, Count(dashboard, "paused"));
        Assert.Equal(1, dashboard.GetProperty("activeIncidentCount").GetInt32());
        Assert.Equal(broken, dashboard.GetProperty("activeIncidents")[0].GetProperty("endpointId").GetGuid());
    }

    [Theory]
    [InlineData("24h", 100.0, 1)]
    [InlineData("7d", 200.0, 7)]
    [InlineData("30d", 300.0, 30)]
    public async Task ResponseTimeAndAvailability_FollowThePeriod(string period, double expectedAverage, int days)
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var endpoint = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        var now = host.Time.GetUtcNow();
        await host.SetEndpointCreatedAsync(endpoint, now.AddDays(-60));
        await DashboardSeed.ChecksAsync(host.ConnectionString, tenant, endpoint, now.AddHours(-1), 1, 100);
        await DashboardSeed.ChecksAsync(host.ConnectionString, tenant, endpoint, now.AddDays(-3), 1, 300);
        await DashboardSeed.ChecksAsync(host.ConnectionString, tenant, endpoint, now.AddDays(-20), 1, 500);
        // Sem resposta: não entra na média.
        await DashboardSeed.ChecksAsync(host.ConnectionString, tenant, endpoint, now.AddHours(-2), 1, null);
        await host.SeedIncidentAsync(tenant, endpoint, now.AddHours(-12), now.AddHours(-6));

        var dashboard = await DashboardAsync(client, $"?period={period}");

        Assert.Equal(expectedAverage, dashboard.GetProperty("averageResponseTimeMs").GetDouble());
        var expectedPercent = 100d * (1 - 6d / (24 * days));
        Assert.InRange(dashboard.GetProperty("availabilityPercent").GetDouble(), expectedPercent - 0.01, expectedPercent + 0.01);

        // Mesmo número que a tela de incidentes mostra para o mesmo período.
        var from = dashboard.GetProperty("from").GetDateTimeOffset();
        var to = dashboard.GetProperty("to").GetDateTimeOffset();
        var response = await client.GetAsync(
            $"/api/v1/incidents/availability?from={Uri.EscapeDataString(from.ToString("O"))}&to={Uri.EscapeDataString(to.ToString("O"))}");
        using var availability = await response.ReadJsonDocumentAsync();
        Assert.Equal(
            availability.RootElement.GetProperty("availabilityPercent").GetDouble(),
            dashboard.GetProperty("availabilityPercent").GetDouble());
    }

    [Fact]
    public async Task InvalidPeriod_IsAValidationProblem()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);

        var response = await host.ClientFor(Guid.NewGuid()).GetAsync("/api/v1/dashboard?period=1y");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = await response.ReadJsonDocumentAsync();
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("period", out _));
    }
}
