using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Notifications;
using UptimeX.Application.Abstractions;
using UptimeX.Application.Monitoring;
using UptimeX.Application.Monitoring.Commands.PurgeOldChecks;
using UptimeX.Application.Monitoring.Commands.RunCheck;
using UptimeX.Infrastructure.Monitoring;
using UptimeX.Infrastructure.Persistence;

namespace UptimeX.Api.IntegrationTests.Monitoring;

/// <summary>Servidor Kestrel local usado como destino das verificações.</summary>
public sealed class TargetServer : IAsyncDisposable
{
    private readonly WebApplication _app;
    private int _hits;

    private TargetServer(WebApplication app)
    {
        _app = app;
        BaseUrl = app.Urls.First().TrimEnd('/');
        Port = new Uri(BaseUrl).Port;
    }

    public string BaseUrl { get; }

    public int Port { get; }

    public int Hits => Volatile.Read(ref _hits);

    public static async Task<TargetServer> StartAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();
        TargetServer? server = null;

        app.Use(async (context, next) =>
        {
            if (server is not null)
            {
                Interlocked.Increment(ref server._hits);
            }

            await next();
        });
        app.MapMethods("/status/{code:int}", ["GET", "POST", "HEAD"], (int code) => Results.StatusCode(code));
        app.MapGet("/slow/{ms:int}", async (int ms) =>
        {
            await Task.Delay(ms);
            return Results.Ok();
        });
        app.MapGet("/redirect", () => Results.Redirect("/status/200"));
        app.MapGet("/big", () => Results.Text(new string('x', 5_000_000)));

        await app.StartAsync();
        server = new TargetServer(app);
        return server;
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}

public sealed class MonitoringWebApplicationFactory(
    string connectionString,
    IReadOnlyDictionary<string, string?>? settings = null,
    Action<IServiceCollection>? configureServices = null) : WebApplicationFactory<Program>
{
    public MutableTimeProvider Time { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        var values = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = connectionString,
            ["DevAuth:Enabled"] = "false",
            ["Monitoring:Enabled"] = "false",
            ["Jwt:Issuer"] = "uptimex-tests",
            ["Jwt:Audience"] = "uptimex-tests",
            ["Jwt:Key"] = "test-signing-key-with-at-least-32-characters-long"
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
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);
            configureServices?.Invoke(services);
            services
                .AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                    options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                    options.DefaultScheme = TestAuthHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
        });
    }
}

/// <summary>Banco isolado + fábrica com relógio controlável + servidor de destino, para testes de monitoramento.</summary>
public sealed class MonitoringTestHost : IAsyncDisposable
{
    private MonitoringTestHost()
    {
    }

    public MonitoringWebApplicationFactory Factory { get; private set; } = null!;

    public FakeWhatsAppSender Sender { get; private set; } = null!;

    public TargetServer Target { get; private set; } = null!;

    public string ConnectionString { get; private set; } = string.Empty;

    public MutableTimeProvider Time => Factory.Time;

    public static async Task<MonitoringTestHost> CreateAsync(
        DatabaseFixture fixture,
        IReadOnlyDictionary<string, string?>? settings = null,
        RabbitMqFixture? rabbit = null,
        Action<IServiceCollection>? extraServices = null)
    {
        var host = new MonitoringTestHost
        {
            ConnectionString = await fixture.CreateIsolatedDatabaseAsync(),
            Target = await TargetServer.StartAsync()
        };

        var merged = new Dictionary<string, string?> { ["Monitoring:AllowPrivateDestinations"] = "true" };
        if (rabbit is not null)
        {
            foreach (var pair in rabbit.HostSettings())
            {
                merged[pair.Key] = pair.Value;
            }
        }

        if (settings is not null)
        {
            foreach (var pair in settings)
            {
                merged[pair.Key] = pair.Value;
            }
        }

        host.Sender = new FakeWhatsAppSender();
        host.Factory = new MonitoringWebApplicationFactory(
            host.ConnectionString,
            merged,
            services =>
            {
                services.RemoveAll<IWhatsAppSender>();
                services.AddSingleton<IWhatsAppSender>(host.Sender);
                extraServices?.Invoke(services);
            });
        using var scope = host.Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        return host;
    }

    public HttpClient ClientFor(Guid tenantId, Guid? userId = null)
    {
        var client = Factory.CreateClient();
        DatabaseFixture.AddTenantHeaders(client, tenantId, userId ?? Guid.NewGuid());
        return client;
    }

