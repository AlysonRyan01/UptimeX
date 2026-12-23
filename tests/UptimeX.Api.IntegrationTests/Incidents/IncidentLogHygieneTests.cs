using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;
using UptimeX.Application.Monitoring;
using UptimeX.Application.Monitoring.Commands.RunCheck;
using UptimeX.Infrastructure.Monitoring;

namespace UptimeX.Api.IntegrationTests.Incidents;

[Collection("api")]
public sealed class IncidentLogHygieneTests(DatabaseFixture fixture)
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
    public async Task OpeningAndClosingIncidents_LogOnlyIdentifiersAndStatus()
    {
        var sink = new CapturingSink();
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        using var logged = host.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<ILogEventSink>(sink)));
        var client = logged.CreateClient();
        DatabaseFixture.AddTenantHeaders(client, Guid.NewGuid(), Guid.NewGuid());

        var secretUrl = $"{host.Target.BaseUrl}/status/500?token=SEGREDO-123&apikey=abc";
        var create = await client.PostAsJsonAsync("/api/v1/endpoints", new
        {
            name = "log-incidente",
            url = secretUrl,
            method = "GET",
            intervalSeconds = 30,
            timeoutSeconds = 5,
            expectedStatusCodes = new[] { 200 }
        });
        Assert.True(create.IsSuccessStatusCode);
        using var created = await create.Content.ReadFromJsonAsync<System.Text.Json.JsonDocument>();
        var id = created!.RootElement.GetProperty("id").GetGuid();

        for (var i = 0; i < 3; i++)
        {
            await RunAsync(logged);
            host.Time.Advance(TimeSpan.FromSeconds(31));
        }

        var update = await client.PutAsJsonAsync($"/api/v1/endpoints/{id}", new
        {
            name = "log-incidente",
            url = $"{host.Target.BaseUrl}/status/200?token=SEGREDO-123",
            method = "GET",
            intervalSeconds = 30,
            timeoutSeconds = 5,
            expectedStatusCodes = new[] { 200 }
        });
        Assert.True(update.IsSuccessStatusCode);
        await RunAsync(logged);

        var joined = string.Join('\n', sink.Entries);
        Assert.Contains("IncidentOpened", joined);
        Assert.Contains("IncidentClosed", joined);
        Assert.DoesNotContain("SEGREDO-123", joined);
        Assert.DoesNotContain("apikey", joined, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("/status/", joined);
        Assert.DoesNotContain("127.0.0.1", joined);
        Assert.DoesNotContain("log-incidente", joined);
    }

    private static async Task RunAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory)
    {
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<CheckDispatcher>().DispatchAsync();
        }

        var queue = factory.Services.GetRequiredService<CheckWorkQueue>();
        while (queue.Reader.TryRead(out var work))
        {
            using var scope = factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<RunCheckHandler>().HandleAsync(work);
            queue.Complete();
        }
    }
}
