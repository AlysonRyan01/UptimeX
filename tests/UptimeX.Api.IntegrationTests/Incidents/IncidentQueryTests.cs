using System.Net;
using System.Text.Json;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;

namespace UptimeX.Api.IntegrationTests.Incidents;

[Collection("api")]
public sealed class IncidentQueryTests(DatabaseFixture fixture)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private static async Task<JsonDocument> GetJsonAsync(HttpClient client, string url, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(expected, response.StatusCode);
        return await response.ReadJsonDocumentAsync();
    }

    private static string[] Ids(JsonDocument doc) =>
        doc.RootElement.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetString()!).ToArray();

    [Fact]
    public async Task OrganizationList_IsNewestFirst_PaginatedAndHasCompleteFields()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var endpointId = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        var oldest = await host.SeedIncidentAsync(tenant, endpointId, Now.AddHours(-10), Now.AddHours(-9));
        var middle = await host.SeedIncidentAsync(tenant, endpointId, Now.AddHours(-5), Now.AddHours(-4));
        var newest = await host.SeedIncidentAsync(tenant, endpointId, Now.AddHours(-1), null);

        using var all = await GetJsonAsync(client, "/api/v1/incidents");
        Assert.Equal(new[] { newest, middle, oldest }.Select(id => id.ToString()), Ids(all));
        Assert.Equal(3, all.RootElement.GetProperty("totalCount").GetInt32());

        var first = all.RootElement.GetProperty("items")[0];
        Assert.Equal("Open", first.GetProperty("status").GetString());
        Assert.True(first.GetProperty("isOngoing").GetBoolean());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("endedAt").ValueKind);
        Assert.InRange(first.GetProperty("durationSeconds").GetInt32(), 3500, 3800);
        Assert.Equal(endpointId, first.GetProperty("endpointId").GetGuid());
        Assert.False(string.IsNullOrWhiteSpace(first.GetProperty("endpointName").GetString()));
        Assert.Equal("destino indisponível", first.GetProperty("failureMessage").GetString());

        using var page2 = await GetJsonAsync(client, "/api/v1/incidents?page=2&pageSize=2");
        Assert.Equal(new[] { oldest.ToString() }, Ids(page2));
        Assert.Equal(3, page2.RootElement.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Filters_ByStatus_Endpoint_AndPeriodOverlap()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var a = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        var b = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        var closedA = await host.SeedIncidentAsync(tenant, a, Now.AddHours(-10), Now.AddHours(-9));
        var openA = await host.SeedIncidentAsync(tenant, a, Now.AddHours(-2), null);
        var closedB = await host.SeedIncidentAsync(tenant, b, Now.AddHours(-6), Now.AddHours(-5));

        using (var open = await GetJsonAsync(client, "/api/v1/incidents?status=open"))
        {
            Assert.Equal(new[] { openA.ToString() }, Ids(open));
        }

        using (var closed = await GetJsonAsync(client, "/api/v1/incidents?status=closed"))
        {
            Assert.Equal(new[] { closedB.ToString(), closedA.ToString() }, Ids(closed));
        }

        using (var byEndpoint = await GetJsonAsync(client, $"/api/v1/incidents?endpointId={b}"))
        {
            Assert.Equal(new[] { closedB.ToString() }, Ids(byEndpoint));
        }

        var from = Uri.EscapeDataString(Now.AddHours(-7).ToString("o"));
        var to = Uri.EscapeDataString(Now.AddHours(-4.5).ToString("o"));
        using (var period = await GetJsonAsync(client, $"/api/v1/incidents?from={from}&to={to}"))
        {
            Assert.Equal(new[] { closedB.ToString() }, Ids(period));
        }

        // Um incidente que começou antes do período e continua aberto tem interseção com ele.
        var wideFrom = Uri.EscapeDataString(Now.AddHours(-1).ToString("o"));
        using (var overlap = await GetJsonAsync(client, $"/api/v1/incidents?from={wideFrom}"))
        {
            Assert.Equal(new[] { openA.ToString() }, Ids(overlap));
        }
    }

    [Fact]
    public async Task EndpointList_AndDetail_Work_AndUnknownOrDeletedEndpointIs404()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var a = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        var b = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        var incidentA = await host.SeedIncidentAsync(tenant, a, Now.AddHours(-3), Now.AddHours(-2), description: "causa: deploy");
        await host.SeedIncidentAsync(tenant, b, Now.AddHours(-3), Now.AddHours(-2));

        using (var list = await GetJsonAsync(client, $"/api/v1/endpoints/{a}/incidents"))
        {
            Assert.Equal(new[] { incidentA.ToString() }, Ids(list));
        }

        using (var detail = await GetJsonAsync(client, $"/api/v1/incidents/{incidentA}"))
        {
            Assert.Equal("causa: deploy", detail.RootElement.GetProperty("description").GetString());
            Assert.Equal("ResolvedAutomatically", detail.RootElement.GetProperty("status").GetString());
            Assert.False(detail.RootElement.GetProperty("isOngoing").GetBoolean());
        }

        using (await GetJsonAsync(client, $"/api/v1/incidents/{Guid.NewGuid()}", HttpStatusCode.NotFound))
        {
        }

        using (await GetJsonAsync(client, $"/api/v1/endpoints/{Guid.NewGuid()}/incidents", HttpStatusCode.NotFound))
        {
        }

        Assert.True((await client.DeleteAsync($"/api/v1/endpoints/{b}")).IsSuccessStatusCode);
        using (await GetJsonAsync(client, $"/api/v1/endpoints/{b}/incidents", HttpStatusCode.NotFound))
        {
        }

        // O histórico do endpoint excluído continua na lista da organização.
        using var org = await GetJsonAsync(client, "/api/v1/incidents");
        Assert.Equal(2, org.RootElement.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task InvalidFilters_ReturnPerFieldValidationErrors()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var from = Uri.EscapeDataString(Now.ToString("o"));
        var to = Uri.EscapeDataString(Now.AddDays(-1).ToString("o"));

        foreach (var (query, field) in new[]
                 {
                     ("page=0", "page"),
                     ("pageSize=101", "pageSize"),
                     ("status=abc", "status"),
                     ($"from={from}&to={to}", "from")
                 })
        {
            using var doc = await GetJsonAsync(client, $"/api/v1/incidents?{query}", HttpStatusCode.BadRequest);
            Assert.True(doc.RootElement.GetProperty("errors").TryGetProperty(field, out _), $"campo {field}");
        }
    }

    [Fact]
    public async Task OtherOrganization_NeverSeesIncidents_AndGets404LikeUnknown()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var owner = host.ClientFor(tenant);
        var endpointId = await host.CreateEndpointAsync(owner, $"{host.Target.BaseUrl}/status/200");
        var incident = await host.SeedIncidentAsync(tenant, endpointId, Now.AddHours(-2), null);
        var intruder = host.ClientFor(Guid.NewGuid());

        using var list = await GetJsonAsync(intruder, "/api/v1/incidents");
        Assert.Equal(0, list.RootElement.GetProperty("totalCount").GetInt32());
        using var filtered = await GetJsonAsync(intruder, $"/api/v1/incidents?endpointId={endpointId}");
        Assert.Equal(0, filtered.RootElement.GetProperty("totalCount").GetInt32());

        var foreign = await intruder.GetAsync($"/api/v1/incidents/{incident}");
        var unknown = await intruder.GetAsync($"/api/v1/incidents/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(
            (await foreign.ReadJsonDocumentAsync()).RootElement.GetProperty("title").GetString(),
            (await unknown.ReadJsonDocumentAsync()).RootElement.GetProperty("title").GetString());

        Assert.Equal(HttpStatusCode.NotFound, (await intruder.GetAsync($"/api/v1/endpoints/{endpointId}/incidents")).StatusCode);
    }
}