    public async Task<Guid> CreateEndpointAsync(
        HttpClient client,
        string url,
        int intervalSeconds = 30,
        int timeoutSeconds = 5,
        int[]? expected = null,
        bool active = true,
        string method = "GET")
    {
        var response = await client.PostAsJsonAsync(
            "/api/v1/endpoints",
            new
            {
                name = $"ep-{Guid.NewGuid():N}"[..12],
                url,
                method,
                intervalSeconds,
                timeoutSeconds,
                expectedStatusCodes = expected ?? [200],
                isActive = active
            });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var doc = await response.ReadJsonDocumentAsync();
        return doc.RootElement.GetProperty("id").GetGuid();
    }

    /// <summary>Executa uma passada do despachante e processa tudo o que foi enfileirado.</summary>
    public async Task<int> RunCycleAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<CheckDispatcher>();
        var enqueued = await dispatcher.DispatchAsync();
        await DrainAsync();
        return enqueued;
    }

    public async Task DrainAsync()
    {
        var queue = Factory.Services.GetRequiredService<CheckWorkQueue>();
        while (queue.Reader.TryRead(out var work))
        {
            using var scope = Factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<RunCheckHandler>().HandleAsync(work);
            queue.Complete();
        }
    }

    public async Task<JsonDocument> GetEndpointAsync(HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"/api/v1/endpoints/{id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonDocumentAsync();
    }

    public async Task<JsonDocument> GetChecksAsync(HttpClient client, Guid id, string query = "")
    {
        var response = await client.GetAsync($"/api/v1/endpoints/{id}/checks{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonDocumentAsync();
    }

    public async Task<int> CountChecksAsync(Guid endpointId)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM check_results WHERE endpoint_id = @id",
            connection);
        command.Parameters.AddWithValue("id", endpointId);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public async Task<int> CountIncidentsAsync(Guid endpointId, string? status = null)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM incidents WHERE endpoint_id = @id AND (@status::text IS NULL OR status = @status::text)",
            connection);
        command.Parameters.AddWithValue("id", endpointId);
        command.Parameters.AddWithValue("status", (object?)status ?? DBNull.Value);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public async Task<IReadOnlyList<(Guid Id, string Status, DateTimeOffset StartedAt, DateTimeOffset? EndedAt)>> GetIncidentsAsync(Guid endpointId)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT id, status, started_at_utc, ended_at_utc FROM incidents WHERE endpoint_id = @id ORDER BY started_at_utc, id",
            connection);
        command.Parameters.AddWithValue("id", endpointId);
        await using var reader = await command.ExecuteReaderAsync();
        var items = new List<(Guid, string, DateTimeOffset, DateTimeOffset?)>();
        while (await reader.ReadAsync())
        {
            items.Add((
                reader.GetGuid(0),
                reader.GetString(1),
                reader.GetFieldValue<DateTimeOffset>(2),
                reader.IsDBNull(3) ? null : reader.GetFieldValue<DateTimeOffset>(3)));
        }

        return items;
    }

    /// <summary>Insere um incidente diretamente (para testes de consulta e carga).</summary>
    public async Task<Guid> SeedIncidentAsync(
        Guid tenantId,
        Guid endpointId,
        DateTimeOffset startedAt,
        DateTimeOffset? endedAt,
        string? status = null,
        string? description = null)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO incidents (id, tenant_id, endpoint_id, status, started_at_utc, ended_at_utc, failure_message, description, created_at_utc)
            VALUES (@id, @tenant, @endpoint, @status, @started, @ended, 'destino indisponível', @description, @started)
            """,
            connection);
        var id = Guid.CreateVersion7();
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("tenant", tenantId);
        command.Parameters.AddWithValue("endpoint", endpointId);
        command.Parameters.AddWithValue("status", status ?? (endedAt is null ? "Open" : "ResolvedAutomatically"));
        command.Parameters.AddWithValue("started", startedAt);
        command.Parameters.AddWithValue("ended", (object?)endedAt ?? DBNull.Value);
        command.Parameters.AddWithValue("description", (object?)description ?? DBNull.Value);
        await command.ExecuteNonQueryAsync();
        return id;
    }

    /// <summary>Ajusta a data de criação do endpoint (os cenários de disponibilidade precisam de endpoints "antigos").</summary>
    public async Task SetEndpointCreatedAsync(Guid endpointId, DateTimeOffset createdAt)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("UPDATE endpoints SET created_at_utc = @created WHERE id = @id", connection);
        command.Parameters.AddWithValue("created", createdAt);
        command.Parameters.AddWithValue("id", endpointId);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Insere uma pausa diretamente.</summary>
    public async Task SeedPauseAsync(Guid tenantId, Guid endpointId, DateTimeOffset startedAt, DateTimeOffset? endedAt)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "INSERT INTO endpoint_pauses (id, tenant_id, endpoint_id, started_at_utc, ended_at_utc) VALUES (@id, @tenant, @endpoint, @started, @ended)",
            connection);
        command.Parameters.AddWithValue("id", Guid.CreateVersion7());
        command.Parameters.AddWithValue("tenant", tenantId);
        command.Parameters.AddWithValue("endpoint", endpointId);
        command.Parameters.AddWithValue("started", startedAt);
        command.Parameters.AddWithValue("ended", (object?)endedAt ?? DBNull.Value);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Cria um usuário (com WhatsApp) na organização, direto no banco.</summary>
    public async Task<Guid> CreateUserAsync(Guid tenantId, string name, string whatsApp = "5511999990000")
    {
        await using (var connection = new NpgsqlConnection(ConnectionString))
        {
            await connection.OpenAsync();
            await using var insert = new NpgsqlCommand(
                "INSERT INTO organizations (id, name, created_at_utc, updated_at_utc) VALUES (@id, 'Org teste', now(), now()) ON CONFLICT (id) DO NOTHING",
                connection);
            insert.Parameters.AddWithValue("id", tenantId);
            await insert.ExecuteNonQueryAsync();
        }

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = UptimeX.Domain.Entities.User.Register(
            tenantId, name, $"{Guid.NewGuid():N}@exemplo.com", whatsApp, "hash", DateTimeOffset.UtcNow).Value;
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    public sealed record NotificationRow(Guid Id, Guid UserId, string Kind, string Status, int Attempts, string? FailureReason);

    public async Task<IReadOnlyList<NotificationRow>> GetNotificationsAsync(Guid incidentId)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT id, user_id, kind, status, attempts, failure_reason FROM notifications WHERE incident_id = @id ORDER BY created_at_utc, kind",
            connection);
        command.Parameters.AddWithValue("id", incidentId);
        await using var reader = await command.ExecuteReaderAsync();
        var items = new List<NotificationRow>();
        while (await reader.ReadAsync())
        {
            items.Add(new NotificationRow(
                reader.GetGuid(0),
                reader.GetGuid(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetInt32(4),
                reader.IsDBNull(5) ? null : reader.GetString(5)));
        }

        return items;
    }

    public async Task<Guid> GetOpenIncidentIdAsync(Guid endpointId)
    {
        var incidents = await GetIncidentsAsync(endpointId);
        return incidents.Last().Id;
    }

    /// <summary>Espera (até 30 s) uma condição que depende do trabalho assíncrono de publicação e entrega.</summary>
    public static async Task<bool> WaitForAsync(Func<Task<bool>> condition, int timeoutSeconds = 30)
    {
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
            {
                return true;
            }

            await Task.Delay(200);
        }

        return await condition();
    }

    /// <summary>Faz o endpoint falhar até abrir o incidente (3 falhas) e devolve o id do incidente.</summary>
    public async Task<Guid> OpenIncidentAsync(HttpClient client, Guid endpointId)
    {
        for (var i = 0; i < 3; i++)
        {
            Time.Advance(TimeSpan.FromSeconds(31));
            await RunCycleAsync();
        }

        return await GetOpenIncidentIdAsync(endpointId);
    }

    /// <summary>
    /// Sobe outra instância da API sobre o mesmo banco (reinício ou segunda réplica). Compartilha o remetente
    /// falso para que as chamadas das duas instâncias sejam contadas juntas.
    /// </summary>
    public MonitoringWebApplicationFactory StartInstance(
        IReadOnlyDictionary<string, string?> notificationSettings,
        FakeWhatsAppSender? sender = null)
    {
        var settings = new Dictionary<string, string?> { ["Monitoring:AllowPrivateDestinations"] = "true" };
        foreach (var pair in notificationSettings)
        {
            settings[pair.Key] = pair.Value;
        }

        var shared = sender ?? Sender;
        var factory = new MonitoringWebApplicationFactory(
            ConnectionString,
            settings,
            services =>
            {
                services.RemoveAll<IWhatsAppSender>();
                services.AddSingleton<IWhatsAppSender>(shared);
            });
        factory.Time.Advance(Factory.Time.GetUtcNow() - DateTimeOffset.UtcNow);
        _ = factory.Services;
        return factory;
    }

    public async ValueTask DisposeAsync()
    {
        Factory?.Dispose();

        // Cada host tem um banco isolado (e portanto um pool próprio); sem limpar, as conexões ociosas
        // se acumulam entre os testes e esgotam o max_connections do PostgreSQL.
        if (ConnectionString.Length > 0)
        {
            await using var connection = new NpgsqlConnection(ConnectionString);
            NpgsqlConnection.ClearPool(connection);
        }

        if (Target is not null)
        {
            await Target.DisposeAsync();
        }
    }
}
