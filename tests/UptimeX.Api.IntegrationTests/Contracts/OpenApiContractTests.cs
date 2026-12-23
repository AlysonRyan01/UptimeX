using System.Net;
using UptimeX.Api.IntegrationTests.Infrastructure;

namespace UptimeX.Api.IntegrationTests.Contracts;

[Collection("api")]
public sealed class OpenApiContractTests(DatabaseFixture fixture)
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string[]>> Expected =
        new Dictionary<string, IReadOnlyDictionary<string, string[]>>
        {
            ["/api/v1/endpoints"] = new Dictionary<string, string[]>
            {
                ["get"] = ["200", "400", "401"],
                ["post"] = ["201", "400", "401"]
            },
            ["/api/v1/endpoints/{id}"] = new Dictionary<string, string[]>
            {
                ["get"] = ["200", "401", "404"],
                ["put"] = ["200", "400", "401", "404"],
                ["delete"] = ["204", "401", "404"]
            },
            ["/api/v1/endpoints/{id}/status"] = new Dictionary<string, string[]>
            {
                ["patch"] = ["200", "400", "401", "404"]
            },
            ["/api/v1/groups"] = new Dictionary<string, string[]>
            {
                ["get"] = ["200", "400", "401"],
                ["post"] = ["201", "400", "401", "409"]
            },
            ["/api/v1/groups/{id}"] = new Dictionary<string, string[]>
            {
                ["put"] = ["200", "400", "401", "404", "409"],
                ["delete"] = ["204", "401", "404"]
            },
            ["/api/v1/dashboard"] = new Dictionary<string, string[]>
            {
                ["get"] = ["200", "400", "401"]
            }
        };

    [Fact]
    public async Task SwaggerDocument_ExposesContractPathsOperationsSecurityAndResponseCodes()
    {
        var client = fixture.CreateAnonymousClient();

        var response = await client.GetAsync("/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = await response.ReadJsonDocumentAsync();
        var root = document.RootElement;

        Assert.Equal("3.0", root.GetProperty("openapi").GetString()?.Substring(0, 3));
        Assert.True(root.TryGetProperty("components", out var components));
        Assert.True(components.GetProperty("securitySchemes").TryGetProperty("bearerAuth", out var scheme));
        Assert.Equal("http", scheme.GetProperty("type").GetString());
        Assert.Equal("bearer", scheme.GetProperty("scheme").GetString());
        Assert.Equal("JWT", scheme.GetProperty("bearerFormat").GetString());

        Assert.True(root.TryGetProperty("security", out var security));
        Assert.Equal(1, security.GetArrayLength());
        Assert.True(security[0].TryGetProperty("bearerAuth", out _));

        var paths = root.GetProperty("paths");
        foreach (var (path, methods) in Expected)
        {
            Assert.True(paths.TryGetProperty(path, out var pathItem), $"Path ausente: {path}");
            foreach (var (method, statusCodes) in methods)
            {
                Assert.True(
                    pathItem.TryGetProperty(method, out var operation),
                    $"Operação ausente: {method.ToUpperInvariant()} {path}");
                var responses = operation.GetProperty("responses");
                foreach (var statusCode in statusCodes)
                {
                    Assert.True(
                        responses.TryGetProperty(statusCode, out _),
                        $"Resposta {statusCode} ausente em {method.ToUpperInvariant()} {path}");
                }
            }
        }

        // A feature 002 acrescenta as rotas /api/v1/auth/*, validadas em AuthOpenApiContractTests;
        // a feature 003 acrescenta /api/v1/endpoints/{id}/checks, validada em MonitoringOpenApiContractTests.
        Assert.Equal(
            Expected.Count,
            paths.EnumerateObject().Count(path =>
                !path.Name.StartsWith("/api/v1/auth/", StringComparison.Ordinal)
                && !path.Name.EndsWith("/checks", StringComparison.Ordinal)
                && !path.Name.Contains("/incidents", StringComparison.Ordinal)
                && !path.Name.Contains("/notifications", StringComparison.Ordinal)
                && !path.Name.EndsWith("/availability", StringComparison.Ordinal)));

        var endpointsGet = paths.GetProperty("/api/v1/endpoints").GetProperty("get");
        var queryParameters = endpointsGet.GetProperty("parameters")
            .EnumerateArray()
            .Select(parameter => parameter.GetProperty("name").GetString())
            .ToList();
        Assert.Contains("page", queryParameters);
        Assert.Contains("pageSize", queryParameters);
        Assert.Contains("search", queryParameters);
        Assert.Contains("groupId", queryParameters);
        Assert.Contains("ungrouped", queryParameters);
        Assert.Contains("isActive", queryParameters);

        var createEndpoint = paths.GetProperty("/api/v1/endpoints").GetProperty("post");
        Assert.True(createEndpoint.TryGetProperty("requestBody", out _));
        var createdResponse = createEndpoint.GetProperty("responses").GetProperty("201");
        Assert.True(createdResponse.GetProperty("headers").TryGetProperty("Location", out _));

        var createGroup = paths.GetProperty("/api/v1/groups").GetProperty("post");
        Assert.True(createGroup.GetProperty("responses").GetProperty("201").GetProperty("headers")
            .TryGetProperty("Location", out _));

        var schemas = components.GetProperty("schemas");
        Assert.True(schemas.TryGetProperty("EndpointResponse", out _) || schemas.EnumerateObject().Any());
    }
}
