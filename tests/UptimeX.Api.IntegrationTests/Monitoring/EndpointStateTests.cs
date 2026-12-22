using System.Net;
using System.Net.Http.Json;
using UptimeX.Api.IntegrationTests.Infrastructure;

namespace UptimeX.Api.IntegrationTests.Monitoring;

[Collection("api")]
public sealed class EndpointStateTests(DatabaseFixture fixture)
{
    private static string StateOf(System.Text.Json.JsonDocument doc) =>
        doc.RootElement.GetProperty("health").GetProperty("state").GetString()!;

    [Fact]
    public async Task NewEndpoint_IsWaiting_ThenOnlineAfterSuccess()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");

        using (var before = await host.GetEndpointAsync(client, id))
        {
            Assert.Equal("Waiting", StateOf(before));
        }

        await host.RunCycleAsync();

        using var after = await host.GetEndpointAsync(client, id);
        Assert.Equal("Online", StateOf(after));
        Assert.Equal(0, after.RootElement.GetProperty("health").GetProperty("consecutiveFailures").GetInt32());
        Assert.NotEqual(System.Text.Json.JsonValueKind.Null, after.RootElement.GetProperty("health").GetProperty("lastCheckAt").ValueKind);
    }

    [Fact]
    public async Task GoesOfflineOnlyAfterThreshold_AndRecoversOnFirstSuccess()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");

        for (var i = 1; i <= 2; i++)
        {
            await host.RunCycleAsync();
            host.Time.Advance(TimeSpan.FromSeconds(31));
            using var doc = await host.GetEndpointAsync(client, id);
            Assert.Equal("Waiting", StateOf(doc));
            Assert.Equal(i, doc.RootElement.GetProperty("health").GetProperty("consecutiveFailures").GetInt32());
        }

        await host.RunCycleAsync();
        using (var offline = await host.GetEndpointAsync(client, id))
        {
            Assert.Equal("Offline", StateOf(offline));
            Assert.Equal(3, offline.RootElement.GetProperty("health").GetProperty("consecutiveFailures").GetInt32());
        }

        // Aponta para um destino saudável (edição) e verifica de novo.
        var update = await client.PutAsJsonAsync($"/api/v1/endpoints/{id}", new
        {
            name = "recuperado",
            url = $"{host.Target.BaseUrl}/status/200",
            method = "GET",
            intervalSeconds = 30,
            timeoutSeconds = 5,
            expectedStatusCodes = new[] { 200 }
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        host.Time.Advance(TimeSpan.FromSeconds(31));
        await host.RunCycleAsync();

        using var online = await host.GetEndpointAsync(client, id);
        Assert.Equal("Online", StateOf(online));
        Assert.Equal(0, online.RootElement.GetProperty("health").GetProperty("consecutiveFailures").GetInt32());
    }

    [Fact]
    public async Task PauseShowsPaused_AndReactivationResetsToWaiting()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");
        await host.RunCycleAsync();

        var pause = await client.PatchAsJsonAsync($"/api/v1/endpoints/{id}/status", new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, pause.StatusCode);
        using (var paused = await host.GetEndpointAsync(client, id))
        {
            Assert.Equal("Paused", StateOf(paused));
            Assert.Equal(1, paused.RootElement.GetProperty("health").GetProperty("consecutiveFailures").GetInt32());
        }

        host.Time.Advance(TimeSpan.FromSeconds(120));
        Assert.Equal(0, await host.RunCycleAsync());

        var resume = await client.PatchAsJsonAsync($"/api/v1/endpoints/{id}/status", new { isActive = true });
        Assert.Equal(HttpStatusCode.OK, resume.StatusCode);
        using var waiting = await host.GetEndpointAsync(client, id);
        Assert.Equal("Waiting", StateOf(waiting));
        Assert.Equal(0, waiting.RootElement.GetProperty("health").GetProperty("consecutiveFailures").GetInt32());

        Assert.Equal(1, await host.RunCycleAsync()); // nova verificação imediata
    }

    [Fact]
    public async Task ListFiltersByState_AndExposesHealth()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var good = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        var waiting = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200", active: false);
        await client.PatchAsJsonAsync($"/api/v1/endpoints/{waiting}/status", new { isActive = true });
        await host.RunCycleAsync();
        var fresh = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        var paused = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200", active: false);

        async Task<HashSet<Guid>> Ids(string state)
        {
            var response = await client.GetAsync($"/api/v1/endpoints?state={state}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var doc = await response.ReadJsonDocumentAsync();
            return doc.RootElement.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("id").GetGuid()).ToHashSet();
        }

        Assert.Contains(good, await Ids("Online"));
        Assert.Equal([fresh], await Ids("Waiting"));
        Assert.Equal([paused], await Ids("Paused"));
        Assert.Empty(await Ids("Offline"));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/endpoints?state=Nada")).StatusCode);
    }

    [Fact]
    public async Task ThresholdChange_AppliesOnNextCheck()
    {
        await using var host = await MonitoringTestHost.CreateAsync(
            fixture,
            new Dictionary<string, string?> { ["Monitoring:FailureThreshold"] = "1" });
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");

        await host.RunCycleAsync();

        using var doc = await host.GetEndpointAsync(client, id);
        Assert.Equal("Offline", StateOf(doc));
    }
}
