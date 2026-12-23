using System.Net;
using System.Net.Http.Json;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;
using static UptimeX.Api.IntegrationTests.Notifications.NotificationFlowSupport;

namespace UptimeX.Api.IntegrationTests.Notifications;

[Collection("api")]
public sealed class PreferencesTests(DatabaseFixture fixture, RabbitMqFixture rabbit)
{
    [Fact]
    public async Task Defaults_UpdateAndMute_RoundTrip()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant, Guid.NewGuid());
        var endpoint = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");

        using (var defaults = await (await client.GetAsync("/api/v1/notifications/preferences")).ReadJsonDocumentAsync())
        {
            Assert.True(defaults.RootElement.GetProperty("incidentAlertsEnabled").GetBoolean());
            Assert.Equal(0, defaults.RootElement.GetProperty("mutedEndpointIds").GetArrayLength());
        }

        var updated = await client.PutAsJsonAsync("/api/v1/notifications/preferences", new { incidentAlertsEnabled = false });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsync($"/api/v1/notifications/preferences/muted-endpoints/{endpoint}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsync($"/api/v1/notifications/preferences/muted-endpoints/{endpoint}", null)).StatusCode);

        using (var current = await (await client.GetAsync("/api/v1/notifications/preferences")).ReadJsonDocumentAsync())
        {
            Assert.False(current.RootElement.GetProperty("incidentAlertsEnabled").GetBoolean());
            Assert.Equal(endpoint, Assert.Single(current.RootElement.GetProperty("mutedEndpointIds").EnumerateArray()).GetGuid());
        }

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/v1/notifications/preferences/muted-endpoints/{endpoint}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/v1/notifications/preferences/muted-endpoints/{endpoint}")).StatusCode);
        using var after = await (await client.GetAsync("/api/v1/notifications/preferences")).ReadJsonDocumentAsync();
        Assert.Equal(0, after.RootElement.GetProperty("mutedEndpointIds").GetArrayLength());
    }

    [Fact]
    public async Task Muting_UnknownOrForeignEndpoint_Is404_AndMissingFlagIs400()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var mine = host.ClientFor(Guid.NewGuid());
        var other = host.ClientFor(Guid.NewGuid());
        var foreign = await host.CreateEndpointAsync(other, $"{host.Target.BaseUrl}/status/200");

        Assert.Equal(HttpStatusCode.NotFound, (await mine.PutAsync($"/api/v1/notifications/preferences/muted-endpoints/{foreign}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await mine.PutAsync($"/api/v1/notifications/preferences/muted-endpoints/{Guid.NewGuid()}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await mine.DeleteAsync($"/api/v1/notifications/preferences/muted-endpoints/{foreign}")).StatusCode);

        var invalid = await mine.PutAsJsonAsync("/api/v1/notifications/preferences", new { });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var problem = await invalid.ReadJsonDocumentAsync();
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("incidentAlertsEnabled", out _));
    }

    [Fact]
    public async Task PreferencesBelongToTheUser_NotToTheOrganization()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var first = host.ClientFor(tenant, Guid.NewGuid());
        var second = host.ClientFor(tenant, Guid.NewGuid());

        await first.PutAsJsonAsync("/api/v1/notifications/preferences", new { incidentAlertsEnabled = false });

        using var seenBySecond = await (await second.GetAsync("/api/v1/notifications/preferences")).ReadJsonDocumentAsync();
        Assert.True(seenBySecond.RootElement.GetProperty("incidentAlertsEnabled").GetBoolean());
    }

    [Fact]
    public async Task UsersWhoTurnedOffOrMuted_ReceiveNothing_WhileOthersDo_AndResolutionStillReachesTheNotified()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture, rabbit: rabbit);
        var tenant = Guid.NewGuid();
        var off = await host.CreateUserAsync(tenant, "Desligou", "5511900000001");
        var muted = await host.CreateUserAsync(tenant, "Silenciou", "5511900000002");
        var normal = await host.CreateUserAsync(tenant, "Normal", "5511900000003");
        var offClient = host.ClientFor(tenant, off);
        var mutedClient = host.ClientFor(tenant, muted);
        var client = host.ClientFor(tenant, normal);
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");
        await offClient.PutAsJsonAsync("/api/v1/notifications/preferences", new { incidentAlertsEnabled = false });
        await mutedClient.PutAsync($"/api/v1/notifications/preferences/muted-endpoints/{id}", null);

        await host.RunCycleAsync();
        await CyclesAsync(host, 2);
        var incident = await host.GetOpenIncidentIdAsync(id);

        Assert.True(await AllInAsync(host, incident, 1, "Sent", "Open"));
        Assert.Equal("5511900000003", Assert.Single(host.Sender.Sent).Number);

        // Mudar a preferência depois do aviso de abertura não retira o aviso de resolução.
        await client.PutAsJsonAsync("/api/v1/notifications/preferences", new { incidentAlertsEnabled = false });
        await RepointAsync(client, id, $"{host.Target.BaseUrl}/status/200");
        await CyclesAsync(host, 1);

        Assert.True(await AllInAsync(host, incident, 1, "Sent", "Resolution"));
    }

    [Fact]
    public async Task AnonymousRequests_AreRejected()
    {
        var client = fixture.CreateAnonymousClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/notifications/preferences")).StatusCode);
    }
}
