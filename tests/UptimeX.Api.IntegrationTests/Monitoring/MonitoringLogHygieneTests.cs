using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;
using UptimeX.Api.IntegrationTests.Infrastructure;

namespace UptimeX.Api.IntegrationTests.Monitoring;

[Collection("api")]
public sealed class MonitoringLogHygieneTests(DatabaseFixture fixture)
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
    public async Task Checks_NeverLogUrlsCredentialsQueryOrResolvedAddresses()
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
            name = "log-test",
            url = secretUrl,
            method = "GET",
            intervalSeconds = 30,
            timeoutSeconds = 5,
            expectedStatusCodes = new[] { 200 }
        });
        Assert.True(create.IsSuccessStatusCode);

        using (var scope = logged.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<UptimeX.Application.Monitoring.CheckDispatcher>().DispatchAsync();
        }

        var queue = logged.Services.GetRequiredService<UptimeX.Infrastructure.Monitoring.CheckWorkQueue>();
        while (queue.Reader.TryRead(out var work))
        {
            using var scope = logged.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<UptimeX.Application.Monitoring.Commands.RunCheck.RunCheckHandler>().HandleAsync(work);
            queue.Complete();
        }

        var joined = string.Join('\n', sink.Entries);
        Assert.Contains("CheckCompleted", joined);
        Assert.DoesNotContain("SEGREDO-123", joined);
        Assert.DoesNotContain("apikey", joined, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("/status/500", joined);
        Assert.DoesNotContain("127.0.0.1", joined);
    }
}
