using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Application.Abstractions;
using UptimeX.Domain.Repositories;

namespace UptimeX.Api.IntegrationTests.Monitoring;

[Collection("api")]
public sealed class ManualCheckTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task Post_Returns202_AndManualCheckAppearsInHistory()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200", intervalSeconds: 3600);

        var response = await client.PostAsync($"/api/v1/endpoints/{id}/checks", null);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        await host.DrainAsync();

        using var history = await host.GetChecksAsync(client, id);
        Assert.Equal(1, history.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal("Manual", history.RootElement.GetProperty("items")[0].GetProperty("origin").GetString());
        using var endpoint = await host.GetEndpointAsync(client, id);
        Assert.Equal("Online", endpoint.RootElement.GetProperty("health").GetProperty("state").GetString());
    }

    [Fact]
    public async Task DuplicateWhileInProgress_Returns409_WithoutExtraExecution()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200", intervalSeconds: 3600);

        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsync($"/api/v1/endpoints/{id}/checks", null)).StatusCode);
        var second = await client.PostAsync($"/api/v1/endpoints/{id}/checks", null);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        using var problem = await second.ReadJsonDocumentAsync();
        Assert.Equal("check_in_progress", problem.RootElement.GetProperty("code").GetString());
        await host.DrainAsync();
        Assert.Equal(1, await host.CountChecksAsync(id));
    }

    [Fact]
    public async Task PausedEndpoint_Returns409Paused()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200", active: false);

        var response = await client.PostAsync($"/api/v1/endpoints/{id}/checks", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var problem = await response.ReadJsonDocumentAsync();
        Assert.Equal("endpoint_paused", problem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Manual_DoesNotShiftAutomaticSchedule()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200", intervalSeconds: 30);
        await host.RunCycleAsync(); // automática em t0

        host.Time.Advance(TimeSpan.FromSeconds(20));
        await client.PostAsync($"/api/v1/endpoints/{id}/checks", null);
        await host.DrainAsync();

        host.Time.Advance(TimeSpan.FromSeconds(11)); // t0 + 31 s: a automática vence mesmo após a manual
        Assert.Equal(1, await host.RunCycleAsync());
        Assert.Equal(3, await host.CountChecksAsync(id));
    }

    [Fact]
    public async Task ExceedingUserLimit_Returns429WithRetryAfter()
    {
        await using var host = await MonitoringTestHost.CreateAsync(
            fixture,
            new Dictionary<string, string?> { ["Monitoring:ManualChecksPerMinute"] = "2" });
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant, Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200", intervalSeconds: 3600);

        for (var i = 0; i < 2; i++)
        {
            await client.PostAsync($"/api/v1/endpoints/{id}/checks", null);
            await host.DrainAsync();
        }

        var limited = await client.PostAsync($"/api/v1/endpoints/{id}/checks", null);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));

        var otherUser = host.ClientFor(tenant, Guid.NewGuid());
        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await otherUser.PostAsync($"/api/v1/endpoints/{id}/checks", null)).StatusCode);
    }

    [Fact]
    public async Task OtherTenantAndUnknownId_Return404()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var owner = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(owner, $"{host.Target.BaseUrl}/status/200");
        var intruder = host.ClientFor(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, (await intruder.PostAsync($"/api/v1/endpoints/{id}/checks", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.PostAsync($"/api/v1/endpoints/{Guid.NewGuid()}/checks", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.GetAsync($"/api/v1/endpoints/{id}/checks")).StatusCode);
    }
}
