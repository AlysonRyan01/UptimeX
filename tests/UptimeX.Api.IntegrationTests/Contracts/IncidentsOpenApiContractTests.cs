using System.Net;
using System.Text.Json;
using UptimeX.Api.IntegrationTests.Infrastructure;

namespace UptimeX.Api.IntegrationTests.Contracts;

[Collection("api")]
public sealed class IncidentsOpenApiContractTests(DatabaseFixture fixture)
{
    // Conforme specs/004-incidents/contracts/openapi.yaml.
    private static readonly (string Path, string Method, string[] Codes, string[] Query)[] Operations =
    [
        ("/api/v1/incidents", "get", ["200", "400", "401"], ["endpointId", "status", "from", "to", "page", "pageSize"]),
        ("/api/v1/incidents/availability", "get", ["200", "400", "401"], ["from", "to"]),
        ("/api/v1/incidents/{id}", "get", ["200", "401", "404"], []),
        ("/api/v1/incidents/{id}/resolution", "post", ["200", "400", "401", "404", "409"], []),
        ("/api/v1/incidents/{id}/description", "put", ["200", "400", "401", "404"], []),
        ("/api/v1/endpoints/{id}/incidents", "get", ["200", "400", "401", "404"], ["status", "from", "to", "page", "pageSize"]),
        ("/api/v1/endpoints/{id}/availability", "get", ["200", "400", "401", "404"], ["from", "to"])
    ];

    private static readonly string[] IncidentProperties =
    [
        "id", "endpointId", "endpointName", "status", "startedAt", "endedAt", "durationSeconds",
        "isOngoing", "monitoringPaused", "failureMessage", "description", "resolvedBy"
    ];

    private static readonly string[] AvailabilityProperties =
    [
        "from", "to", "availabilityPercent", "incidentCount", "downtimeSeconds", "monitoredSeconds", "endpointsConsidered"
    ];

    [Fact]
    public async Task SwaggerDocument_MatchesTheIncidentsContract()
    {
        var response = await fixture.CreateAnonymousClient().GetAsync("/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = await response.ReadJsonDocumentAsync();
        var paths = document.RootElement.GetProperty("paths");

        foreach (var (path, method, codes, query) in Operations)
        {
            Assert.True(paths.TryGetProperty(path, out var item), $"Path ausente: {path}");
            Assert.True(item.TryGetProperty(method, out var operation), $"Operação ausente: {method} {path}");

            foreach (var code in codes)
            {
                Assert.True(operation.GetProperty("responses").TryGetProperty(code, out _), $"Resposta {code} ausente em {method} {path}");
            }

            var parameters = operation.TryGetProperty("parameters", out var declared)
                ? declared.EnumerateArray().Select(parameter => parameter.GetProperty("name").GetString()).ToHashSet()
                : [];
            foreach (var name in query)
            {
                Assert.Contains(name, parameters);
            }
        }

        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");
        AssertProperties(schemas, "IncidentDto", IncidentProperties);
        AssertProperties(schemas, "AvailabilityDto", AvailabilityProperties);
        AssertProperties(schemas, "IncidentPageDto", ["items", "page", "pageSize", "totalCount"]);
        AssertProperties(schemas, "IncidentDescriptionRequest", ["description"]);
    }

    private static void AssertProperties(JsonElement schemas, string schema, string[] properties)
    {
        Assert.True(schemas.TryGetProperty(schema, out var definition), $"Schema ausente: {schema}");
        var declared = definition.GetProperty("properties");
        foreach (var property in properties)
        {
            Assert.True(declared.TryGetProperty(property, out _), $"Propriedade {property} ausente em {schema}");
        }
    }
}
