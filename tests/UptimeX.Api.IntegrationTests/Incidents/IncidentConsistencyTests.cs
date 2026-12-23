using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;

namespace UptimeX.Api.IntegrationTests.Incidents;

[Collection("api")]
public sealed class IncidentConsistencyTests(DatabaseFixture fixture)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private static async Task<JsonDocument> GetAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonDocumentAsync();
    }

    [Fact]
    public async Task Pause_KeepsIncidentOpen_AndFlagsMonitoringPaused_ThenReactivationClosesIt()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var endpointId = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        var incident = await host.SeedIncidentAsync(tenant, endpointId, Now.AddHours(-1), null);

        var pause = await client.PatchAsJsonAsync($"/api/v1/endpoints/{endpointId}/status", new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, pause.StatusCode);

        using (var paused = await GetAsync(client, $"/api/v1/incidents/{incident}"))
        {
            Assert.Equal("Open", paused.RootElement.GetProperty("status").GetString());
            Assert.True(paused.RootElement.GetProperty("monitoringPaused").GetBoolean());
        }

        var resume = await client.PatchAsJsonAsync($"/api/v1/endpoints/{endpointId}/status", new { isActive = true });
        using (var resumed = await resume.ReadJsonDocumentAsync())
        {
            Assert.Equal("Waiting", resumed.RootElement.GetProperty("health").GetProperty("state").GetString());
        }

        using var closed = await GetAsync(client, $"/api/v1/incidents/{incident}");
        Assert.Equal("ClosedByReactivation", closed.RootElement.GetProperty("status").GetString());
        Assert.False(closed.RootElement.GetProperty("isOngoing").GetBoolean());
        Assert.False(closed.RootElement.GetProperty("monitoringPaused").GetBoolean());
    }

    [Fact]
    public async Task NoIncidentIsOpened_WhileEndpointIsPaused()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var endpointId = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500", active: false);

        for (var i = 0; i < 4; i++)
        {
            host.Time.Advance(TimeSpan.FromSeconds(31));
            await host.RunCycleAsync();
        }

        Assert.Equal(0, await host.CountIncidentsAsync(endpointId));
    }

    [Fact]
    public async Task Deletion_ClosesIncident_KeepsItInOrgList_AndEndpointListIs404()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var endpointId = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        var incident = await host.SeedIncidentAsync(tenant, endpointId, Now.AddHours(-1), null);

        Assert.True((await client.DeleteAsync($"/api/v1/endpoints/{endpointId}")).IsSuccessStatusCode);

        using var detail = await GetAsync(client, $"/api/v1/incidents/{incident}");
        Assert.Equal("ClosedByDeletion", detail.RootElement.GetProperty("status").GetString());
        using var org = await GetAsync(client, "/api/v1/incidents");
        Assert.Equal(1, org.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/endpoints/{endpointId}/incidents")).StatusCode);
    }

    [Fact]
    public async Task OtherOrganization_SeesNothing_AndGetsSame404AsUnknownId()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var owner = host.ClientFor(tenant);
        var endpointId = await host.CreateEndpointAsync(owner, $"{host.Target.BaseUrl}/status/200");
        var incident = await host.SeedIncidentAsync(tenant, endpointId, Now.AddHours(-1), null);
        var other = host.ClientFor(Guid.NewGuid());

        using var list = await GetAsync(other, "/api/v1/incidents");
        Assert.Equal(0, list.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/v1/incidents/{incident}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/v1/incidents/{Guid.NewGuid()}")).StatusCode);
    }
}
