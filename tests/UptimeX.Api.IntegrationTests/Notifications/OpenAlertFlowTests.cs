using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;
using static UptimeX.Api.IntegrationTests.Notifications.NotificationFlowSupport;

namespace UptimeX.Api.IntegrationTests.Notifications;

[Collection("api")]
public sealed class OpenAlertFlowTests(DatabaseFixture fixture, RabbitMqFixture rabbit)
{
    [Fact]
    public async Task OpeningAnIncident_SendsOneMessagePerUser_OfTheOrganizationOnly()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture, rabbit: rabbit);
        var tenant = Guid.NewGuid();
        var ana = await host.CreateUserAsync(tenant, "Ana", "5511900000001");
        var bia = await host.CreateUserAsync(tenant, "Bia", "5511900000002");
        await host.CreateUserAsync(Guid.NewGuid(), "De outra org", "5511900000003");
        var client = host.ClientFor(tenant);
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");

        await host.RunCycleAsync();
        await CyclesAsync(host, 2);
        var incident = await host.GetOpenIncidentIdAsync(id);
        Assert.True(await AllInAsync(host, incident, 2, "Sent", "Open"));

        Assert.Equal(["5511900000001", "5511900000002"], host.Sender.Sent.Select(item => item.Number).Order());
        var text = host.Sender.Sent[0].Text;
        Assert.Contains("Endpoint fora do ar: ep-", text);
        Assert.DoesNotContain(host.Target.BaseUrl, text);
        Assert.DoesNotContain("/status/500", text);
        var rows = await host.GetNotificationsAsync(incident);
        Assert.Equal(new[] { ana, bia }.Order(), rows.Select(row => row.UserId).Order());
        Assert.All(rows, row => Assert.Equal(1, row.Attempts));
    }

    [Fact]
    public async Task MoreFailures_SendNothingNew_AndASecondOutageSendsAgain()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture, rabbit: rabbit);
        var tenant = Guid.NewGuid();
        await host.CreateUserAsync(tenant, "Ana", "5511900000001");
        await host.CreateUserAsync(tenant, "Bia", "5511900000002");
        var client = host.ClientFor(tenant);
        var bad = $"{host.Target.BaseUrl}/status/500";
        var good = $"{host.Target.BaseUrl}/status/200";
        var id = await host.CreateEndpointAsync(client, bad);
        await host.RunCycleAsync();
        await CyclesAsync(host, 2);
        var first = await host.GetOpenIncidentIdAsync(id);
        Assert.True(await AllInAsync(host, first, 2, "Sent", "Open"));

        await CyclesAsync(host, 5);
        await Task.Delay(2500);
        Assert.Equal(2, host.Sender.Sent.Count);

        await RepointAsync(client, id, good);
        await CyclesAsync(host, 1);
        await RepointAsync(client, id, bad);
        await CyclesAsync(host, 3);
        var second = await host.GetOpenIncidentIdAsync(id);

        Assert.NotEqual(first, second);
        Assert.True(await AllInAsync(host, second, 2, "Sent", "Open"));
        Assert.Equal(2, (await host.GetNotificationsAsync(second)).Count(row => row.Kind == "Open"));
    }

    [Fact]
    public async Task WithNoUsers_TheIncidentOpensAndNothingIsSent()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture, rabbit: rabbit);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");

        await host.RunCycleAsync();
        await CyclesAsync(host, 2);

        var incident = await host.GetOpenIncidentIdAsync(id);
        Assert.Empty(await host.GetNotificationsAsync(incident));
        Assert.Empty(host.Sender.Sent);
    }
}
