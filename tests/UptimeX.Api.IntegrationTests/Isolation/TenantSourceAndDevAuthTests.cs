using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Application.Endpoints.Dtos;
using UptimeX.Infrastructure.Persistence;

namespace UptimeX.Api.IntegrationTests.Isolation;

[Collection("api")]
public sealed class TenantSourceAndDevAuthTests : IDisposable
{
    private readonly DatabaseFixture _fixture;
    private readonly RealAuthWebApplicationFactory _factory;

    public TenantSourceAndDevAuthTests(DatabaseFixture fixture)
    {
        _fixture = fixture;
        _factory = fixture.CreateRealAuthFactory();
    }

    public void Dispose() => _factory.Dispose();

    private static string CreateToken(IEnumerable<Claim> claims, TimeSpan? lifetime = null) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "uptimex-tests",
            Audience = "uptimex-tests",
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.Add(lifetime ?? TimeSpan.FromMinutes(5)),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(RealAuthWebApplicationFactory.JwtKey)),
                SecurityAlgorithms.HmacSha256)
        });

    private static object EndpointBody() => new
    {
        name = "Meu endpoint",
        url = "https://api.exemplo.com/health",
        method = "GET",
        intervalSeconds = 300,
        timeoutSeconds = 30,
        expectedStatusCodes = new[] { 200 },
        isActive = true
    };

    [Fact]
    public async Task DevHeaders_GrantNothingWhenDevAuthIsDisabled()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Dev-Tenant-Id", Guid.NewGuid().ToString());
        client.DefaultRequestHeaders.Add("X-Dev-User-Id", Guid.NewGuid().ToString());

        var response = await client.GetAsync("/api/v1/endpoints");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task DevHeaders_DoNotOverrideTheTenantOfARealToken()
    {
        var a = await AuthTestClient.RegisterAsync(_factory.CreateClient());
        var b = await AuthTestClient.RegisterAsync(_factory.CreateClient());
        var created = await (await a.Client.PostJsonAsync("/api/v1/endpoints", EndpointBody()))
            .ReadJsonAsync<EndpointDto>();

        b.Client.DefaultRequestHeaders.Add("X-Dev-Tenant-Id", a.OrganizationId.ToString());
        b.Client.DefaultRequestHeaders.Add("X-Dev-User-Id", a.UserId.ToString());
        b.Client.DefaultRequestHeaders.Add("X-Tenant-Id", a.OrganizationId.ToString());

        var response = await b.Client.GetAsync($"/api/v1/endpoints/{created.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task TenantIdInBodyOrQuery_IsIgnored()
    {
        var a = await AuthTestClient.RegisterAsync(_factory.CreateClient());
        var b = await AuthTestClient.RegisterAsync(_factory.CreateClient());

        var response = await b.Client.PostJsonAsync(
            $"/api/v1/endpoints?tenantId={a.OrganizationId}&organizationId={a.OrganizationId}",
            new
            {
                name = "Meu endpoint",
                url = "https://api.exemplo.com/health",
                method = "GET",
                intervalSeconds = 300,
                timeoutSeconds = 30,
                expectedStatusCodes = new[] { 200 },
                isActive = true,
                tenantId = a.OrganizationId,
                organizationId = a.OrganizationId
            });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.ReadJsonAsync<EndpointDto>();

        var asA = await a.Client.GetAsync($"/api/v1/endpoints/{created.Id}");
        var asB = await b.Client.GetAsync($"/api/v1/endpoints/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, asA.StatusCode);
        Assert.Equal(HttpStatusCode.OK, asB.StatusCode);

        var listedByA = await a.Client.GetAsync($"/api/v1/endpoints?tenantId={b.OrganizationId}");
        Assert.DoesNotContain(created.Id.ToString(), await listedByA.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ValidSignature_WithoutTenantClaim_Returns401_EvenWithSubAndOrgIdClaims()
    {
        var account = await AuthTestClient.RegisterAsync(_factory.CreateClient());
        var token = CreateToken(
        [
            new Claim("sub", account.UserId.ToString()),
            new Claim("org_id", account.OrganizationId.ToString()),
            new Claim("sid", Guid.NewGuid().ToString())
        ]);
        var client = _factory.CreateClient();
        AuthTestClient.UseBearer(client, token);

        var response = await client.GetAsync("/api/v1/endpoints");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ValidSignature_ForUnknownSession_Returns401()
    {
        var account = await AuthTestClient.RegisterAsync(_factory.CreateClient());
        var token = CreateToken(
        [
            new Claim("sub", account.UserId.ToString()),
            new Claim("tenant_id", account.OrganizationId.ToString()),
            new Claim("sid", Guid.NewGuid().ToString())
        ]);
        var client = _factory.CreateClient();
        AuthTestClient.UseBearer(client, token);

        var response = await client.GetAsync("/api/v1/endpoints");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ExpiredAndMalformedTokens_Return401ProblemDetails()
    {
        var account = await AuthTestClient.RegisterAsync(_factory.CreateClient());
        var expired = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "uptimex-tests",
            Audience = "uptimex-tests",
            Subject = new ClaimsIdentity(
            [
                new Claim("sub", account.UserId.ToString()),
                new Claim("tenant_id", account.OrganizationId.ToString()),
                new Claim("sid", Guid.NewGuid().ToString())
            ]),
            NotBefore = DateTime.UtcNow.AddHours(-2),
            Expires = DateTime.UtcNow.AddHours(-1),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(RealAuthWebApplicationFactory.JwtKey)),
                SecurityAlgorithms.HmacSha256)
        });

        foreach (var token in new[] { expired, "isto-nao-e-um-jwt", "a.b.c" })
        {
            var client = _factory.CreateClient();
            AuthTestClient.UseBearer(client, token);

            var response = await client.GetAsync("/api/v1/endpoints");

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            Assert.Contains("Bearer", response.Headers.WwwAuthenticate.Select(header => header.Scheme));
        }
    }

    [Fact]
    public async Task InactiveUser_WithStillValidAccessToken_Returns401()
    {
        var account = await AuthTestClient.RegisterAsync(_factory.CreateClient());
        Assert.Equal(HttpStatusCode.OK, (await account.Client.GetAsync("/api/v1/endpoints")).StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Users.Where(user => user.Id == account.UserId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.IsActive, false));
        }

        var response = await account.Client.GetAsync("/api/v1/endpoints");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public void DevAuthEnabledOutsideDevelopment_FailsStartup()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("DevAuth:Enabled", "true");
            builder.UseSetting("ConnectionStrings:Default", "Host=localhost;Database=x");
            builder.UseSetting("Jwt:Key", RealAuthWebApplicationFactory.JwtKey);
            builder.UseSetting("Jwt:Issuer", "uptimex-tests");
            builder.UseSetting("Jwt:Audience", "uptimex-tests");
        });

        var exception = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains("DevAuth", exception.ToString());
        Assert.NotNull(_fixture);
    }
}
