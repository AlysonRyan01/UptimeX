using System.Net;
using System.Text.Json;
using UptimeX.Api.IntegrationTests.Infrastructure;

namespace UptimeX.Api.IntegrationTests.Contracts;

[Collection("api")]
public sealed class NotificationsOpenApiContractTests(DatabaseFixture fixture)
{
    // Conforme specs/005-notifications/contracts/openapi.yaml.
    private static readonly (string Path, string Method, string[] Codes)[] Operations =
    [
        ("/api/v1/notifications/preferences", "get", ["200", "401"]),
        ("/api/v1/notifications/preferences", "put", ["200", "400", "401"]),
        ("/api/v1/notifications/preferences/muted-endpoints/{endpointId}", "put", ["204", "401", "404"]),
        ("/api/v1/notifications/preferences/muted-endpoints/{endpointId}", "delete", ["204", "401", "404"]),
        ("/api/v1/incidents/{id}/notifications", "get", ["200", "401", "404"])
    ];

    [Fact]
    public async Task SwaggerDocument_MatchesTheNotificationsContract()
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

        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");
        AssertProperties(schemas, "NotificationPreferencesDto", ["incidentAlertsEnabled", "mutedEndpointIds"]);
        AssertProperties(schemas, "NotificationDto", ["id", "kind", "status", "recipientName", "createdAt", "sentAt", "attempts", "failureReason"]);
        AssertProperties(schemas, "NotificationListDto", ["items"]);
        AssertProperties(schemas, "UpdatePreferencesRequest", ["incidentAlertsEnabled"]);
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
