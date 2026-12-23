using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using UptimeX.Infrastructure.Persistence;

namespace UptimeX.Api.IntegrationTests.Infrastructure;

public sealed class DatabaseFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("uptimex_test")
        .WithUsername("uptimex")
        .WithPassword("uptimex")
        .Build();

    public ApiWebApplicationFactory Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        Factory = new ApiWebApplicationFactory(_container.GetConnectionString());

        using var scope = Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        Factory?.Dispose();
        await _container.DisposeAsync();
    }

    public HttpClient CreateClient(Guid tenantId, Guid? userId = null)
    {
        var client = Factory.CreateClient();
        AddTenantHeaders(client, tenantId, userId ?? Guid.NewGuid());
        return client;
    }


    /// <summary>Cria um banco novo e migrado no mesmo container (isola testes que varrem todos os tenants).</summary>
    public async Task<string> CreateIsolatedDatabaseAsync()
    {
        var name = $"uptimex_{Guid.NewGuid():N}";
        var builder = new Npgsql.NpgsqlConnectionStringBuilder(_container.GetConnectionString());
        await using (var admin = new Npgsql.NpgsqlConnection(builder.ConnectionString))
        {
            await admin.OpenAsync();
            await using var command = new Npgsql.NpgsqlCommand($"CREATE DATABASE \"{name}\"", admin);
            await command.ExecuteNonQueryAsync();
        }

        builder.Database = name;
        return builder.ConnectionString;
    }
    public HttpClient CreateAnonymousClient() => Factory.CreateClient();

    public RealAuthWebApplicationFactory CreateRealAuthFactory(IReadOnlyDictionary<string, string?>? settings = null) =>
        new(_container.GetConnectionString(), settings);

    public static void AddTenantHeaders(HttpClient client, Guid tenantId, Guid userId)
    {
        client.DefaultRequestHeaders.Remove("X-Test-Tenant-Id");
        client.DefaultRequestHeaders.Remove("X-Test-User-Id");
        client.DefaultRequestHeaders.Add("X-Test-Tenant-Id", tenantId.ToString());
        client.DefaultRequestHeaders.Add("X-Test-User-Id", userId.ToString());
    }
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<DatabaseFixture>, ICollectionFixture<RabbitMqFixture>, ICollectionFixture<RedisFixture>;

public sealed class ApiWebApplicationFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("DevAuth:Enabled", "false");
        builder.UseSetting("Monitoring:Enabled", "false");
        builder.UseSetting("Jwt:Issuer", "uptimex-tests");
        builder.UseSetting("Jwt:Audience", "uptimex-tests");
        builder.UseSetting("Jwt:Key", "test-signing-key-with-at-least-32-characters-long");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = connectionString,
                ["DevAuth:Enabled"] = "false",
                ["Jwt:Issuer"] = "uptimex-tests",
                ["Jwt:Audience"] = "uptimex-tests",
                ["Jwt:Key"] = "test-signing-key-with-at-least-32-characters-long"
            });
        });

        builder.ConfigureTestServices(services =>
        {
            services
                .AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                    options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                    options.DefaultScheme = TestAuthHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
                    TestAuthHandler.SchemeName,
                    _ => { });
        });
    }
}

public static class HttpJsonExtensions
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task<T> ReadJsonAsync<T>(this HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<T>(content, JsonOptions)
            ?? throw new InvalidOperationException("Resposta JSON vazia ou inválida.");
    }

    public static async Task<JsonDocument> ReadJsonDocumentAsync(this HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(content);
    }

    public static Task<HttpResponseMessage> PostJsonAsync(
        this HttpClient client,
        string url,
        object body) =>
        client.PostAsJsonAsync(url, body);

    public static Task<HttpResponseMessage> PutJsonAsync(
        this HttpClient client,
        string url,
        object body) =>
        client.PutAsJsonAsync(url, body);

    public static Task<HttpResponseMessage> PatchJsonAsync(
        this HttpClient client,
        string url,
        object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Patch, url)
        {
            Content = JsonContent.Create(body)
        };
        return client.SendAsync(request);
    }
}
