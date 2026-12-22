using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Application.Auth.Dtos;

namespace UptimeX.Api.IntegrationTests.Auth;

[Collection("api")]
public sealed class LogHygieneTests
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

    private readonly DatabaseFixture _fixture;

    public LogHygieneTests(DatabaseFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task AuthFlows_NeverWriteSecretsOrPersonalDataToLogs()
    {
        var sink = new CapturingSink();
        using var factory = _fixture.CreateRealAuthFactory();
        using var logged = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<ILogEventSink>(sink)));
        var secrets = new List<string>();

        // Cadastro, login, falhas e bloqueio.
        var email = AuthTestClient.UniqueEmail();
        var whatsApp = AuthTestClient.UniqueWhatsApp();
        const string password = "Senha-Segura-123";
        const string wrongPassword = "Senha-Errada-9999";
        var register = await logged.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false })
            .PostAsJsonAsync("/api/v1/auth/register", AuthTestClient.RegisterBody(email, password, whatsApp));
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        var auth = await register.ReadJsonAsync<AuthResultDto>();
        var refreshCookie = register.Headers.GetValues("Set-Cookie").First()
            .Split(';')[0]["uptimex_rt=".Length..];
        secrets.AddRange([password, wrongPassword, whatsApp, auth.AccessToken, refreshCookie]);

        var client = logged.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = wrongPassword });
        }

        // Refresh, reuso fora da tolerância e logout.
        var refreshRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        refreshRequest.Headers.Add("Cookie", $"uptimex_rt={refreshCookie}");
        var refreshed = await client.SendAsync(refreshRequest);
        var rotatedCookie = refreshed.Headers.GetValues("Set-Cookie").First().Split(';')[0]["uptimex_rt=".Length..];
        secrets.Add(rotatedCookie);
        logged.Services.GetRequiredService<TimeProvider>();
        factory.Time.Advance(TimeSpan.FromSeconds(11));
        var reuse = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        reuse.Headers.Add("Cookie", $"uptimex_rt={refreshCookie}");
        await client.SendAsync(reuse);
        var logout = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        logout.Headers.Add("Cookie", $"uptimex_rt={rotatedCookie}");
        await client.SendAsync(logout);

        // Recuperação e redefinição de senha.
        await client.PostAsJsonAsync("/api/v1/auth/password/forgot", new { email });
        await client.PostAsJsonAsync("/api/v1/auth/password/forgot", new { email = AuthTestClient.UniqueEmail() });
        var resetToken = factory.Notifier.LastTokenFor(whatsApp);
        Assert.False(string.IsNullOrEmpty(resetToken));
        const string newPassword = "Nova-Senha-456";
        secrets.AddRange([resetToken!, newPassword]);
        await client.PostAsJsonAsync("/api/v1/auth/password/reset", new { token = resetToken, newPassword });

        Assert.NotEmpty(sink.Entries);
        foreach (var entry in sink.Entries)
        {
            foreach (var secret in secrets)
            {
                Assert.DoesNotContain(secret, entry);
            }

            Assert.DoesNotContain("apikey", entry, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("redefinir-senha", entry);
            Assert.DoesNotContain(email, entry, StringComparison.OrdinalIgnoreCase);
        }

        // Os eventos de segurança esperados foram de fato registrados.
        var all = string.Join('\n', sink.Entries);
        Assert.Contains("Cadastro concluído", all);
        Assert.Contains("Falha de login", all);
        Assert.Contains("Conta bloqueada", all);
        Assert.Contains("Reuso de refresh token detectado", all);
        Assert.Contains("Recuperação de senha solicitada", all);
        Assert.Contains("Senha redefinida", all);
    }
}
