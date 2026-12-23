using System.Net.Http.Json;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;

namespace UptimeX.Api.IntegrationTests.Dashboard;

[Collection("api")]
public sealed class DashboardListsTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task Lists_AreOrderedLimitedAndSkipDeletedEndpoints()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var now = host.Time.GetUtcNow();
        var endpoints = new List<Guid>();
        for (var i = 0; i < 12; i++)
        {
            var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200", active: i != 0);
            endpoints.Add(id);
            await host.SeedIncidentAsync(tenant, id, now.AddMinutes(-i - 1), null);
            await DashboardSeed.ChecksAsync(host.ConnectionString, tenant, id, now.AddMinutes(-i), 2);
        }

        var deleted = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        await DashboardSeed.ChecksAsync(host.ConnectionString, tenant, deleted, now.AddSeconds(5), 3);
        Assert.True((await client.DeleteAsync($"/api/v1/endpoints/{deleted}")).IsSuccessStatusCode);

        var resolved = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        var incident = await host.SeedIncidentAsync(tenant, resolved, now, null);
        await host.CreateUserAsync(tenant, "Maria");
        Assert.True((await client.PostAsJsonAsync($"/api/v1/incidents/{incident}/resolution", new { description = "ok" })).IsSuccessStatusCode);

        using var document = await (await client.GetAsync("/api/v1/dashboard")).ReadJsonDocumentAsync();
        var incidents = document.RootElement.GetProperty("activeIncidents").EnumerateArray().ToList();
        var checks = document.RootElement.GetProperty("recentChecks").EnumerateArray().ToList();

        Assert.Equal(12, document.RootElement.GetProperty("activeIncidentCount").GetInt32());
        Assert.Equal(10, incidents.Count);
        Assert.Equal(endpoints[0], incidents[0].GetProperty("endpointId").GetGuid());
        Assert.True(incidents[0].GetProperty("monitoringPaused").GetBoolean());
        Assert.False(incidents[1].GetProperty("monitoringPaused").GetBoolean());
        Assert.DoesNotContain(incidents, item => item.GetProperty("endpointId").GetGuid() == resolved);
        Assert.Equal(20, checks.Count);
        Assert.DoesNotContain(checks, item => item.GetProperty("endpointId").GetGuid() == deleted);
        var times = checks.Select(item => item.GetProperty("startedAtUtc").GetDateTimeOffset()).ToList();
        Assert.Equal(times.OrderByDescending(time => time), times);
        Assert.False(string.IsNullOrEmpty(checks[0].GetProperty("endpointName").GetString()));
    }
}
