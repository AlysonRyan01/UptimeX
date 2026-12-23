using System.Net;
using System.Text.Json;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;

namespace UptimeX.Api.IntegrationTests.Incidents;

[Collection("api")]
public sealed class AvailabilityTests(DatabaseFixture fixture)
{
    // Período fixo no passado: [T0, T0 + 10h]; "agora" nunca entra na conta.
    private static readonly DateTimeOffset To = DateTimeOffset.UtcNow.AddHours(-2);
    private static readonly DateTimeOffset T0 = To.AddHours(-10);

    private static string Period() =>
        $"from={Uri.EscapeDataString(T0.ToString("o"))}&to={Uri.EscapeDataString(To.ToString("o"))}";

    private static async Task<JsonElement> AvailabilityAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync($"{path}?{Period()}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.ReadJsonDocumentAsync()).RootElement.Clone();
    }

    private static async Task<Guid> OldEndpointAsync(MonitoringTestHost host, HttpClient client, DateTimeOffset? created = null)
    {
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        await host.SetEndpointCreatedAsync(id, created ?? T0.AddDays(-1));
        return id;
    }

    private static void AssertPercent(JsonElement body, double expected, int incidents, long downtimeSeconds)
    {
        Assert.InRange(body.GetProperty("availabilityPercent").GetDouble(), expected - 0.01, expected + 0.01);
        Assert.Equal(incidents, body.GetProperty("incidentCount").GetInt32());
        Assert.InRange(body.GetProperty("downtimeSeconds").GetInt64(), downtimeSeconds - 2, downtimeSeconds + 2);
    }

    [Fact]
    public async Task IncidentInside_PartiallyInside_AndOngoing_AreClippedToThePeriod()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var inside = await OldEndpointAsync(host, client);
        var partial = await OldEndpointAsync(host, client);
        var ongoing = await OldEndpointAsync(host, client);
        await host.SeedIncidentAsync(tenant, inside, T0.AddHours(3), T0.AddHours(4));
        await host.SeedIncidentAsync(tenant, partial, T0.AddHours(-1), T0.AddHours(1));
        await host.SeedIncidentAsync(tenant, ongoing, T0.AddHours(8), null);

        AssertPercent(await AvailabilityAsync(client, $"/api/v1/endpoints/{inside}/availability"), 90, 1, 3600);
        AssertPercent(await AvailabilityAsync(client, $"/api/v1/endpoints/{partial}/availability"), 90, 1, 3600);
        AssertPercent(await AvailabilityAsync(client, $"/api/v1/endpoints/{ongoing}/availability"), 80, 1, 7200);
    }

    [Fact]
    public async Task PausedTime_IsDiscountedFromMonitoredAndFromDowntime()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var id = await OldEndpointAsync(host, client);
        await host.SeedPauseAsync(tenant, id, T0.AddHours(2), T0.AddHours(4));
        await host.SeedIncidentAsync(tenant, id, T0.AddHours(3), T0.AddHours(5));

        var body = await AvailabilityAsync(client, $"/api/v1/endpoints/{id}/availability");

        // monitorado = 10h - 2h = 8h; indisponível = 2h - 1h (dentro da pausa) = 1h → 87,5%.
        AssertPercent(body, 87.5, 1, 3600);
        Assert.InRange(body.GetProperty("monitoredSeconds").GetInt64(), 8 * 3600 - 2, 8 * 3600 + 2);
    }

    [Fact]
    public async Task EndpointCreatedMidPeriod_OnlyCountsMonitoredTime_NoIncidents_Is100_AndNoMonitoredTimeIsNull()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var mid = await OldEndpointAsync(host, client, T0.AddHours(5));
        var clean = await OldEndpointAsync(host, client);
        var future = await OldEndpointAsync(host, client, To.AddHours(1));
        await host.SeedIncidentAsync(tenant, mid, T0.AddHours(6), T0.AddHours(7));

        AssertPercent(await AvailabilityAsync(client, $"/api/v1/endpoints/{mid}/availability"), 80, 1, 3600);
        AssertPercent(await AvailabilityAsync(client, $"/api/v1/endpoints/{clean}/availability"), 100, 0, 0);
        var none = await AvailabilityAsync(client, $"/api/v1/endpoints/{future}/availability");
        Assert.Equal(JsonValueKind.Null, none.GetProperty("availabilityPercent").ValueKind);
        Assert.Equal(0, none.GetProperty("monitoredSeconds").GetInt64());
    }

    [Fact]
    public async Task Organization_IsSimpleMean_ExcludesDeletedEndpoints_AndSumsIncidents()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var full = await OldEndpointAsync(host, client);                       // 10h monitorado, 1h fora → 90
        var half = await OldEndpointAsync(host, client, T0.AddHours(5));       // 5h monitorado, 1h fora → 80
        var deleted = await OldEndpointAsync(host, client);
        await host.SeedIncidentAsync(tenant, full, T0.AddHours(1), T0.AddHours(2));
        await host.SeedIncidentAsync(tenant, half, T0.AddHours(6), T0.AddHours(7));
        await host.SeedIncidentAsync(tenant, deleted, T0.AddHours(1), T0.AddHours(9));
        Assert.True((await client.DeleteAsync($"/api/v1/endpoints/{deleted}")).IsSuccessStatusCode);

        var body = await AvailabilityAsync(client, "/api/v1/incidents/availability");

        AssertPercent(body, 85, 2, 7200); // média simples (a ponderada daria 86,67)
        Assert.Equal(2, body.GetProperty("endpointsConsidered").GetInt32());
    }

    [Fact]
    public async Task Defaults_Validation_AndTenantIsolation()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var id = await OldEndpointAsync(host, client);

        var defaults = await client.GetAsync($"/api/v1/endpoints/{id}/availability");
        using (var body = await defaults.ReadJsonDocumentAsync())
        {
            var span = body.RootElement.GetProperty("to").GetDateTimeOffset() - body.RootElement.GetProperty("from").GetDateTimeOffset();
            Assert.InRange(span.TotalHours, 23.99, 24.01);
        }

        var from = Uri.EscapeDataString(To.ToString("o"));
        var to = Uri.EscapeDataString(T0.ToString("o"));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/v1/incidents/availability?from={from}&to={to}")).StatusCode);
        var wide = Uri.EscapeDataString(To.AddDays(-400).ToString("o"));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/v1/incidents/availability?from={wide}&to={from}")).StatusCode);

        var other = host.ClientFor(Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/v1/endpoints/{id}/availability")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/endpoints/{Guid.NewGuid()}/availability")).StatusCode);
        var org = await AvailabilityAsync(other, "/api/v1/incidents/availability");
        Assert.Equal(JsonValueKind.Null, org.GetProperty("availabilityPercent").ValueKind);
    }
}
