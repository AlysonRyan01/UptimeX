using System.Net;
using System.Text.Json;
using UptimeX.Api.IntegrationTests.Infrastructure;

namespace UptimeX.Api.IntegrationTests.Contracts;

[Collection("api")]
public sealed class AuthOpenApiContractTests(DatabaseFixture fixture)
{
    // Rota -> método -> códigos de resposta, conforme specs/002-authentication-and-tenancy/contracts/openapi.yaml.
    private static readonly (string Path, string Method, string[] Codes, bool Anonymous)[] Operations =
    [
        ("/api/v1/auth/register", "post", ["201", "400", "409", "429"], true),
        ("/api/v1/auth/login", "post", ["200", "400", "401", "429"], true),
        ("/api/v1/auth/refresh", "post", ["200", "401"], true),
        ("/api/v1/auth/logout", "post", ["204"], true),
        ("/api/v1/auth/me", "get", ["200", "401"], false),
        ("/api/v1/auth/password/forgot", "post", ["202", "400", "429"], true),
        ("/api/v1/auth/password/reset", "post", ["204", "400", "429"], true)
    ];

    [Fact]
    public async Task SwaggerDocument_ExposesEveryAuthRouteWithSecurityAndResponseCodes()
    {
        var response = await fixture.CreateAnonymousClient().GetAsync("/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = await response.ReadJsonDocumentAsync();
        var paths = document.RootElement.GetProperty("paths");

        foreach (var (path, method, codes, anonymous) in Operations)
        {
            Assert.True(paths.TryGetProperty(path, out var item), $"Path ausente: {path}");
            Assert.True(item.TryGetProperty(method, out var operation), $"Operação ausente: {method} {path}");

            var responses = operation.GetProperty("responses");
            foreach (var code in codes)
            {
                Assert.True(responses.TryGetProperty(code, out _), $"Resposta {code} ausente em {method} {path}");
            }

            if (anonymous)
            {
                Assert.True(operation.TryGetProperty("security", out var security), $"security ausente em {path}");
                Assert.Equal(0, security.GetArrayLength());
            }
            else
            {
                // Herda a exigência global do esquema Bearer.
                Assert.False(operation.TryGetProperty("security", out var inherited) && inherited.GetArrayLength() == 0);
            }
        }

        Assert.Equal(7, paths.EnumerateObject().Count(path => path.Name.StartsWith("/api/v1/auth/", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task SwaggerDocument_DocumentsTheRefreshCookieOnRegisterLoginAndRefresh()
    {
        var response = await fixture.CreateAnonymousClient().GetAsync("/swagger/v1/swagger.json");
        using var document = await response.ReadJsonDocumentAsync();
        var paths = document.RootElement.GetProperty("paths");

        foreach (var (path, method, code) in new[]
                 {
                     ("/api/v1/auth/register", "post", "201"),
                     ("/api/v1/auth/login", "post", "200"),
                     ("/api/v1/auth/refresh", "post", "200")
                 })
        {
            var headers = paths.GetProperty(path).GetProperty(method).GetProperty("responses").GetProperty(code).GetProperty("headers");
            Assert.True(headers.TryGetProperty("Set-Cookie", out var cookie), $"Set-Cookie ausente em {path}");
            Assert.Contains("uptimex_rt", cookie.GetProperty("description").GetString());
        }
    }

    [Fact]
    public async Task SwaggerDocument_DoesNotExposeAuthRequestsWithATenantField()
    {
        var response = await fixture.CreateAnonymousClient().GetAsync("/swagger/v1/swagger.json");
        using var document = await response.ReadJsonDocumentAsync();
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");

        foreach (var name in new[] { "RegisterRequest", "LoginRequest", "ForgotPasswordRequest", "ResetPasswordRequest" })
        {
            Assert.True(schemas.TryGetProperty(name, out var schema), $"Schema ausente: {name}");
            var properties = schema.GetProperty("properties").EnumerateObject().Select(property => property.Name).ToArray();
            Assert.DoesNotContain(properties, property => property.Contains("tenant", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(properties, property => property.Contains("refreshToken", StringComparison.OrdinalIgnoreCase));
        }

        Assert.NotEqual(JsonValueKind.Undefined, schemas.ValueKind);
    }
}
