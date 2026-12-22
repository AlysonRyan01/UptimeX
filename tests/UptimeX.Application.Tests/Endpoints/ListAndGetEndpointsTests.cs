using UptimeX.Application.Endpoints.Queries.GetEndpointById;
using UptimeX.Application.Endpoints.Queries.ListEndpoints;
using UptimeX.Application.Tests.Fakes;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Application.Tests.Endpoints;

public sealed class ListAndGetEndpointsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _tenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly Guid _otherTenantId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private readonly InMemoryEndpointRepository _endpoints = new();
    private readonly InMemoryEndpointHealthRepository _health = new();

    private ListEndpointsHandler CreateListHandler() =>
        new(new ListEndpointsQueryValidator(), _endpoints, _health, new FakeCurrentUser(_tenantId));

    private GetEndpointByIdHandler CreateGetHandler() =>
        new(_endpoints, _health, new FakeCurrentUser(_tenantId));

    [Fact]
    public async Task List_DefaultQuery_ReturnsTenantScopedPageOrderedByName()
    {
        var groupId = SeedGroup();
        SeedEndpoint("Zeta", "https://zeta.example.com", true, groupId);
        SeedEndpoint("Alpha", "https://alpha.example.com", true, null);
        SeedEndpoint("Beta", "https://beta.example.com", false, groupId);
        var otherTenantEndpoint = SeedEndpoint("Outro", "https://outro.example.com", true, null, _otherTenantId);

        var result = await CreateListHandler().HandleAsync(new ListEndpointsQuery(null, null, null, null, null, null));

        Assert.True(result.IsSuccess);
        var page = result.Value;
        Assert.Equal(1, page.Page);
        Assert.Equal(20, page.PageSize);
        Assert.Equal(3, page.TotalItems);
        Assert.Equal(1, page.TotalPages);
        Assert.Equal(["Alpha", "Beta", "Zeta"], page.Items.Select(item => item.Name));
        Assert.DoesNotContain(page.Items, item => item.Id == otherTenantEndpoint.Id);
    }

    [Fact]
    public async Task List_WithSearch_MatchesNameOrUrlCaseInsensitively()
    {
        SeedEndpoint("Pagamentos", "https://pagamentos.example.com/health", true, null);
        SeedEndpoint("Usuários", "https://usuarios.example.com/api", true, null);

        var byName = await CreateListHandler().HandleAsync(
            new ListEndpointsQuery(1, 20, "pagam", null, null, null));
        var byUrl = await CreateListHandler().HandleAsync(
            new ListEndpointsQuery(1, 20, "USUARIOS", null, null, null));

        Assert.True(byName.IsSuccess);
        Assert.Single(byName.Value.Items);
        Assert.Equal("Pagamentos", byName.Value.Items[0].Name);
        Assert.True(byUrl.IsSuccess);
        Assert.Single(byUrl.Value.Items);
        Assert.Equal("Usuários", byUrl.Value.Items[0].Name);
    }

    [Fact]
    public async Task List_WithGroupFilter_ReturnsOnlyGroupEndpoints()
    {
        var groupId = SeedGroup();
        SeedEndpoint("Com grupo", "https://a.example.com", true, groupId);
        SeedEndpoint("Sem grupo", "https://b.example.com", true, null);

        var result = await CreateListHandler().HandleAsync(
            new ListEndpointsQuery(1, 20, null, groupId, null, null));

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal("Com grupo", result.Value.Items[0].Name);
    }

    [Fact]
    public async Task List_WithUngroupedFilter_ReturnsOnlyEndpointsWithoutGroup()
    {
        var groupId = SeedGroup();
        SeedEndpoint("Com grupo", "https://a.example.com", true, groupId);
        SeedEndpoint("Sem grupo", "https://b.example.com", true, null);

        var result = await CreateListHandler().HandleAsync(
            new ListEndpointsQuery(1, 20, null, null, true, null));

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal("Sem grupo", result.Value.Items[0].Name);
    }

    [Fact]
    public async Task List_WithActiveAndInactiveFilter_ReturnsMatchingEndpoints()
    {
        SeedEndpoint("Ativo", "https://a.example.com", true, null);
        SeedEndpoint("Inativo", "https://b.example.com", false, null);

        var active = await CreateListHandler().HandleAsync(
            new ListEndpointsQuery(1, 20, null, null, null, true));
        var inactive = await CreateListHandler().HandleAsync(
            new ListEndpointsQuery(1, 20, null, null, null, false));

        Assert.True(active.IsSuccess);
        Assert.Single(active.Value.Items);
        Assert.Equal("Ativo", active.Value.Items[0].Name);
        Assert.True(inactive.IsSuccess);
        Assert.Single(inactive.Value.Items);
        Assert.Equal("Inativo", inactive.Value.Items[0].Name);
    }

    [Fact]
    public async Task List_Pagination_ReturnsRequestedSliceAndTotals()
    {
        SeedEndpoint("A", "https://a.example.com", true, null);
        SeedEndpoint("B", "https://b.example.com", true, null);
        SeedEndpoint("C", "https://c.example.com", true, null);

        var result = await CreateListHandler().HandleAsync(
            new ListEndpointsQuery(2, 2, null, null, null, null));

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Page);
        Assert.Equal(2, result.Value.PageSize);
        Assert.Equal(3, result.Value.TotalItems);
        Assert.Equal(2, result.Value.TotalPages);
        Assert.Single(result.Value.Items);
        Assert.Equal("C", result.Value.Items[0].Name);
    }

    [Theory]
    [InlineData(0, 20, null, null, null, "page")]
    [InlineData(1, 0, null, null, null, "pageSize")]
    [InlineData(1, 101, null, null, null, "pageSize")]
    [InlineData(1, 20, "search", null, null, "search")]
    public async Task List_InvalidQuery_ReturnsValidationError(
        int? page,
        int? pageSize,
        string? search,
        Guid? groupId,
        bool? ungrouped,
        string expectedField)
    {
        var longSearch = search == "search" ? new string('a', 201) : search;

        var result = await CreateListHandler().HandleAsync(
            new ListEndpointsQuery(page, pageSize, longSearch, groupId, ungrouped, null));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains(expectedField, result.Error.Errors.Keys);
    }

    [Fact]
    public async Task List_GroupIdAndUngroupedTogether_ReturnsValidationError()
    {
        var result = await CreateListHandler().HandleAsync(
            new ListEndpointsQuery(1, 20, null, Guid.NewGuid(), true, null));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("groupId", result.Error.Errors.Keys);
    }

    [Fact]
    public async Task GetById_Found_ReturnsEndpointFromCurrentTenant()
    {
        var endpoint = SeedEndpoint("Alpha", "https://alpha.example.com", true, null);

        var result = await CreateGetHandler().HandleAsync(new GetEndpointByIdQuery(endpoint.Id));

        Assert.True(result.IsSuccess);
        Assert.Equal(endpoint.Id, result.Value.Id);
        Assert.Equal("Alpha", result.Value.Name);
    }

    [Fact]
    public async Task GetById_OtherTenantOrMissing_ReturnsNotFound()
    {
        var endpoint = SeedEndpoint("Alpha", "https://alpha.example.com", true, null);

        var otherTenant = await CreateGetHandler().HandleAsync(new GetEndpointByIdQuery(Guid.NewGuid()));
        var deleted = endpoint;
        deleted.SoftDelete(Now);
        var deletedResult = await CreateGetHandler().HandleAsync(new GetEndpointByIdQuery(deleted.Id));

        Assert.True(otherTenant.IsFailure);
        Assert.Equal(ErrorType.NotFound, otherTenant.Error.Type);
        Assert.True(deletedResult.IsFailure);
        Assert.Equal(ErrorType.NotFound, deletedResult.Error.Type);
    }

    private Guid SeedGroup()
    {
        var group = EndpointGroup.Create(_tenantId, "Produção", null, Now).Value;
        return group.Id;
    }

    private Endpoint SeedEndpoint(
        string name,
        string url,
        bool isActive,
        Guid? groupId,
        Guid? tenantId = null)
    {
        var endpoint = Endpoint.Create(
            tenantId ?? _tenantId,
            name,
            url,
            EndpointHttpMethod.GET,
            null,
            null,
            null,
            isActive,
            groupId,
            Now).Value;
        _endpoints.Add(endpoint);
        return endpoint;
    }
}
