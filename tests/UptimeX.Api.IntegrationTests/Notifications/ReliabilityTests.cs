using System.Diagnostics;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;
using UptimeX.Application.Abstractions;
using static UptimeX.Api.IntegrationTests.Notifications.NotificationFlowSupport;

namespace UptimeX.Api.IntegrationTests.Notifications;

[Collection("api")]
public sealed class ReliabilityTests(DatabaseFixture fixture, RabbitMqFixture rabbit)
{
    private static Task<bool> WaitRowAsync(MonitoringTestHost host, Guid incident, Func<MonitoringTestHost.NotificationRow, bool> predicate) =>
        MonitoringTestHost.WaitForAsync(async () => (await host.GetNotificationsAsync(incident)).Any(predicate));

    private static async Task<Guid> OpenWithOneUserAsync(MonitoringTestHost host, Guid tenant)
    {
        await host.CreateUserAsync(tenant, "Ana", "5511900000001");
        var client = host.ClientFor(tenant);
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");
        await host.RunCycleAsync();
        await CyclesAsync(host, 2);
        return await host.GetOpenIncidentIdAsync(id);
    }

    [Fact]
    public async Task TransientFailuresAreRetried_AndTheNoticeIsDeliveredExactlyOnce()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture, rabbit: rabbit);
        host.Sender.Enqueue(WhatsAppSendResult.Transient, WhatsAppSendResult.Transient);

        var incident = await OpenWithOneUserAsync(host, Guid.NewGuid());
        Assert.True(await WaitRowAsync(host, incident, row => row is { Status: "Pending", Attempts: 1 }));
        host.Time.Advance(TimeSpan.FromSeconds(31));
        Assert.True(await WaitRowAsync(host, incident, row => row is { Status: "Pending", Attempts: 2 }));
        host.Time.Advance(TimeSpan.FromSeconds(61));

        Assert.True(await AllInAsync(host, incident, 1, "Sent", "Open"));
        var row = Assert.Single(await host.GetNotificationsAsync(incident));
        Assert.Equal(3, row.Attempts);
        Assert.Single(host.Sender.Sent);
    }

    [Fact]
    public async Task WhenTheProviderStaysDownPastTheWindow_TheNoticeFails_AndNothingElseIsTried()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture, rabbit: rabbit);
        host.Sender.Default = WhatsAppSendResult.Transient;

        var incident = await OpenWithOneUserAsync(host, Guid.NewGuid());
        Assert.True(await WaitRowAsync(host, incident, row => row is { Status: "Pending", Attempts: 1 }));
        host.Time.Advance(TimeSpan.FromMinutes(16));

        Assert.True(await AllInAsync(host, incident, 1, "Failed", "Open"));
        var row = Assert.Single(await host.GetNotificationsAsync(incident));
        Assert.Equal("retry_window_expired", row.FailureReason);
        var calls = host.Sender.Calls;
        host.Time.Advance(TimeSpan.FromMinutes(10));
        await Task.Delay(3000);
        Assert.Equal(calls, host.Sender.Calls);
    }

    [Fact]
    public async Task PendingNoticesSurviveARestart_AndAreDeliveredOnce()
    {
        // A primeira instância não tem o pipeline ligado: os avisos ficam pendentes no banco.
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var incident = await OpenWithOneUserAsync(host, tenant);
        Assert.Equal("Pending", Assert.Single(await host.GetNotificationsAsync(incident)).Status);

        using var restarted = host.StartInstance(rabbit.HostSettings());

        Assert.True(await AllInAsync(host, incident, 1, "Sent", "Open"));
        await Task.Delay(2500);
        Assert.Single(host.Sender.Sent);
    }

    [Fact]
    public async Task TwoInstancesOverTheSameDatabase_DeliverOneMessagePerUser()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        for (var i = 0; i < 6; i++)
        {
            await host.CreateUserAsync(tenant, $"Usuario {i}", $"551190000010{i}");
        }

        var client = host.ClientFor(tenant);
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");
        await host.RunCycleAsync();
        await CyclesAsync(host, 2);
        var incident = await host.GetOpenIncidentIdAsync(id);

        var settings = rabbit.HostSettings();
        using var first = host.StartInstance(settings);
        using var second = host.StartInstance(settings);

        Assert.True(await AllInAsync(host, incident, 6, "Sent", "Open"));
        await Task.Delay(2500);
        Assert.Equal(6, host.Sender.Sent.Count);
        Assert.Equal(6, host.Sender.Sent.Select(item => item.Number).Distinct().Count());
    }

    [Fact]
    public async Task WithTheBrokerUnreachable_ChecksAndIncidentsKeepWorking_AndNoticesAreDeliveredWhenItReturns()
    {
        var down = rabbit.HostSettings();
        down["RabbitMq:Port"] = "1";
        await using var host = await MonitoringTestHost.CreateAsync(fixture, down);
        var tenant = Guid.NewGuid();

        var incident = await OpenWithOneUserAsync(host, tenant);
        await CyclesAsync(host, 3);
        await Task.Delay(2500);

        Assert.Single(await host.GetIncidentsAsync(await GetEndpointIdAsync(host, tenant)));
        Assert.Equal("Pending", Assert.Single(await host.GetNotificationsAsync(incident)).Status);
        Assert.Empty(host.Sender.Sent);

        using var recovered = host.StartInstance(rabbit.HostSettings());

        Assert.True(await AllInAsync(host, incident, 1, "Sent", "Open"));
    }

    [Fact]
    public async Task ASlowProvider_DoesNotSlowTheChecks()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture, rabbit: rabbit);
        host.Sender.Delay = TimeSpan.FromSeconds(5);
        var tenant = Guid.NewGuid();
        await host.CreateUserAsync(tenant, "Ana", "5511900000001");
        var client = host.ClientFor(tenant);
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");

        var stopwatch = Stopwatch.StartNew();
        await host.RunCycleAsync();
        await CyclesAsync(host, 2);
        stopwatch.Stop();

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(3), $"ciclos levaram {stopwatch.Elapsed}");
        Assert.Equal(1, await host.CountIncidentsAsync(id, "Open"));
    }

    [Fact]
    public async Task AnOpeningStillPendingWhenTheIncidentCloses_IsNeverSent_AndNoResolutionIsPlanned()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var incident = await OpenWithOneUserAsync(host, tenant);
        var endpoint = await GetEndpointIdAsync(host, tenant);
        var client = host.ClientFor(tenant);
        await RepointAsync(client, endpoint, $"{host.Target.BaseUrl}/status/200");
        await CyclesAsync(host, 1);

        using var started = host.StartInstance(rabbit.HostSettings());

        Assert.True(await AllInAsync(host, incident, 1, "NotSent", "Open"));
        var row = Assert.Single(await host.GetNotificationsAsync(incident));
        Assert.Equal("incident_closed_before_send", row.FailureReason);
        Assert.Empty(host.Sender.Sent);
    }

    private static async Task<Guid> GetEndpointIdAsync(MonitoringTestHost host, Guid tenant)
    {
        await using var connection = new Npgsql.NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var command = new Npgsql.NpgsqlCommand("SELECT id FROM endpoints WHERE tenant_id = @t LIMIT 1", connection);
        command.Parameters.AddWithValue("t", tenant);
        return (Guid)(await command.ExecuteScalarAsync())!;
    }
}
