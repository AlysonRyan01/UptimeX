using System.Net.Http.Json;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;

namespace UptimeX.Api.IntegrationTests.Dashboard;

[Collection("api")]
public sealed class DashboardRealtimeTests(DatabaseFixture fixture, RedisFixture redis)
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task EveryChange_ReachesAnOpenDashboard_Within5Seconds()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant, await host.CreateUserAsync(tenant, "Maria"));
        await using var listener = await DashboardListener.ConnectAsync(host.Factory, tenant);
        var url = $"{host.Target.BaseUrl}/status/500";
        var id = Guid.Empty;

        async Task Expect(Func<Task> action) => Assert.InRange(await listener.MeasureAsync(action), TimeSpan.Zero, Deadline);

        await Expect(async () => id = await host.CreateEndpointAsync(client, url));
        await Expect(async () => await host.RunCycleAsync());
        await Expect(async () => Assert.True((await client.PutAsJsonAsync($"/api/v1/endpoints/{id}", new
        {
            name = "renomeado",
            url,
            method = "GET",
            intervalSeconds = 30,
            timeoutSeconds = 5,
            expectedStatusCodes = new[] { 200 }
        })).IsSuccessStatusCode));

        var incident = await host.OpenIncidentAsync(client, id);
        await Expect(async () => Assert.True((await client.PostAsJsonAsync(
            $"/api/v1/incidents/{incident}/resolution", new { description = "ok" })).IsSuccessStatusCode));
        await Expect(async () => Assert.True((await client.PatchJsonAsync(
            $"/api/v1/endpoints/{id}/status", new { isActive = false })).IsSuccessStatusCode));
        await Expect(async () => Assert.True((await client.DeleteAsync($"/api/v1/endpoints/{id}")).IsSuccessStatusCode));
    }

    [Fact]
    public async Task Bursts_AreGrouped_AndTheLastNoticeIsNotLost()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        await using var listener = await DashboardListener.ConnectAsync(host.Factory, tenant);

        for (var i = 0; i < 15; i++)
        {
            await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        }

        var afterLastChange = listener.Messages;
        await Task.Delay(3000);

        Assert.True(listener.Messages >= 1);
        Assert.True(listener.Messages >= afterLastChange);
        Assert.InRange(listener.Messages, 1, 4);
    }

    [Fact]
    public async Task WithRedis_AChangeOnOneInstance_ReachesTheOther()
    {
        var settings = new Dictionary<string, string?> { ["Redis:ConnectionString"] = redis.ConnectionString };
        await using var host = await MonitoringTestHost.CreateAsync(fixture, settings);
        using var second = host.StartInstance(settings);
        var tenant = Guid.NewGuid();
        await using var listener = await DashboardListener.ConnectAsync(second, tenant);

        var elapsed = await listener.MeasureAsync(async () =>
            await host.CreateEndpointAsync(host.ClientFor(tenant), $"{host.Target.BaseUrl}/status/200"));

        Assert.InRange(elapsed, TimeSpan.Zero, Deadline);
    }

    [Fact]
    public async Task UnavailableRedis_DoesNotAffectChanges()
    {
        var settings = new Dictionary<string, string?> { ["Redis:ConnectionString"] = "localhost:1,connectTimeout=500" };
        await using var host = await MonitoringTestHost.CreateAsync(fixture, settings);
        var client = host.ClientFor(Guid.NewGuid());

        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        await host.RunCycleAsync();

        Assert.Equal(1, await host.CountChecksAsync(id));
    }
}
