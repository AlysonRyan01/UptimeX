using System.Net;
using UptimeX.Api.IntegrationTests.Infrastructure;

namespace UptimeX.Api.IntegrationTests.Contracts;

[Collection("api")]
public sealed class MonitoringOpenApiContractTests(DatabaseFixture fixture)
{
    // Conforme specs/003-periodic-monitoring/contracts/openapi.yaml.
    private static readonly (string Path, string Method, string[] Codes)[] Operations =
    [
        ("/api/v1/endpoints/{id}/checks", "get", ["200", "400", "401", "404"]),
        ("/api/v1/endpoints/{id}/checks", "post", ["202", "401", "404", "409", "429"])
    ];

    [Fact]
    public async Task SwaggerDocument_ExposesMonitoringRoutesAndStateFilter()
    {
        var response = await fixture.CreateAnonymousClient().GetAsync("/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = await response.ReadJsonDocumentAsync();
        var paths = document.RootElement.GetProperty("paths");

        foreach (var (path, method, codes) in Operations)
        {
            Assert.True(paths.TryGetProperty(path, out var item), $"Path ausente: {path}");
            Assert.True(item.TryGetProperty(method, out var operation), $"Operação ausente: {method} {path}");
            foreach (var code in codes)
            {
                Assert.True(operation.GetProperty("responses").TryGetProperty(code, out _), $"Resposta {code} ausente em {method} {path}");
            }
        }

        var list = paths.GetProperty("/api/v1/endpoints").GetProperty("get").GetProperty("parameters");
        Assert.Contains(list.EnumerateArray(), parameter => parameter.GetProperty("name").GetString() == "state");

        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");
        Assert.True(schemas.TryGetProperty("EndpointHealthDto", out var health));
        Assert.True(health.GetProperty("properties").TryGetProperty("state", out _));
        Assert.True(schemas.TryGetProperty("CheckHistoryDto", out _));
    }
}
