using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Application.EndpointGroups.Dtos;
using UptimeX.Application.Endpoints.Dtos;
using UptimeX.Domain.Enums;
using UptimeX.Shared;

namespace UptimeX.Api.IntegrationTests.Endpoints;

[Collection("api")]
public sealed class CreateAndQueryEndpointsTests(DatabaseFixture fixture)
{
    private static Guid NewTenant() => Guid.NewGuid();

    [Fact]
    public async Task Create_WithDefaults_Returns201WithLocationAndDefaults()
    {
        var tenantId = NewTenant();
        var client = fixture.CreateClient(tenantId);

        var response = await client.PostJsonAsync(
            "/api/v1/endpoints",
            new { name = "Health Check", url = "https://api.exemplo.com/health", method = "GET" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.ReadJsonAsync<EndpointDto>();
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal("Health Check", created.Name);
        Assert.Equal("https://api.exemplo.com/health", created.Url);
        Assert.Equal(EndpointHttpMethod.GET, created.Method);
        Assert.Equal(300, created.IntervalSeconds);
        Assert.Equal(30, created.TimeoutSeconds);
        Assert.Equal([200], created.ExpectedStatusCodes);
        Assert.True(created.IsActive);
        Assert.Null(created.Group);
        Assert.NotEqual(default, created.CreatedAt);
        Assert.NotEqual(default, created.UpdatedAt);

        var location = response.Headers.Location?.ToString();
        Assert.NotNull(location);
        Assert.EndsWith($"/api/v1/endpoints/{created.Id}", location);

        var getResponse = await client.GetAsync($"/api/v1/endpoints/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var fetched = await getResponse.ReadJsonAsync<EndpointDto>();
        Assert.Equal(created.Id, fetched.Id);
        Assert.Equal(created.Name, fetched.Name);
        Assert.Equal([200], fetched.ExpectedStatusCodes);

        var listResponse = await client.GetAsync("/api/v1/endpoints");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var page = await listResponse.ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(1, page.TotalItems);
        Assert.Equal(1, page.TotalPages);
        Assert.Equal(1, page.Page);
        Assert.Equal(20, page.PageSize);
        Assert.Equal(created.Id, page.Items.Single().Id);
    }

    [Fact]
    public async Task Create_WithCustomValuesAndGroup_ReturnsNormalizedConfiguration()
    {
        var tenantId = NewTenant();
        var client = fixture.CreateClient(tenantId);
        var group = await CreateGroupAsync(client, "Producao");

        var response = await client.PostJsonAsync(
            "/api/v1/endpoints",
            new
            {
                name = "API de Pagamentos",
                url = "https://pagamentos.exemplo.com/health",
                method = "GET",
                intervalSeconds = 60,
                timeoutSeconds = 10,
                expectedStatusCodes = new[] { 204, 200 },
                isActive = true,
                groupId = group.Id
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.ReadJsonAsync<EndpointDto>();
        Assert.Equal(60, created.IntervalSeconds);
        Assert.Equal(10, created.TimeoutSeconds);
        Assert.Equal([200, 204], created.ExpectedStatusCodes);
        Assert.NotNull(created.Group);
        Assert.Equal(group.Id, created.Group!.Id);
        Assert.Equal("Producao", created.Group.Name);
    }

    [Fact]
    public async Task Create_InvalidPayload_Returns400ProblemDetailsWithFieldErrors()
    {
        var tenantId = NewTenant();
        var client = fixture.CreateClient(tenantId);

        var response = await client.PostJsonAsync(
            "/api/v1/endpoints",
            new
            {
                name = " ",
                url = "ftp://invalida",
                method = "TRACE",
                intervalSeconds = 30,
                timeoutSeconds = 60,
                expectedStatusCodes = new[] { 99, 99 },
                groupId = Guid.NewGuid()
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var document = await response.ReadJsonDocumentAsync();
        var root = document.RootElement;
        Assert.Equal(400, root.GetProperty("status").GetInt32());
        Assert.Equal("Dados inválidos", root.GetProperty("title").GetString());
        var errors = root.GetProperty("errors");
        Assert.True(errors.TryGetProperty("name", out _));
        Assert.True(errors.TryGetProperty("url", out _));
        Assert.True(errors.TryGetProperty("method", out _));
        Assert.True(errors.TryGetProperty("timeoutSeconds", out _));
        Assert.True(errors.TryGetProperty("expectedStatusCodes", out _));

        var list = await client.GetAsync("/api/v1/endpoints");
        var page = await list.ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(0, page.TotalItems);
    }

    [Fact]
    public async Task Create_InvalidDuplicateCodes_Returns400()
    {
        var client = fixture.CreateClient(NewTenant());

        var response = await client.PostJsonAsync(
            "/api/v1/endpoints",
            new
            {
                name = "API",
                url = "https://api.exemplo.com",
                method = "GET",
                expectedStatusCodes = new[] { 200, 200 }
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = await response.ReadJsonDocumentAsync();
        Assert.True(document.RootElement.GetProperty("errors").TryGetProperty("expectedStatusCodes", out _));
    }

    [Fact]
    public async Task Create_GroupNotFound_Returns400OnGroupIdWithoutRevealingExistence()
    {
        var client = fixture.CreateClient(NewTenant());

        var response = await client.PostJsonAsync(
            "/api/v1/endpoints",
            new
            {
                name = "API",
                url = "https://api.exemplo.com",
                method = "GET",
                groupId = Guid.NewGuid()
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = await response.ReadJsonDocumentAsync();
        var errors = document.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("groupId", out var groupErrors));
        Assert.Contains(
            "O grupo informado não existe.",
            groupErrors.EnumerateArray().Select(item => item.GetString()));
    }

    [Fact]
    public async Task Endpoints_WithoutAuthentication_Return401()
    {
        var client = fixture.CreateAnonymousClient();

        var list = await client.GetAsync("/api/v1/endpoints");
        var create = await client.PostJsonAsync(
            "/api/v1/endpoints",
            new { name = "API", url = "https://api.exemplo.com", method = "GET" });

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
    }

    [Fact]
    public async Task List_FiltersSearchPaginationAndOrdering()
    {
        var client = fixture.CreateClient(NewTenant());
        var group = await CreateGroupAsync(client, "Pagamentos");
        var first = await CreateEndpointAsync(
            client, "Zeta API", "https://zeta.example.com/health", groupId: null);
        var second = await CreateEndpointAsync(
            client, "Alpha API", "https://alpha.example.com/pagamentos", groupId: group.Id, isActive: false);
        var third = await CreateEndpointAsync(
            client, "Beta API", "https://beta.example.com/health", groupId: null);

        var searchByName = await client.GetAsync("/api/v1/endpoints?search=zeta");
        Assert.Equal(HttpStatusCode.OK, searchByName.StatusCode);
        var searchPage = await searchByName.ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(1, searchPage.TotalItems);
        Assert.Equal(first.Id, searchPage.Items.Single().Id);

        var searchByUrl = await client.GetAsync("/api/v1/endpoints?search=PAGAMENTOS");
        var urlPage = await searchByUrl.ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(1, urlPage.TotalItems);
        Assert.Equal(second.Id, urlPage.Items.Single().Id);

        var byGroup = await client.GetAsync($"/api/v1/endpoints?groupId={group.Id}");
        var groupPage = await byGroup.ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(1, groupPage.TotalItems);
        Assert.Equal(second.Id, groupPage.Items.Single().Id);
        Assert.Equal(group.Id, groupPage.Items.Single().Group?.Id);

        var ungrouped = await client.GetAsync("/api/v1/endpoints?ungrouped=true");
        var ungroupedPage = await ungrouped.ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(2, ungroupedPage.TotalItems);
        Assert.DoesNotContain(ungroupedPage.Items, item => item.Id == second.Id);

        var inactive = await client.GetAsync("/api/v1/endpoints?isActive=false");
        var inactivePage = await inactive.ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(1, inactivePage.TotalItems);
        Assert.Equal(second.Id, inactivePage.Items.Single().Id);

        var all = await client.GetAsync("/api/v1/endpoints?page=1&pageSize=2");
        var firstPage = await all.ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(3, firstPage.TotalItems);
        Assert.Equal(2, firstPage.TotalPages);
        Assert.Equal(2, firstPage.Items.Count);
        Assert.Equal(["Alpha API", "Beta API"], firstPage.Items.Select(item => item.Name));
        Assert.Equal(third.Id, firstPage.Items[1].Id);

        var secondPageResponse = await client.GetAsync("/api/v1/endpoints?page=2&pageSize=2");
        var secondPage = await secondPageResponse.ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Single(secondPage.Items);
        Assert.Equal("Zeta API", secondPage.Items[0].Name);

        var invalidCombination = await client.GetAsync(
            $"/api/v1/endpoints?groupId={group.Id}&ungrouped=true");
        Assert.Equal(HttpStatusCode.BadRequest, invalidCombination.StatusCode);
        using var problem = await invalidCombination.ReadJsonDocumentAsync();
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("groupId", out _));
    }

    [Fact]
    public async Task CrossTenant_GetAndList_NeverRevealEndpoints()
    {
        var tenantA = NewTenant();
        var tenantB = NewTenant();
        var clientA = fixture.CreateClient(tenantA);
        var clientB = fixture.CreateClient(tenantB);
        var endpoint = await CreateEndpointAsync(clientA, "Somente A", "https://a.example.com/health");

        var getResponse = await clientB.GetAsync($"/api/v1/endpoints/{endpoint.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
        Assert.Equal("application/problem+json", getResponse.Content.Headers.ContentType?.MediaType);
        using var problem = await getResponse.ReadJsonDocumentAsync();
        Assert.Equal(404, problem.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(
            "O recurso solicitado não foi encontrado.",
            problem.RootElement.GetProperty("detail").GetString());

        var listResponse = await clientB.GetAsync("/api/v1/endpoints");
        var page = await listResponse.ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(0, page.TotalItems);
    }

    [Fact]
    public async Task GetById_UnknownId_ReturnsGeneric404()
    {
        var client = fixture.CreateClient(NewTenant());

        var response = await client.GetAsync($"/api/v1/endpoints/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var problem = await response.ReadJsonDocumentAsync();
        Assert.Equal(404, problem.RootElement.GetProperty("status").GetInt32());
        Assert.False(problem.RootElement.TryGetProperty("errors", out _));
    }

    private static async Task<GroupDto> CreateGroupAsync(
        HttpClient client,
        string name,
        string? description = null)
    {
        var response = await client.PostJsonAsync(
            "/api/v1/groups",
            new { name, description });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadJsonAsync<GroupDto>();
    }

    private static async Task<EndpointDto> CreateEndpointAsync(
        HttpClient client,
        string name,
        string url,
        Guid? groupId = null,
        bool isActive = true)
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
                isActive,
                groupId
            });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadJsonAsync<EndpointDto>();
    }
}
