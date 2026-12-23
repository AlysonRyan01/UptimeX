using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;
using UptimeX.Api.IntegrationTests.Infrastructure;

namespace UptimeX.Api.IntegrationTests.Dashboard;

[Collection("api")]
public sealed class DashboardLogHygieneTests(DatabaseFixture fixture)
{
    private sealed class CapturingSink : ILogEventSink
    {
        private readonly List<string> _entries = [];
        private readonly Lock _gate = new();

        public string Joined
        {
            get
            {
                lock (_gate)
                {
                    return string.Join('\n', _entries);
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
    public async Task ConnectingToTheHub_NeverLogsTheAccessToken()
    {
        var sink = new CapturingSink();
        using var factory = fixture.CreateRealAuthFactory();
        using var logged = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<ILogEventSink>(sink)));
        var account = await AuthTestClient.RegisterAsync(logged.CreateClient());

        await using (await DashboardListener.ConnectAsync(logged, accessToken: account.Auth.AccessToken))
        {
        }

        Assert.DoesNotContain(account.Auth.AccessToken, sink.Joined);
        Assert.DoesNotContain("access_token", sink.Joined, StringComparison.OrdinalIgnoreCase);
    }
}
