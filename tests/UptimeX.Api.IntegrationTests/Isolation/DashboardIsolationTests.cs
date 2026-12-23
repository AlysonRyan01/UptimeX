using System.Net;
using System.Net.WebSockets;
using UptimeX.Api.IntegrationTests.Dashboard;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;

namespace UptimeX.Api.IntegrationTests.Isolation;

[Collection("api")]
public sealed class DashboardIsolationTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task DataAndNotices_NeverCrossOrganizations()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        await using var listenerA = await DashboardListener.ConnectAsync(host.Factory, tenantA);
        // O parâmetro tentando escolher outra organização é ignorado.
        await using var listenerB = await DashboardListener.ConnectAsync(host.Factory, tenantB, query: $"tenantId={tenantA}");

        await listenerA.MeasureAsync(async () =>
        {
            var id = await host.CreateEndpointAsync(host.ClientFor(tenantA), $"{host.Target.BaseUrl}/status/500");
            await host.OpenIncidentAsync(host.ClientFor(tenantA), id);
        });
        await Task.Delay(3000);

        Assert.Equal(0, listenerB.Messages);
        using var other = await (await host.ClientFor(tenantB).GetAsync($"/api/v1/dashboard?tenantId={tenantA}"))
            .ReadJsonDocumentAsync();
        Assert.Equal(0, other.RootElement.GetProperty("endpoints").GetProperty("total").GetInt32());
        Assert.Empty(other.RootElement.GetProperty("activeIncidents").EnumerateArray());
        Assert.Empty(other.RootElement.GetProperty("recentChecks").EnumerateArray());
    }

    [Fact]
    public async Task WithoutASession_QueryAndHubAreRefused()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);

        var response = await host.Factory.CreateClient().GetAsync("/api/v1/dashboard");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var refused = await Assert.ThrowsAnyAsync<Exception>(() => DashboardListener.ConnectAsync(host.Factory));
        Assert.True(refused is InvalidOperationException or WebSocketException or HttpRequestException, refused.ToString());
    }
}
