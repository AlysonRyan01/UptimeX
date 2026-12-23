using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;
using static UptimeX.Api.IntegrationTests.Notifications.NotificationFlowSupport;

namespace UptimeX.Api.IntegrationTests.Notifications;

[Collection("api")]
public sealed class NotificationLogHygieneTests(DatabaseFixture fixture, RabbitMqFixture rabbit)
{
    private sealed class CapturingSink : ILogEventSink
    {
        private readonly List<string> _entries = [];
        private readonly Lock _gate = new();

        public IReadOnlyList<string> Entries
        {
            get
            {
                lock (_gate)
                {
                    return _entries.ToList();
                }
            }
        }

        public void Emit(LogEvent logEvent)
        {
            var text = logEvent.RenderMessage()
                       + " "
                       + string.Join(' ', logEvent.Properties.Select(pair => $"{pair.Key}={pair.Value}"))
                       + (logEvent.Exception?.ToString() ?? string.Empty);
            lock (_gate)
            {
                _entries.Add(text);
            }
        }
    }

    [Fact]
    public async Task NotificationLogsAndRows_NeverContainNumbersUrlsNamesTextOrDescriptions()
    {
        var sink = new CapturingSink();
        await using var host = await MonitoringTestHost.CreateAsync(
            fixture,
            rabbit: rabbit,
            extraServices: services => services.AddSingleton<ILogEventSink>(sink));
        var tenant = Guid.NewGuid();
        var ana = await host.CreateUserAsync(tenant, "Ana Secreta", "5511955554444");
        var client = host.ClientFor(tenant, ana);
        var secretUrl = $"{host.Target.BaseUrl}/status/500?token=SEGREDO-123&apikey=abc";
        var create = await client.PostAsJsonAsync("/api/v1/endpoints", new
        {
            name = "Nome-Interno-Confidencial",
            url = secretUrl,
            method = "GET",
            intervalSeconds = 30,
            timeoutSeconds = 5,
            expectedStatusCodes = new[] { 200 },
            isActive = true
        });
        create.EnsureSuccessStatusCode();
        await host.RunCycleAsync();
        await CyclesAsync(host, 2);
        using var json = await create.ReadJsonDocumentAsync();
        var endpoint = json.RootElement.GetProperty("id").GetGuid();
        var incident = await host.GetOpenIncidentIdAsync(endpoint);
        Assert.True(await AllInAsync(host, incident, 1, "Sent", "Open"));

        host.Sender.Enqueue(UptimeX.Application.Abstractions.WhatsAppSendResult.Transient);
        var resolve = await client.PostAsJsonAsync($"/api/v1/incidents/{incident}/resolution", new { description = "DESCRICAO-PRIVADA-999" });
        resolve.EnsureSuccessStatusCode();
        Assert.True(await MonitoringTestHost.WaitForAsync(async () =>
            (await host.GetNotificationsAsync(incident)).Any(row => row is { Kind: "Resolution", Status: "Pending", Attempts: 1 })));
        host.Time.Advance(TimeSpan.FromSeconds(31));
        Assert.True(await AllInAsync(host, incident, 1, "Sent", "Resolution"));

        var entries = sink.Entries;
        var events = new[] { "NotificationPlanned", "NotificationPublished", "NotificationSent", "NotificationRetry" };
        foreach (var name in events)
        {
            Assert.Contains(entries, entry => entry.Contains(name));
        }

        var forbidden = new[]
        {
            "5511955554444", "SEGREDO-123", "apikey", "Nome-Interno-Confidencial", "Ana Secreta",
            "DESCRICAO-PRIVADA-999", "Endpoint fora do ar", "Endpoint de volta", host.Target.BaseUrl
        };
        foreach (var entry in entries.Where(entry => entry.Contains("Notification")))
        {
            foreach (var secret in forbidden)
            {
                Assert.DoesNotContain(secret, entry, StringComparison.OrdinalIgnoreCase);
            }
        }

        var rows = string.Join(' ', (await host.GetNotificationsAsync(incident)).Select(row => $"{row.Kind}{row.Status}{row.FailureReason}"));
        Assert.DoesNotContain("5511955554444", rows);
    }
}
