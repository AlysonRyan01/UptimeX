using System.Net;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;
using UptimeX.Application.Abstractions;
using static UptimeX.Api.IntegrationTests.Notifications.NotificationFlowSupport;

namespace UptimeX.Api.IntegrationTests.Notifications;

[Collection("api")]
public sealed class IncidentNotificationsTests(DatabaseFixture fixture, RabbitMqFixture rabbit)
{
    [Fact]
    public async Task ListsSentAndFailedNotices_WithoutPhoneNumbers()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture, rabbit: rabbit);
        var tenant = Guid.NewGuid();
        await host.CreateUserAsync(tenant, "Ana Souza", "5511977776666");
        var client = host.ClientFor(tenant);
        host.Sender.Default = WhatsAppSendResult.Rejected;
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");
        await host.RunCycleAsync();
        await CyclesAsync(host, 2);
        var incident = await host.GetOpenIncidentIdAsync(id);
        Assert.True(await AllInAsync(host, incident, 1, "Failed", "Open"));

        var response = await client.GetAsync($"/api/v1/incidents/{incident}/notifications");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("5511977776666", raw);
        using var doc = System.Text.Json.JsonDocument.Parse(raw);
        var item = Assert.Single(doc.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal("Open", item.GetProperty("kind").GetString());
        Assert.Equal("Failed", item.GetProperty("status").GetString());
        Assert.Equal("Ana Souza", item.GetProperty("recipientName").GetString());
        Assert.Equal("rejected_by_provider", item.GetProperty("failureReason").GetString());
        Assert.Equal(1, item.GetProperty("attempts").GetInt32());
    }

    [Fact]
    public async Task ForeignAndUnknownIncidents_ReturnTheSame404()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var owner = host.ClientFor(Guid.NewGuid());
        var stranger = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(owner, $"{host.Target.BaseUrl}/status/500");
        await host.RunCycleAsync();
        await CyclesAsync(host, 2);
        var incident = await host.GetOpenIncidentIdAsync(id);

        var foreign = await stranger.GetAsync($"/api/v1/incidents/{incident}/notifications");
        var unknown = await stranger.GetAsync($"/api/v1/incidents/{Guid.NewGuid()}/notifications");

        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        using var foreignBody = await foreign.ReadJsonDocumentAsync();
        using var unknownBody = await unknown.ReadJsonDocumentAsync();
        foreach (var name in new[] { "title", "status", "detail", "type" })
        {
            Assert.Equal(
                unknownBody.RootElement.GetProperty(name).ToString(),
                foreignBody.RootElement.GetProperty(name).ToString());
        }
    }

    [Fact]
    public async Task EmptyList_ForAnIncidentWithoutNotices()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");
        await host.RunCycleAsync();
        await CyclesAsync(host, 2);
        var incident = await host.GetOpenIncidentIdAsync(id);

        using var doc = await (await client.GetAsync($"/api/v1/incidents/{incident}/notifications")).ReadJsonDocumentAsync();

        Assert.Equal(0, doc.RootElement.GetProperty("items").GetArrayLength());
    }
}
