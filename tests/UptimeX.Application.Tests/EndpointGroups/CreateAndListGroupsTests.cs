using UptimeX.Application.EndpointGroups.Commands.CreateGroup;
using UptimeX.Application.EndpointGroups.Queries.ListGroups;
using UptimeX.Application.Tests.Fakes;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Application.Tests.EndpointGroups;

public sealed class CreateAndListGroupsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _tenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly Guid _otherTenantId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private readonly InMemoryEndpointGroupRepository _groups = new();
    private readonly InMemoryEndpointRepository _endpoints = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FixedTimeProvider _time = new(Now);

    private CreateGroupHandler CreateHandler(Guid? tenantId = null) =>
        new(
            new CreateGroupValidator(),
            _groups,
            new FakeCurrentUser(tenantId ?? _tenantId),
            _unitOfWork,
            _time);

    private ListGroupsHandler ListHandler(Guid? tenantId = null) =>
        new(
            new ListGroupsQueryValidator(),
            _groups,
            _endpoints,
            new FakeCurrentUser(tenantId ?? _tenantId));

    [Fact]
    public async Task Create_ValidGroup_TrimsNormalizesAndSavesOnce()
    {
        var result = await CreateHandler().HandleAsync(
            new CreateGroupCommand("  Produção  ", "  APIs de produção  "));

        Assert.True(result.IsSuccess);
        var dto = result.Value;
        Assert.Equal("Produção", dto.Name);
        Assert.Equal("APIs de produção", dto.Description);
        Assert.Equal(0, dto.EndpointCount);
        Assert.Equal(Now, dto.CreatedAt);
        Assert.Equal(Now, dto.UpdatedAt);
        Assert.Equal(1, _unitOfWork.SaveChangesCalls);
        var stored = _groups.AllGroups.Single();
        Assert.Equal(_tenantId, stored.TenantId);
        Assert.Equal("PRODUÇÃO", stored.NormalizedName);
    }

    [Fact]
    public async Task Create_DuplicateNameDifferentCase_ReturnsConflict()
    {
        _groups.Add(EndpointGroup.Create(_tenantId, "Produção", null, Now).Value);
        var handler = CreateHandler();

        var result = await handler.HandleAsync(new CreateGroupCommand("produção", null));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Conflict, result.Error.Type);
        Assert.Equal("group_name_conflict", result.Error.Code);
        Assert.Equal("Já existe um grupo com este nome.", result.Error.Message);
        Assert.Single(_groups.AllGroups);
        Assert.Equal(0, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Create_SameNameInAnotherTenant_IsAllowed()
    {
        _groups.Add(EndpointGroup.Create(_tenantId, "Produção", null, Now).Value);

        var result = await CreateHandler(_otherTenantId).HandleAsync(
            new CreateGroupCommand("Produção", null));

        Assert.True(result.IsSuccess);
        Assert.Equal(2, _groups.AllGroups.Count);
        Assert.Equal(1, _unitOfWork.SaveChangesCalls);
    }

    [Theory]
    [InlineData("", null, "name")]
    [InlineData("   ", null, "name")]
    [InlineData("nome", "descricao", "name")]
    [InlineData("Produção", "descricao", "description")]
    public async Task Create_InvalidValues_ReturnsValidationErrorWithoutSaving(
        string name,
        string? description,
        string expectedField)
    {
        var invalidName = name == "nome" ? new string('a', 81) : name;
        var invalidDescription = description == "descricao" ? new string('d', 256) : description;

        var result = await CreateHandler().HandleAsync(
            new CreateGroupCommand(invalidName, invalidDescription));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains(expectedField, result.Error.Errors.Keys);
        Assert.Empty(_groups.AllGroups);
        Assert.Equal(0, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task List_ReturnsTenantScopedGroupsWithNonDeletedEndpointCounts()
    {
        var groupA = EndpointGroup.Create(_tenantId, "Alpha", null, Now).Value;
        var groupB = EndpointGroup.Create(_tenantId, "Beta", null, Now).Value;
        var otherGroup = EndpointGroup.Create(_otherTenantId, "Outro", null, Now).Value;
        _groups.Add(groupA);
        _groups.Add(groupB);
        _groups.Add(otherGroup);

        SeedEndpoint("E1", _tenantId, groupA.Id, deleted: false);
        var deleted = SeedEndpoint("E2", _tenantId, groupA.Id, deleted: true);
        SeedEndpoint("E3", _tenantId, groupB.Id, deleted: false);
        SeedEndpoint("E4", _otherTenantId, otherGroup.Id, deleted: false);

        var result = await ListHandler().HandleAsync(new ListGroupsQuery(1, 20));

        Assert.True(result.IsSuccess);
        var page = result.Value;
        Assert.Equal(2, page.TotalItems);
        Assert.Equal(["Alpha", "Beta"], page.Items.Select(item => item.Name));
        Assert.Equal(1, page.Items[0].EndpointCount);
        Assert.Equal(1, page.Items[1].EndpointCount);
        Assert.True(deleted.IsDeleted);
    }

    [Fact]
    public async Task List_WithPagination_ReturnsRequestedSlice()
    {
        _groups.Add(EndpointGroup.Create(_tenantId, "Alpha", null, Now).Value);
        _groups.Add(EndpointGroup.Create(_tenantId, "Beta", null, Now).Value);
        _groups.Add(EndpointGroup.Create(_tenantId, "Gamma", null, Now).Value);

        var result = await ListHandler().HandleAsync(new ListGroupsQuery(2, 2));

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Page);
        Assert.Equal(2, result.Value.PageSize);
        Assert.Equal(3, result.Value.TotalItems);
        Assert.Equal(2, result.Value.TotalPages);
        Assert.Single(result.Value.Items);
        Assert.Equal("Gamma", result.Value.Items[0].Name);
    }

    [Theory]
    [InlineData(0, 20, "page")]
    [InlineData(1, 0, "pageSize")]
    [InlineData(1, 101, "pageSize")]
    public async Task List_InvalidPagination_ReturnsValidationError(
        int page,
        int pageSize,
        string expectedField)
    {
        var result = await ListHandler().HandleAsync(new ListGroupsQuery(page, pageSize));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains(expectedField, result.Error.Errors.Keys);
    }

    private Endpoint SeedEndpoint(string name, Guid tenantId, Guid groupId, bool deleted)
    {
        var endpoint = Endpoint.Create(
            tenantId,
            name,
            $"https://{name.ToLowerInvariant()}.example.com",
            EndpointHttpMethod.GET,
            300,
            30,
            [200],
            true,
            groupId,
            Now).Value;
        if (deleted)
        {
            Assert.True(endpoint.SoftDelete(Now).IsSuccess);
        }

        _endpoints.Add(endpoint);
        return endpoint;
    }
}
