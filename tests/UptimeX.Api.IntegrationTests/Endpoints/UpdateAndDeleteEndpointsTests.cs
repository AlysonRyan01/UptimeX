using System.Net;
using System.Net.Http.Json;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Application.EndpointGroups.Dtos;
using UptimeX.Application.Endpoints.Dtos;
using UptimeX.Domain.Enums;
using UptimeX.Shared;

namespace UptimeX.Api.IntegrationTests.Endpoints;

[Collection("api")]
public sealed class UpdateAndDeleteEndpointsTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task Update_ValidPayload_Returns200AndPersistsNewConfiguration()
    {
        var tenantId = Guid.NewGuid();
        var client = fixture.CreateClient(tenantId);
        var group = await CreateGroupAsync(client, "Producao");
        var endpoint = await CreateEndpointAsync(client, "Health Check", "https://api.exemplo.com/health");

        var response = await client.PutJsonAsync(
            $"/api/v1/endpoints/{endpoint.Id}",
            new
            {
                name = "API de Pagamentos v2",
                url = "https://pagamentos.exemplo.com/health",
                method = "HEAD",
                intervalSeconds = 120,
                timeoutSeconds = 15,
                expectedStatusCodes = new[] { 200, 204, 301 },
                groupId = group.Id
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.ReadJsonAsync<EndpointDto>();
        Assert.Equal(endpoint.Id, updated.Id);
        Assert.Equal("API de Pagamentos v2", updated.Name);
        Assert.Equal("https://pagamentos.exemplo.com/health", updated.Url);
        Assert.Equal(EndpointHttpMethod.HEAD, updated.Method);
        Assert.Equal(120, updated.IntervalSeconds);
        Assert.Equal(15, updated.TimeoutSeconds);
        Assert.Equal([200, 204, 301], updated.ExpectedStatusCodes);
        Assert.NotNull(updated.Group);
        Assert.Equal(group.Id, updated.Group!.Id);
        Assert.True(updated.UpdatedAt >= endpoint.UpdatedAt);

        var fetched = await (await client.GetAsync($"/api/v1/endpoints/{endpoint.Id}"))
            .ReadJsonAsync<EndpointDto>();
        Assert.Equal("API de Pagamentos v2", fetched.Name);
        Assert.Equal(EndpointHttpMethod.HEAD, fetched.Method);
        Assert.Equal(group.Id, fetched.Group?.Id);

        var removeGroup = await client.PutJsonAsync(
            $"/api/v1/endpoints/{endpoint.Id}",
            new
            {
                name = "API de Pagamentos v2",
                url = "https://pagamentos.exemplo.com/health",
                method = "HEAD",
                intervalSeconds = 120,
                timeoutSeconds = 15,
                expectedStatusCodes = new[] { 200, 204, 301 },
                groupId = (Guid?)null
            });
        Assert.Equal(HttpStatusCode.OK, removeGroup.StatusCode);
        var ungrouped = await removeGroup.ReadJsonAsync<EndpointDto>();
        Assert.Null(ungrouped.Group);
    }

    [Fact]
    public async Task Update_InvalidPayload_Returns400AndPreservesPreviousConfiguration()
    {
        var client = fixture.CreateClient(Guid.NewGuid());
        var endpoint = await CreateEndpointAsync(client, "Health Check", "https://api.exemplo.com/health");

        var response = await client.PutJsonAsync(
            $"/api/v1/endpoints/{endpoint.Id}",
            new
            {
                name = "Nome alterado",
                url = "ftp://invalido",
                method = "TRACE",
                intervalSeconds = 30,
                timeoutSeconds = 60,
                expectedStatusCodes = new[] { 99 },
                groupId = (Guid?)null
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var document = await response.ReadJsonDocumentAsync();
        var errors = document.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("url", out _));
        Assert.True(errors.TryGetProperty("method", out _));
        Assert.True(errors.TryGetProperty("timeoutSeconds", out _));
        Assert.True(errors.TryGetProperty("expectedStatusCodes", out _));

        var fetched = await (await client.GetAsync($"/api/v1/endpoints/{endpoint.Id}"))
            .ReadJsonAsync<EndpointDto>();
        Assert.Equal("Health Check", fetched.Name);
        Assert.Equal("https://api.exemplo.com/health", fetched.Url);
        Assert.Equal(300, fetched.IntervalSeconds);
        Assert.Equal(30, fetched.TimeoutSeconds);
        Assert.Equal([200], fetched.ExpectedStatusCodes);
        Assert.Equal(endpoint.UpdatedAt, fetched.UpdatedAt, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task Update_GroupFromAnotherTenant_Returns400WithoutRevealingExistence()
    {
        var clientA = fixture.CreateClient(Guid.NewGuid());
        var clientB = fixture.CreateClient(Guid.NewGuid());
        var groupA = await CreateGroupAsync(clientA, "Somente A");
        var endpointB = await CreateEndpointAsync(clientB, "API B", "https://b.example.com/health");

        var response = await clientB.PutJsonAsync(
            $"/api/v1/endpoints/{endpointB.Id}",
            new
            {
                name = "API B",
                url = "https://b.example.com/health",
                method = "GET",
                intervalSeconds = 300,
                timeoutSeconds = 30,
                expectedStatusCodes = new[] { 200 },
                groupId = groupA.Id
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = await response.ReadJsonDocumentAsync();
        var groupErrors = document.RootElement.GetProperty("errors").GetProperty("groupId");
        Assert.Contains(
            "O grupo informado não existe.",
            groupErrors.EnumerateArray().Select(item => item.GetString()));
    }

    [Fact]
    public async Task Update_CrossTenantOrMissing_ReturnsGeneric404()
    {
        var tenantA = Guid.NewGuid();
        var clientA = fixture.CreateClient(tenantA);
        var clientB = fixture.CreateClient(Guid.NewGuid());
        var endpointA = await CreateEndpointAsync(clientA, "API A", "https://a.example.com/health");

        var crossTenant = await clientB.PutJsonAsync(
            $"/api/v1/endpoints/{endpointA.Id}",
            new
            {
                name = "Invasao",
                url = "https://b.example.com/health",
                method = "GET",
                intervalSeconds = 300,
                timeoutSeconds = 30,
                expectedStatusCodes = new[] { 200 },
                groupId = (Guid?)null
            });
        var missing = await clientA.PutJsonAsync(
            $"/api/v1/endpoints/{Guid.NewGuid()}",
            new
            {
                name = "Inexistente",
                url = "https://a.example.com/health",
                method = "GET",
                intervalSeconds = 300,
                timeoutSeconds = 30,
                expectedStatusCodes = new[] { 200 },
                groupId = (Guid?)null
            });

        Assert.Equal(HttpStatusCode.NotFound, crossTenant.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var problem = await crossTenant.ReadJsonDocumentAsync();
        Assert.Equal(404, problem.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(
            "O recurso solicitado não foi encontrado.",
            problem.RootElement.GetProperty("detail").GetString());

        var fetched = await (await clientA.GetAsync($"/api/v1/endpoints/{endpointA.Id}"))
            .ReadJsonAsync<EndpointDto>();
        Assert.Equal("API A", fetched.Name);
    }

    [Fact]
    public async Task SetStatus_TogglesAndPersistsMonitoringState()
    {
        var client = fixture.CreateClient(Guid.NewGuid());
        var endpoint = await CreateEndpointAsync(client, "Health Check", "https://api.exemplo.com/health");
        Assert.True(endpoint.IsActive);

        var deactivate = await client.PatchJsonAsync(
            $"/api/v1/endpoints/{endpoint.Id}/status",
            new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        var inactive = await deactivate.ReadJsonAsync<EndpointDto>();
        Assert.False(inactive.IsActive);

        var fetchedInactive = await (await client.GetAsync($"/api/v1/endpoints/{endpoint.Id}"))
            .ReadJsonAsync<EndpointDto>();
        Assert.False(fetchedInactive.IsActive);

        var inactiveFilter = await (await client.GetAsync("/api/v1/endpoints?isActive=false"))
            .ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(1, inactiveFilter.TotalItems);
        Assert.Equal(endpoint.Id, inactiveFilter.Items.Single().Id);

        var activate = await client.PatchJsonAsync(
            $"/api/v1/endpoints/{endpoint.Id}/status",
            new { isActive = true });
        Assert.Equal(HttpStatusCode.OK, activate.StatusCode);
        var active = await activate.ReadJsonAsync<EndpointDto>();
        Assert.True(active.IsActive);

        var fetchedActive = await (await client.GetAsync($"/api/v1/endpoints/{endpoint.Id}"))
            .ReadJsonAsync<EndpointDto>();
        Assert.True(fetchedActive.IsActive);
    }

    [Fact]
    public async Task SetStatus_MissingIsActive_Returns400()
    {
        var client = fixture.CreateClient(Guid.NewGuid());
        var endpoint = await CreateEndpointAsync(client, "Health Check", "https://api.exemplo.com/health");

        var response = await client.PatchJsonAsync(
            $"/api/v1/endpoints/{endpoint.Id}/status",
            new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = await response.ReadJsonDocumentAsync();
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("isActive", out _));
    }

    [Fact]
    public async Task SetStatus_CrossTenantOrMissing_Returns404()
    {
        var clientA = fixture.CreateClient(Guid.NewGuid());
        var clientB = fixture.CreateClient(Guid.NewGuid());
        var endpointA = await CreateEndpointAsync(clientA, "API A", "https://a.example.com/health");

        var crossTenant = await clientB.PatchJsonAsync(
            $"/api/v1/endpoints/{endpointA.Id}/status",
            new { isActive = false });
        var missing = await clientA.PatchJsonAsync(
            $"/api/v1/endpoints/{Guid.NewGuid()}/status",
            new { isActive = false });

        Assert.Equal(HttpStatusCode.NotFound, crossTenant.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        var fetched = await (await clientA.GetAsync($"/api/v1/endpoints/{endpointA.Id}"))
            .ReadJsonAsync<EndpointDto>();
        Assert.True(fetched.IsActive);
    }

    [Fact]
    public async Task Delete_SoftDeletesEndpointAndRemovesFromQueries()
    {
        var tenantId = Guid.NewGuid();
        var client = fixture.CreateClient(tenantId);
        var endpoint = await CreateEndpointAsync(client, "Health Check", "https://api.exemplo.com/health");

        var response = await client.DeleteAsync($"/api/v1/endpoints/{endpoint.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/endpoints/{endpoint.Id}")).StatusCode);
        var page = await (await client.GetAsync("/api/v1/endpoints"))
            .ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(0, page.TotalItems);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/v1/endpoints/{endpoint.Id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_CrossTenantOrMissing_Returns404AndKeepsEndpoint()
    {
        var clientA = fixture.CreateClient(Guid.NewGuid());
        var clientB = fixture.CreateClient(Guid.NewGuid());
        var endpointA = await CreateEndpointAsync(clientA, "API A", "https://a.example.com/health");

        var crossTenant = await clientB.DeleteAsync($"/api/v1/endpoints/{endpointA.Id}");
        var missing = await clientA.DeleteAsync($"/api/v1/endpoints/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, crossTenant.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        var fetched = await (await clientA.GetAsync($"/api/v1/endpoints/{endpointA.Id}"))
            .ReadJsonAsync<EndpointDto>();
        Assert.Equal(endpointA.Id, fetched.Id);
    }

    private static async Task<GroupDto> CreateGroupAsync(HttpClient client, string name)
    {
        var response = await client.PostJsonAsync("/api/v1/groups", new { name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadJsonAsync<GroupDto>();
    }

    private static async Task<EndpointDto> CreateEndpointAsync(
        HttpClient client,
        string name,
        string url)
    {
        var response = await client.PostJsonAsync(
            "/api/v1/endpoints",
            new
            {
                name,
                url,
                method = "GET",
                intervalSeconds = 300,
                timeoutSeconds = 30,
                expectedStatusCodes = new[] { 200 },
                isActive = true
            });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadJsonAsync<EndpointDto>();
    }
}
