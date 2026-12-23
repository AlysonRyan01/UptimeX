using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;

namespace UptimeX.Api.IntegrationTests.Incidents;

[Collection("api")]
public sealed class ManualResolutionTests(DatabaseFixture fixture)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private static Task<HttpResponseMessage> ResolveAsync(HttpClient client, Guid id, string? description) =>
        client.PostAsJsonAsync($"/api/v1/incidents/{id}/resolution", new { description });

    [Fact]
    public async Task Resolve_Returns200WithResolver_RepeatReturns409_AndInvalidDescriptionsReturn400()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var endpointId = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        var incident = await host.SeedIncidentAsync(tenant, endpointId, Now.AddHours(-1), null);

        foreach (var invalid in new[] { "", "   ", new string('a', 1001) })
        {
            var bad = await ResolveAsync(client, incident, invalid);
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
            using var doc = await bad.ReadJsonDocumentAsync();
            Assert.True(doc.RootElement.GetProperty("errors").TryGetProperty("description", out _));
        }

        var ok = await ResolveAsync(client, incident, "Causa: deploy com erro");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        using (var body = await ok.ReadJsonDocumentAsync())
        {
            Assert.Equal("ResolvedManually", body.RootElement.GetProperty("status").GetString());
            Assert.Equal("Causa: deploy com erro", body.RootElement.GetProperty("description").GetString());
            Assert.False(body.RootElement.GetProperty("isOngoing").GetBoolean());
            Assert.True(body.RootElement.TryGetProperty("resolvedBy", out _));
        }

        var again = await ResolveAsync(client, incident, "de novo");
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        using var conflict = await again.ReadJsonDocumentAsync();
        Assert.Equal("incident_already_closed", conflict.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task OffEndpoint_AfterManualResolve_GetsNoNewIncidentUntilItRecoversAndFailsAgain()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var endpointId = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");
        for (var i = 0; i < 6; i++)
        {
            host.Time.Advance(TimeSpan.FromSeconds(31));
            await host.RunCycleAsync();
        }

        var incident = Assert.Single(await host.GetIncidentsAsync(endpointId));
        Assert.Equal(HttpStatusCode.OK, (await ResolveAsync(client, incident.Id, "tratado")).StatusCode);

        for (var i = 0; i < 4; i++)
        {
            host.Time.Advance(TimeSpan.FromSeconds(31));
            await host.RunCycleAsync();
        }

        Assert.Equal(1, await host.CountIncidentsAsync(endpointId));
    }

    [Fact]
    public async Task EditingDescription_OfAutoResolvedIncident_KeepsStartEndAndStatus()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var endpointId = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        var start = Now.AddHours(-3);
        var end = Now.AddHours(-2);
        var incident = await host.SeedIncidentAsync(tenant, endpointId, start, end);

        var response = await client.PutAsJsonAsync($"/api/v1/incidents/{incident}/description", new { description = "rede instável" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.ReadJsonDocumentAsync();
        Assert.Equal("rede instável", body.RootElement.GetProperty("description").GetString());
        Assert.Equal("ResolvedAutomatically", body.RootElement.GetProperty("status").GetString());
        Assert.True(Math.Abs((body.RootElement.GetProperty("startedAt").GetDateTimeOffset() - start).TotalSeconds) < 1);
        Assert.True(Math.Abs((body.RootElement.GetProperty("endedAt").GetDateTimeOffset() - end).TotalSeconds) < 1);

        var empty = await client.PutAsJsonAsync($"/api/v1/incidents/{incident}/description", new { description = "" });
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }

    [Fact]
    public async Task TwoSimultaneousResolves_OneSucceeds_OneConflicts()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var endpointId = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        var incident = await host.SeedIncidentAsync(tenant, endpointId, Now.AddHours(-1), null);

        var responses = await Task.WhenAll(
            ResolveAsync(client, incident, "a"),
            ResolveAsync(client, incident, "b"));

        var codes = responses.Select(response => response.StatusCode).OrderBy(code => code).ToArray();
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], codes);
        Assert.Equal(1, await host.CountIncidentsAsync(endpointId, "ResolvedManually"));
    }

    [Fact]
    public async Task OtherOrganization_ResolvingOrEditing_GetsNotFound_AndIncidentStaysOpen()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var owner = host.ClientFor(tenant);
        var endpointId = await host.CreateEndpointAsync(owner, $"{host.Target.BaseUrl}/status/200");
        var incident = await host.SeedIncidentAsync(tenant, endpointId, Now.AddHours(-1), null);
        var other = host.ClientFor(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, (await ResolveAsync(other, incident, "x")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await other.PutAsJsonAsync($"/api/v1/incidents/{incident}/description", new { description = "x" })).StatusCode);
        Assert.Equal(1, await host.CountIncidentsAsync(endpointId, "Open"));
    }
}
