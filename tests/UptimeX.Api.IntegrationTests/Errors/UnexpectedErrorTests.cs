using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;
using UptimeX.Shared;

namespace UptimeX.Api.IntegrationTests.Errors;

public sealed class ThrowingEndpointRepository : IEndpointRepository
{
    public Task<Endpoint?> GetByIdAsync(Guid tenantId, Guid id, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Falha inesperada simulada.");

    public Task<PagedResult<Endpoint>> ListAsync(
        Guid tenantId,
        string? search,
        Guid? groupId,
        bool ungrouped,
        bool? isActive,
        int page,
        int pageSize,
        UptimeX.Domain.Enums.EndpointHealthState? state = null,
        CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Falha inesperada simulada.");

    public Task<EndpointStateCounts> CountByStateAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Falha inesperada simulada.");

    public void Add(Endpoint endpoint) => throw new InvalidOperationException("Falha inesperada simulada.");

    public Task<IReadOnlyList<Endpoint>> GetByGroupAsync(
        Guid tenantId,
        Guid groupId,
        CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Falha inesperada simulada.");

    public Task<IReadOnlyDictionary<Guid, int>> CountByGroupIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> groupIds,
        CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Falha inesperada simulada.");
}

public sealed class UnexpectedErrorTests
{
    [Fact]
    public async Task UnexpectedException_ReturnsGeneric500WithTraceIdAndNoStackTrace()
    {
        var factory = new ThrowingApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
        client.DefaultRequestHeaders.Add("X-Test-User-Id", Guid.NewGuid().ToString());

        var response = await client.GetAsync("/api/v1/endpoints");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var document = await response.ReadJsonDocumentAsync();
        var root = document.RootElement;
        Assert.Equal(500, root.GetProperty("status").GetInt32());
        Assert.Equal("Erro interno do servidor", root.GetProperty("title").GetString());
        Assert.Equal(
            "Ocorreu um erro inesperado. Tente novamente mais tarde.",
            root.GetProperty("detail").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("traceId").GetString()));
        var raw = root.GetRawText();
        Assert.DoesNotContain("Falha inesperada simulada", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("StackTrace", raw, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class ThrowingApiFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting(
                "ConnectionStrings:Default",
                "Host=localhost;Port=5432;Database=uptimex_test;Username=uptimex;Password=uptimex");
            builder.UseSetting("DevAuth:Enabled", "false");
            builder.UseSetting("Jwt:Issuer", "uptimex-tests");
            builder.UseSetting("Jwt:Audience", "uptimex-tests");
            builder.UseSetting("Jwt:Key", "test-signing-key-with-at-least-32-characters-long");

            builder.ConfigureTestServices(services =>
            {
                var descriptor = services.First(item =>
                    item.ServiceType == typeof(IEndpointRepository));
                services.Remove(descriptor);
                services.AddScoped<IEndpointRepository, ThrowingEndpointRepository>();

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
}
