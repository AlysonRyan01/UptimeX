using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Application.Abstractions;
using UptimeX.Application.Monitoring;
using UptimeX.Application.Monitoring.Commands.PurgeOldChecks;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;
using UptimeX.Infrastructure.Monitoring;
using UptimeX.Infrastructure.Persistence;

namespace UptimeX.Api.IntegrationTests.Monitoring;

[Collection("api")]
public sealed class ResilienceTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task SlowEndpoint_DoesNotDelayOthers_WithRealWorkers()
    {
        await using var host = await MonitoringTestHost.CreateAsync(
            fixture,
            new Dictionary<string, string?>
            {
                ["Monitoring:Enabled"] = "true",
                ["Monitoring:DispatchIntervalSeconds"] = "1",
                ["Monitoring:MaxConcurrency"] = "5"
            });
        var client = host.ClientFor(Guid.NewGuid());
        var slow = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/slow/4000", timeoutSeconds: 10);
        var fast = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            fast.Add(await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200"));
        }

        var deadline = DateTimeOffset.UtcNow.AddSeconds(3.5);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var done = 0;
            foreach (var id in fast)
            {
                done += await host.CountChecksAsync(id) > 0 ? 1 : 0;
            }

            if (done == fast.Count)
            {
                break;
            }

            await Task.Delay(200);
        }

        foreach (var id in fast)
        {
            Assert.True(await host.CountChecksAsync(id) >= 1, "endpoint rápido atrasado pelo lento");
        }

        Assert.Equal(0, await host.CountChecksAsync(slow));
    }

    [Fact]
    public async Task LongDowntime_ProducesAtMostOneCatchUpCheckPerEndpoint()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        await host.RunCycleAsync();

        host.Time.Advance(TimeSpan.FromHours(2)); // serviço parado por 2 h
        await host.RunCycleAsync();
        await host.RunCycleAsync();

        Assert.Equal(2, await host.CountChecksAsync(id));
    }

    [Fact]
    public async Task ExpiredLease_RequeuesEndpoint_AfterSimulatedCrash()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200", timeoutSeconds: 5);

        using (var scope = host.Factory.Services.CreateScope())
        {
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<CheckDispatcher>().DispatchAsync());
        }

        var queue = host.Factory.Services.GetRequiredService<CheckWorkQueue>();
        Assert.True(queue.Reader.TryRead(out _)); // o processo "caiu" antes de executar
        queue.Complete();

        host.Time.Advance(TimeSpan.FromSeconds(31)); // vencido, mas a trava (5 + 30 s) ainda vale
        Assert.Equal(0, await host.RunCycleAsync());

        host.Time.Advance(TimeSpan.FromSeconds(10)); // trava expirada
        Assert.Equal(1, await host.RunCycleAsync());
        Assert.Equal(1, await host.CountChecksAsync(id));
    }

    [Fact]
    public async Task TwoInstancesOnSameDatabase_NeverDuplicateChecks()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var ids = new List<Guid>();
        for (var i = 0; i < 20; i++)
        {
            ids.Add(await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200"));
        }

        using var second = new MonitoringWebApplicationFactory(
            host.ConnectionString,
            new Dictionary<string, string?> { ["Monitoring:AllowPrivateDestinations"] = "true" });
        second.Time.Advance(TimeSpan.Zero);

        async Task<int> Dispatch(MonitoringWebApplicationFactory factory)
        {
            using var scope = factory.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<CheckDispatcher>().DispatchAsync();
        }

        var counts = await Task.WhenAll(Dispatch(host.Factory), Dispatch(second));
        Assert.Equal(20, counts.Sum());

        await host.DrainAsync();
        var queue = second.Services.GetRequiredService<CheckWorkQueue>();
        while (queue.Reader.TryRead(out var work))
        {
            using var scope = second.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<UptimeX.Application.Monitoring.Commands.RunCheck.RunCheckHandler>().HandleAsync(work);
            queue.Complete();
        }

        foreach (var id in ids)
        {
            Assert.Equal(1, await host.CountChecksAsync(id));
        }
    }

    [Fact]
    public async Task ConfigurationChanges_ApplyOnNextPass_AndDeletedEndpointStops()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200", intervalSeconds: 3600, timeoutSeconds: 5);
        await host.RunCycleAsync();

        host.Time.Advance(TimeSpan.FromSeconds(31));
        Assert.Equal(0, await host.RunCycleAsync()); // intervalo de 1 h ainda não venceu

        var update = await client.PutAsJsonAsync($"/api/v1/endpoints/{id}", new
        {
            name = "novo",
            url = $"{host.Target.BaseUrl}/status/204",
            method = "GET",
            intervalSeconds = 30,
            timeoutSeconds = 5,
            expectedStatusCodes = new[] { 204 }
        });
        Assert.True(update.IsSuccessStatusCode);
        Assert.Equal(1, await host.RunCycleAsync()); // o novo intervalo vale na hora

        using (var history = await host.GetChecksAsync(client, id))
        {
            var latest = history.RootElement.GetProperty("items")[0];
            Assert.Equal(204, latest.GetProperty("statusCode").GetInt32());
            Assert.True(latest.GetProperty("isSuccess").GetBoolean());
        }

        Assert.True((await client.DeleteAsync($"/api/v1/endpoints/{id}")).IsSuccessStatusCode);
        host.Time.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(0, await host.RunCycleAsync());
        Assert.Equal(2, await host.CountChecksAsync(id)); // histórico preservado
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/endpoints/{id}/checks")).StatusCode);
    }

    [Fact]
    public async Task RetentionPurger_RemovesOnlyExpired_AndKeepsHealth()
    {
        await using var host = await MonitoringTestHost.CreateAsync(
            fixture,
            new Dictionary<string, string?> { ["Monitoring:RetentionDays"] = "30" });
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        await host.RunCycleAsync();
        var now = host.Time.GetUtcNow();

        using (var scope = host.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.CheckResults.AddRange(
                CheckResult.Success(tenant, id, CheckOrigin.Automatic, now.AddDays(-31), 10, 200, 10),
                CheckResult.Success(tenant, id, CheckOrigin.Automatic, now.AddDays(-45), 10, 200, 10),
                CheckResult.Success(tenant, id, CheckOrigin.Automatic, now.AddDays(-29), 10, 200, 10));
            await db.SaveChangesAsync();
        }

        using (var scope = host.Factory.Services.CreateScope())
        {
            Assert.Equal(2, await scope.ServiceProvider.GetRequiredService<RetentionPurger>().PurgeAsync());
        }

        Assert.Equal(2, await host.CountChecksAsync(id)); // a de agora + a de 29 dias
        using var endpoint = await host.GetEndpointAsync(client, id);
        Assert.Equal("Online", endpoint.RootElement.GetProperty("health").GetProperty("state").GetString());
    }
}
