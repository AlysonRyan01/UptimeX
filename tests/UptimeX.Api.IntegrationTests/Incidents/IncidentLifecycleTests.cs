using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;
using UptimeX.Application.Monitoring;
using UptimeX.Application.Monitoring.Commands.RunCheck;
using UptimeX.Infrastructure.Monitoring;

namespace UptimeX.Api.IntegrationTests.Incidents;

[Collection("api")]
public sealed class IncidentLifecycleTests(DatabaseFixture fixture)
{
    private static async Task RepointAsync(HttpClient client, Guid id, string url)
    {
        var response = await client.PutAsJsonAsync($"/api/v1/endpoints/{id}", new
        {
            name = "incidente",
            url,
            method = "GET",
            intervalSeconds = 30,
            timeoutSeconds = 5,
            expectedStatusCodes = new[] { 200 }
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task CyclesAsync(MonitoringTestHost host, int count)
    {
        for (var i = 0; i < count; i++)
        {
            host.Time.Advance(TimeSpan.FromSeconds(31));
            await host.RunCycleAsync();
        }
    }

    [Fact]
    public async Task ThirdFailure_OpensOneIncident_StartingAtTheFirstFailure_AndNoDuplicatesAfterwards()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");

        await host.RunCycleAsync();
        await CyclesAsync(host, 1);
        Assert.Equal(0, await host.CountIncidentsAsync(id));
        await CyclesAsync(host, 4);

        var incident = Assert.Single(await host.GetIncidentsAsync(id));
        Assert.Equal("Open", incident.Status);
        Assert.Null(incident.EndedAt);

        using var checks = await host.GetChecksAsync(client, id, "?pageSize=100");
        var firstFailure = checks.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("startedAt").GetDateTimeOffset())
            .Min();
        Assert.True(Math.Abs((incident.StartedAt - firstFailure).TotalSeconds) < 1);
    }

    [Fact]
    public async Task Recovery_ClosesTheIncident_WithCoherentDuration_AndANewOutageOpensAnotherOne()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var bad = $"{host.Target.BaseUrl}/status/500";
        var good = $"{host.Target.BaseUrl}/status/200";
        var id = await host.CreateEndpointAsync(client, bad);
        await host.RunCycleAsync();
        await CyclesAsync(host, 2);
        Assert.Equal(1, await host.CountIncidentsAsync(id, "Open"));

        await RepointAsync(client, id, good);
        await CyclesAsync(host, 1);

        var closed = Assert.Single(await host.GetIncidentsAsync(id));
        Assert.Equal("ResolvedAutomatically", closed.Status);
        Assert.NotNull(closed.EndedAt);
        Assert.True(closed.EndedAt > closed.StartedAt);
        using (var endpoint = await host.GetEndpointAsync(client, id))
        {
            Assert.Equal("Online", endpoint.RootElement.GetProperty("health").GetProperty("state").GetString());
        }

        await RepointAsync(client, id, bad);
        await CyclesAsync(host, 3);

        var incidents = await host.GetIncidentsAsync(id);
        Assert.Equal(2, incidents.Count);
        Assert.Equal(1, await host.CountIncidentsAsync(id, "Open"));
        Assert.True(incidents[1].StartedAt > incidents[0].EndedAt);
    }

    [Fact]
    public async Task FailuresBelowTheThreshold_NeverOpenAnIncident()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");

        await host.RunCycleAsync();
        await CyclesAsync(host, 1);
        await RepointAsync(client, id, $"{host.Target.BaseUrl}/status/200");
        await CyclesAsync(host, 1);

        Assert.Equal(0, await host.CountIncidentsAsync(id));
    }

    [Fact]
    public async Task RestartingTheService_KeepsExactlyOneOpenIncident()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");
        await host.RunCycleAsync();
        await CyclesAsync(host, 2);
        Assert.Equal(1, await host.CountIncidentsAsync(id, "Open"));

        // Segunda instância sobre o mesmo banco = serviço reiniciado.
        using var restarted = new MonitoringWebApplicationFactory(
            host.ConnectionString,
            new Dictionary<string, string?> { ["Monitoring:AllowPrivateDestinations"] = "true" });
        restarted.Time.Advance(host.Time.GetUtcNow() - restarted.Time.GetUtcNow());
        using (var scope = restarted.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<CheckDispatcher>().DispatchAsync();
        }

        await DrainAsync(restarted);

        Assert.Equal(1, await host.CountIncidentsAsync(id));
        Assert.Equal(1, await host.CountIncidentsAsync(id, "Open"));
    }

    [Fact]
    public async Task TwoInstancesRunningInParallel_OpenExactlyOneIncidentPerEndpoint()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var ids = new List<Guid>();
        for (var i = 0; i < 10; i++)
        {
            ids.Add(await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500"));
        }

        using var second = new MonitoringWebApplicationFactory(
            host.ConnectionString,
            new Dictionary<string, string?> { ["Monitoring:AllowPrivateDestinations"] = "true" });
        second.Time.Advance(host.Time.GetUtcNow() - second.Time.GetUtcNow());

        for (var round = 0; round < 4; round++)
        {
            await Task.WhenAll(DispatchAsync(host.Factory), DispatchAsync(second));
            await Task.WhenAll(host.DrainAsync(), DrainAsync(second));
            host.Time.Advance(TimeSpan.FromSeconds(31));
            second.Time.Advance(TimeSpan.FromSeconds(31));
        }

        foreach (var id in ids)
        {
            Assert.Equal(1, await host.CountIncidentsAsync(id));
        }
    }

    private static async Task DispatchAsync(MonitoringWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<CheckDispatcher>().DispatchAsync();
    }

    private static async Task DrainAsync(MonitoringWebApplicationFactory factory)
    {
        var queue = factory.Services.GetRequiredService<CheckWorkQueue>();
        while (queue.Reader.TryRead(out var work))
        {
            using var scope = factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<RunCheckHandler>().HandleAsync(work);
            queue.Complete();
        }
    }
}
