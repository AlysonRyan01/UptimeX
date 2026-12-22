using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UptimeX.Application.Abstractions;

namespace UptimeX.Api.IntegrationTests.Infrastructure;

public sealed record CapturedPasswordResetMessage(string WhatsAppNumber, string ResetLink);

/// <summary>Coletor em memória que substitui o envio por WhatsApp nos testes.</summary>
public sealed class CapturingPasswordResetNotifier : IPasswordResetNotifier
{
    private readonly List<CapturedPasswordResetMessage> _messages = [];
    private readonly Lock _gate = new();

    public IReadOnlyList<CapturedPasswordResetMessage> Messages
    {
        get
        {
            lock (_gate)
            {
                return _messages.ToList();
            }
        }
    }

    public void Enqueue(string whatsAppNumber, string resetLink)
    {
        lock (_gate)
        {
            _messages.Add(new CapturedPasswordResetMessage(whatsAppNumber, resetLink));
        }
    }

    /// <summary>Extrai o token do fragmento `#token=` do último link enviado ao número.</summary>
    public string? LastTokenFor(string whatsAppNumber)
    {
        var message = Messages.LastOrDefault(item => item.WhatsAppNumber == whatsAppNumber);
        const string marker = "#token=";
        var index = message?.ResetLink.IndexOf(marker, StringComparison.Ordinal) ?? -1;
        return index < 0 ? null : message!.ResetLink[(index + marker.Length)..];
    }
}

public sealed class MutableTimeProvider : TimeProvider
{
    private TimeSpan _offset = TimeSpan.Zero;

    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow + _offset;

    public void Advance(TimeSpan amount) => _offset += amount;
}

/// <summary>Fábrica com JWT real (sem o TestAuthHandler), notificador capturado e relógio ajustável.</summary>
public sealed class RealAuthWebApplicationFactory(
    string connectionString,
    IReadOnlyDictionary<string, string?>? settings = null) : WebApplicationFactory<Program>
{
    public const string JwtKey = "test-signing-key-with-at-least-32-characters-long";

    public CapturingPasswordResetNotifier Notifier { get; } = new();

    public MutableTimeProvider Time { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        var values = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = connectionString,
            ["DevAuth:Enabled"] = "false",
            ["Evolution:Enabled"] = "false",
            ["Monitoring:Enabled"] = "false",
            ["Jwt:Issuer"] = "uptimex-tests",
            ["Jwt:Audience"] = "uptimex-tests",
            ["Jwt:Key"] = JwtKey,
            ["Frontend:BaseUrl"] = "http://frontend.test",
            ["RateLimiting:CredentialsPermitLimit"] = "100000",
            ["RateLimiting:RecoveryPermitLimit"] = "100000"
        };

        if (settings is not null)
        {
            foreach (var pair in settings)
            {
                values[pair.Key] = pair.Value;
            }
        }

        foreach (var pair in values)
        {
            builder.UseSetting(pair.Key, pair.Value);
        }

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPasswordResetNotifier>();
            services.AddSingleton<IPasswordResetNotifier>(Notifier);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);
        });
    }
}
