using System.Net;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Application.EndpointGroups.Dtos;
using UptimeX.Application.Endpoints.Dtos;
using UptimeX.Shared;

namespace UptimeX.Api.IntegrationTests.Groups;

[Collection("api")]
public sealed class GroupManagementTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task Create_ValidGroup_Returns201WithLocationAndNormalizedFields()
    {
        var client = fixture.CreateClient(Guid.NewGuid());

        var response = await client.PostJsonAsync(
            "/api/v1/groups",
            new { name = "  Producao  ", description = "  APIs de producao  " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var group = await response.ReadJsonAsync<GroupDto>();
        Assert.NotEqual(Guid.Empty, group.Id);
        Assert.Equal("Producao", group.Name);
        Assert.Equal("APIs de producao", group.Description);
        Assert.Equal(0, group.EndpointCount);
        Assert.NotEqual(default, group.CreatedAt);
        Assert.NotEqual(default, group.UpdatedAt);
        Assert.EndsWith($"/api/v1/groups/{group.Id}", response.Headers.Location?.ToString());

        var list = await (await client.GetAsync("/api/v1/groups"))
            .ReadJsonAsync<PagedResult<GroupDto>>();
        Assert.Equal(1, list.TotalItems);
        Assert.Equal(group.Id, list.Items.Single().Id);
    }

    [Fact]
    public async Task Create_DuplicateNameDifferentCase_Returns409WithConflictCode()
    {
        var client = fixture.CreateClient(Guid.NewGuid());
        await CreateGroupAsync(client, "Producao");

        var response = await client.PostJsonAsync("/api/v1/groups", new { name = "producao" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = await response.ReadJsonDocumentAsync();
        Assert.Equal(409, problem.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("Nome de grupo já utilizado", problem.RootElement.GetProperty("title").GetString());
        Assert.Equal("Já existe um grupo com este nome.", problem.RootElement.GetProperty("detail").GetString());
        Assert.Equal("group_name_conflict", problem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Create_InvalidPayload_Returns400WithFieldErrors()
    {
        var client = fixture.CreateClient(Guid.NewGuid());

        var response = await client.PostJsonAsync(
            "/api/v1/groups",
            new { name = " ", description = new string('d', 256) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = await response.ReadJsonDocumentAsync();
        var errors = problem.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("name", out _));
        Assert.True(errors.TryGetProperty("description", out _));
    }

    [Fact]
    public async Task List_ReturnsGroupsWithNonDeletedEndpointCountsOrderedByName()
    {
        var client = fixture.CreateClient(Guid.NewGuid());
        var alpha = await CreateGroupAsync(client, "Alpha");
        var beta = await CreateGroupAsync(client, "Beta");
        var endpointA = await CreateEndpointAsync(client, "A", "https://a.example.com", alpha.Id);
        await CreateEndpointAsync(client, "B", "https://b.example.com", alpha.Id);
        await CreateEndpointAsync(client, "C", "https://c.example.com", beta.Id);
        await CreateEndpointAsync(client, "D", "https://d.example.com", null);
        var deletedResponse = await client.DeleteAsync($"/api/v1/endpoints/{endpointA.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deletedResponse.StatusCode);

        var page = await (await client.GetAsync("/api/v1/groups"))
            .ReadJsonAsync<PagedResult<GroupDto>>();

        Assert.Equal(2, page.TotalItems);
        Assert.Equal(["Alpha", "Beta"], page.Items.Select(item => item.Name));
        Assert.Equal(1, page.Items[0].EndpointCount);
        Assert.Equal(1, page.Items[1].EndpointCount);
    }

    [Fact]
    public async Task List_PaginationAndValidation_Work()
    {
        var client = fixture.CreateClient(Guid.NewGuid());
        await CreateGroupAsync(client, "Alpha");
        await CreateGroupAsync(client, "Beta");
        await CreateGroupAsync(client, "Gamma");

        var page = await (await client.GetAsync("/api/v1/groups?page=2&pageSize=2"))
            .ReadJsonAsync<PagedResult<GroupDto>>();
        Assert.Equal(2, page.Page);
        Assert.Equal(2, page.PageSize);
        Assert.Equal(3, page.TotalItems);
        Assert.Equal(2, page.TotalPages);
        Assert.Single(page.Items);
        Assert.Equal("Gamma", page.Items[0].Name);

        var invalid = await client.GetAsync("/api/v1/groups?pageSize=101");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var problem = await invalid.ReadJsonDocumentAsync();
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("pageSize", out _));
    }

    [Fact]
    public async Task Update_RenamesAndUpdatesDescriptionWithCounts()
    {
        var client = fixture.CreateClient(Guid.NewGuid());
        var group = await CreateGroupAsync(client, "Producao");
        var endpoint = await CreateEndpointAsync(client, "A", "https://a.example.com", group.Id);

        var response = await client.PutJsonAsync(
            $"/api/v1/groups/{group.Id}",
            new { name = "Homologacao", description = "APIs de teste" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.ReadJsonAsync<GroupDto>();
        Assert.Equal(group.Id, updated.Id);
        Assert.Equal("Homologacao", updated.Name);
        Assert.Equal("APIs de teste", updated.Description);
        Assert.Equal(1, updated.EndpointCount);

        var fetched = await (await client.GetAsync($"/api/v1/endpoints/{endpoint.Id}"))
            .ReadJsonAsync<EndpointDto>();
        Assert.Equal("Homologacao", fetched.Group?.Name);
    }

    [Fact]
    public async Task Update_DuplicateName_Returns409AndPreservesGroup()
    {
        var client = fixture.CreateClient(Guid.NewGuid());
        await CreateGroupAsync(client, "Producao");
        var other = await CreateGroupAsync(client, "Homologacao");

        var response = await client.PutJsonAsync(
            $"/api/v1/groups/{other.Id}",
            new { name = "PRODUCAO", description = (string?)null });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var problem = await response.ReadJsonDocumentAsync();
        Assert.Equal("group_name_conflict", problem.RootElement.GetProperty("code").GetString());

        var page = await (await client.GetAsync("/api/v1/groups"))
            .ReadJsonAsync<PagedResult<GroupDto>>();
        Assert.Contains(page.Items, item => item.Id == other.Id && item.Name == "Homologacao");
    }

    [Fact]
    public async Task Delete_GroupWithEndpoints_KeepsEndpointsUngrouped()
    {
        var client = fixture.CreateClient(Guid.NewGuid());
        var group = await CreateGroupAsync(client, "Producao");
        var grouped = await CreateEndpointAsync(client, "A", "https://a.example.com", group.Id);
        var other = await CreateEndpointAsync(client, "B", "https://b.example.com", group.Id);
        var ungrouped = await CreateEndpointAsync(client, "C", "https://c.example.com", null);

        var response = await client.DeleteAsync($"/api/v1/groups/{group.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var groups = await (await client.GetAsync("/api/v1/groups"))
            .ReadJsonAsync<PagedResult<GroupDto>>();
        Assert.Equal(0, groups.TotalItems);

        var fetchedGrouped = await (await client.GetAsync($"/api/v1/endpoints/{grouped.Id}"))
            .ReadJsonAsync<EndpointDto>();
        var fetchedOther = await (await client.GetAsync($"/api/v1/endpoints/{other.Id}"))
            .ReadJsonAsync<EndpointDto>();
        var fetchedUngrouped = await (await client.GetAsync($"/api/v1/endpoints/{ungrouped.Id}"))
            .ReadJsonAsync<EndpointDto>();
        Assert.Null(fetchedGrouped.Group);
        Assert.Null(fetchedOther.Group);
        Assert.Null(fetchedUngrouped.Group);
        Assert.Equal(grouped.Id, fetchedGrouped.Id);

        var all = await (await client.GetAsync("/api/v1/endpoints"))
            .ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(3, all.TotalItems);

        var ungroupedFilter = await (await client.GetAsync("/api/v1/endpoints?ungrouped=true"))
            .ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(3, ungroupedFilter.TotalItems);
    }

    [Fact]
    public async Task Endpoints_AssignMoveRemoveGroupAndFilterByGroup()
    {
        var client = fixture.CreateClient(Guid.NewGuid());
        var first = await CreateGroupAsync(client, "Primeiro");
        var second = await CreateGroupAsync(client, "Segundo");
        var endpoint = await CreateEndpointAsync(client, "API", "https://api.example.com", null);

        var assign = await client.PutJsonAsync(
            $"/api/v1/endpoints/{endpoint.Id}",
            UpdateBody(first.Id));
        Assert.Equal(HttpStatusCode.OK, assign.StatusCode);
        Assert.Equal(first.Id, (await assign.ReadJsonAsync<EndpointDto>()).Group?.Id);

        var byFirst = await (await client.GetAsync($"/api/v1/endpoints?groupId={first.Id}"))
            .ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(1, byFirst.TotalItems);
        Assert.Equal(endpoint.Id, byFirst.Items.Single().Id);

        var move = await client.PutJsonAsync(
            $"/api/v1/endpoints/{endpoint.Id}",
            UpdateBody(second.Id));
        Assert.Equal(HttpStatusCode.OK, move.StatusCode);
        Assert.Equal(second.Id, (await move.ReadJsonAsync<EndpointDto>()).Group?.Id);

        var byFirstAfterMove = await (await client.GetAsync($"/api/v1/endpoints?groupId={first.Id}"))
            .ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(0, byFirstAfterMove.TotalItems);
        var bySecond = await (await client.GetAsync($"/api/v1/endpoints?groupId={second.Id}"))
            .ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(1, bySecond.TotalItems);

        var remove = await client.PutJsonAsync(
            $"/api/v1/endpoints/{endpoint.Id}",
            UpdateBody(null));
        Assert.Equal(HttpStatusCode.OK, remove.StatusCode);
        Assert.Null((await remove.ReadJsonAsync<EndpointDto>()).Group);

        var ungrouped = await (await client.GetAsync("/api/v1/endpoints?ungrouped=true"))
            .ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(1, ungrouped.TotalItems);
        Assert.Equal(endpoint.Id, ungrouped.Items.Single().Id);
    }

    [Fact]
    public async Task CrossTenant_GroupsAreIsolatedAndReturn404()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var clientA = fixture.CreateClient(tenantA);
        var clientB = fixture.CreateClient(tenantB);
        var groupA = await CreateGroupAsync(clientA, "Somente A");
        var endpointA = await CreateEndpointAsync(clientA, "API A", "https://a.example.com", groupA.Id);

        var listB = await (await clientB.GetAsync("/api/v1/groups"))
            .ReadJsonAsync<PagedResult<GroupDto>>();
        Assert.Equal(0, listB.TotalItems);

        var listEndpointsB = await (await clientB.GetAsync("/api/v1/endpoints"))
            .ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(0, listEndpointsB.TotalItems);

        var update = await clientB.PutJsonAsync(
            $"/api/v1/groups/{groupA.Id}",
            new { name = "Invasao", description = (string?)null });
        var delete = await clientB.DeleteAsync($"/api/v1/groups/{groupA.Id}");
        var getEndpoint = await clientB.GetAsync($"/api/v1/endpoints/{endpointA.Id}");
        var filterByGroupA = await clientB.GetAsync($"/api/v1/endpoints?groupId={groupA.Id}");

        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, getEndpoint.StatusCode);
        var filtered = await filterByGroupA.ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(0, filtered.TotalItems);

        var stillThere = await (await clientA.GetAsync("/api/v1/groups"))
            .ReadJsonAsync<PagedResult<GroupDto>>();
        Assert.Equal(1, stillThere.TotalItems);
        Assert.Equal("Somente A", stillThere.Items.Single().Name);

        var filterByGroupAAsA = await (await clientA.GetAsync($"/api/v1/endpoints?groupId={groupA.Id}"))
            .ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(1, filterByGroupAAsA.TotalItems);

        var duplicateOnB = await clientB.PostJsonAsync("/api/v1/groups", new { name = "Outro Nome" });
        Assert.Equal(HttpStatusCode.Created, duplicateOnB.StatusCode);

        var updateMissing = await clientA.PutJsonAsync(
            $"/api/v1/groups/{Guid.NewGuid()}",
            new { name = "Inexistente", description = (string?)null });
        var deleteMissing = await clientA.DeleteAsync($"/api/v1/groups/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, updateMissing.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deleteMissing.StatusCode);
    }

    [Fact]
    public async Task Groups_WithoutAuthentication_Return401()
    {
        var client = fixture.CreateAnonymousClient();

        var list = await client.GetAsync("/api/v1/groups");
        var create = await client.PostJsonAsync("/api/v1/groups", new { name = "Producao" });
        var update = await client.PutJsonAsync(
            $"/api/v1/groups/{Guid.NewGuid()}",
            new { name = "Producao", description = (string?)null });
        var delete = await client.DeleteAsync($"/api/v1/groups/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, update.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, delete.StatusCode);
    }

    private static object UpdateBody(Guid? groupId) => new
    {
        name = "API",
        url = "https://api.example.com",
        method = "GET",
        intervalSeconds = 300,
        timeoutSeconds = 30,
        expectedStatusCodes = new[] { 200 },
        groupId
    };

    private static async Task<GroupDto> CreateGroupAsync(HttpClient client, string name)
    {
        var response = await client.PostJsonAsync("/api/v1/groups", new { name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadJsonAsync<GroupDto>();
    }

    private static async Task<EndpointDto> CreateEndpointAsync(
        HttpClient client,
        string name,
        string url,
        Guid? groupId)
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
                isActive = true,
                groupId
            });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadJsonAsync<EndpointDto>();
    }
}
