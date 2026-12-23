using System.Net.Http.Json;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;
using static UptimeX.Api.IntegrationTests.Notifications.NotificationFlowSupport;

namespace UptimeX.Api.IntegrationTests.Notifications;

[Collection("api")]
public sealed class ResolutionFlowTests(DatabaseFixture fixture, RabbitMqFixture rabbit)
{
    private static async Task<(Guid EndpointId, Guid IncidentId)> OpenNotifiedAsync(
        MonitoringTestHost host, HttpClient client, int users)
    {
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");
        await host.RunCycleAsync();
        await CyclesAsync(host, 2);
        var incident = await host.GetOpenIncidentIdAsync(id);
        Assert.True(await AllInAsync(host, incident, users, "Sent", "Open"));
        return (id, incident);
    }

    [Fact]
    public async Task AutomaticRecovery_SendsOneResolutionPerNotifiedUser_WithDuration()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture, rabbit: rabbit);
        var tenant = Guid.NewGuid();
        await host.CreateUserAsync(tenant, "Ana", "5511900000001");
        await host.CreateUserAsync(tenant, "Bia", "5511900000002");
        var client = host.ClientFor(tenant);
        var (id, incident) = await OpenNotifiedAsync(host, client, 2);

        await RepointAsync(client, id, $"{host.Target.BaseUrl}/status/200");
        await CyclesAsync(host, 1);

        Assert.True(await AllInAsync(host, incident, 2, "Sent", "Resolution"));
        var resolutionTexts = host.Sender.Sent.Select(item => item.Text).Where(text => text.StartsWith("Endpoint de volta")).ToList();
        Assert.Equal(2, resolutionTexts.Count);
        Assert.All(resolutionTexts, text => Assert.Contains("Duração", text));
    }

    [Fact]
    public async Task ManualResolution_NamesTheResolver_AndNeverSendsTheDescription()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture, rabbit: rabbit);
        var tenant = Guid.NewGuid();
        var ana = await host.CreateUserAsync(tenant, "Ana", "5511900000001");
        var client = host.ClientFor(tenant, ana);
        var (_, incident) = await OpenNotifiedAsync(host, client, 1);

        var response = await client.PostAsJsonAsync($"/api/v1/incidents/{incident}/resolution", new { description = "senha-vazada-no-deploy" });
        response.EnsureSuccessStatusCode();

        Assert.True(await AllInAsync(host, incident, 1, "Sent", "Resolution"));
        var text = host.Sender.Sent.Select(item => item.Text).Single(item => item.StartsWith("Endpoint de volta"));
        Assert.Contains("Ana", text);
        Assert.Contains("descrição", text);
        Assert.DoesNotContain("senha-vazada-no-deploy", text);
    }

    [Fact]
    public async Task DeactivatingOrDeleting_SendsNoResolution()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture, rabbit: rabbit);
        var tenant = Guid.NewGuid();
        await host.CreateUserAsync(tenant, "Ana", "5511900000001");
        var client = host.ClientFor(tenant);
        var (id, incident) = await OpenNotifiedAsync(host, client, 1);

        var deactivate = await client.PatchAsJsonAsync($"/api/v1/endpoints/{id}/status", new { isActive = false });
        deactivate.EnsureSuccessStatusCode();
        var reactivate = await client.PatchAsJsonAsync($"/api/v1/endpoints/{id}/status", new { isActive = true });
        reactivate.EnsureSuccessStatusCode();
        await Task.Delay(3000);

        Assert.DoesNotContain(await host.GetNotificationsAsync(incident), row => row.Kind == "Resolution");
        Assert.Single(host.Sender.Sent);
    }

    [Fact]
    public async Task UserWhoseOpeningFailed_GetsNoResolution()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture, rabbit: rabbit);
        var tenant = Guid.NewGuid();
        await host.CreateUserAsync(tenant, "Ana", "5511900000001");
        host.Sender.Default = UptimeX.Application.Abstractions.WhatsAppSendResult.Rejected;
        var client = host.ClientFor(tenant);
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");
        await host.RunCycleAsync();
        await CyclesAsync(host, 2);
        var incident = await host.GetOpenIncidentIdAsync(id);
        Assert.True(await AllInAsync(host, incident, 1, "Failed", "Open"));

        host.Sender.Default = UptimeX.Application.Abstractions.WhatsAppSendResult.Sent;
        await RepointAsync(client, id, $"{host.Target.BaseUrl}/status/200");
        await CyclesAsync(host, 1);
        await Task.Delay(3000);

        Assert.DoesNotContain(await host.GetNotificationsAsync(incident), row => row.Kind == "Resolution");
        Assert.Empty(host.Sender.Sent);
    }
}
