using UptimeX.Application.EndpointGroups.Commands.DeleteGroup;
using UptimeX.Application.EndpointGroups.Commands.UpdateGroup;
using UptimeX.Application.Tests.Fakes;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Application.Tests.EndpointGroups;

public sealed class UpdateAndDeleteGroupsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = new(2026, 12, 22, 13, 0, 0, TimeSpan.Zero);
    private readonly Guid _tenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly InMemoryEndpointGroupRepository _groups = new();
    private readonly InMemoryEndpointRepository _endpoints = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FixedTimeProvider _time = new(Now);

    private UpdateGroupHandler UpdateHandler() =>
        new(
            new UpdateGroupValidator(),
            _groups,
            _endpoints,
            new FakeCurrentUser(_tenantId),
            _unitOfWork,
            _time);

    private DeleteGroupHandler DeleteHandler() =>
        new(
            _groups,
            _endpoints,
            new FakeCurrentUser(_tenantId),
            _unitOfWork,
            _time);

    [Fact]
    public async Task Update_ValidValues_UpdatesGroupWithEndpointCount()
    {
        var group = SeedGroup("Produção");
        SeedEndpoint("E1", _tenantId, group.Id);
        _time.Now = Later;

        var result = await UpdateHandler().HandleAsync(
            new UpdateGroupCommand(group.Id, "  Homologação  ", "  APIs de teste  "));

        Assert.True(result.IsSuccess);
        Assert.Equal("Homologação", result.Value.Name);
        Assert.Equal("APIs de teste", result.Value.Description);
        Assert.Equal(1, result.Value.EndpointCount);
        Assert.Equal(Later, result.Value.UpdatedAt);
        Assert.Equal(1, _unitOfWork.SaveChangesCalls);
        Assert.Equal("HOMOLOGAÇÃO", group.NormalizedName);
    }

    [Fact]
    public async Task Update_DuplicateNameDifferentCase_ReturnsConflictAndPreservesState()
    {
        SeedGroup("Produção");
        var other = SeedGroup("Homologação");

        var result = await UpdateHandler().HandleAsync(
            new UpdateGroupCommand(other.Id, "produção", null));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Conflict, result.Error.Type);
        Assert.Equal("group_name_conflict", result.Error.Code);
        Assert.Equal("Homologação", other.Name);
        Assert.Equal("HOMOLOGAÇÃO", other.NormalizedName);
        Assert.Equal(Now, other.UpdatedAtUtc);
        Assert.Equal(0, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Update_OwnNameWithDifferentCasing_IsAllowed()
    {
        var group = SeedGroup("Produção");

        var result = await UpdateHandler().HandleAsync(
            new UpdateGroupCommand(group.Id, "PRODUÇÃO", "descrição"));

        Assert.True(result.IsSuccess);
        Assert.Equal("PRODUÇÃO", group.Name);
        Assert.Equal("descrição", group.Description);
        Assert.Equal(1, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Update_MissingOrOtherTenantGroup_ReturnsNotFound()
    {
        var other = CreateGroup("Outro", Guid.NewGuid());

        var missing = await UpdateHandler().HandleAsync(
            new UpdateGroupCommand(Guid.NewGuid(), "Nome", null));
        var otherTenant = await UpdateHandler().HandleAsync(
            new UpdateGroupCommand(other.Id, "Nome", null));

        Assert.True(missing.IsFailure);
        Assert.Equal(ErrorType.NotFound, missing.Error.Type);
        Assert.True(otherTenant.IsFailure);
        Assert.Equal(ErrorType.NotFound, otherTenant.Error.Type);
        Assert.Equal(0, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Delete_GroupWithEndpoints_ClearsLinksRemovesGroupAndSavesOnce()
    {
        var group = SeedGroup("Produção");
        var first = SeedEndpoint("E1", _tenantId, group.Id);
        var second = SeedEndpoint("E2", _tenantId, group.Id);
        var ungrouped = SeedEndpoint("E3", _tenantId, null);
        _time.Now = Later;

        var result = await DeleteHandler().HandleAsync(new DeleteGroupCommand(group.Id));

        Assert.True(result.IsSuccess);
        Assert.Equal(1, _unitOfWork.SaveChangesCalls);
        Assert.Empty(_groups.AllGroups);
        Assert.Null(first.GroupId);
        Assert.Null(second.GroupId);
        Assert.Equal(Later, first.UpdatedAtUtc);
        Assert.Equal(Later, second.UpdatedAtUtc);
        Assert.Null(ungrouped.GroupId);
        Assert.Equal(Now, ungrouped.UpdatedAtUtc);
        Assert.Equal(3, _endpoints.AllEndpoints.Count);
        Assert.False(first.IsDeleted);
        Assert.False(second.IsDeleted);
    }

    [Fact]
    public async Task Delete_MissingOrOtherTenantGroup_ReturnsNotFound()
    {
        var other = CreateGroup("Outro", Guid.NewGuid());

        var missing = await DeleteHandler().HandleAsync(new DeleteGroupCommand(Guid.NewGuid()));
        var otherTenant = await DeleteHandler().HandleAsync(new DeleteGroupCommand(other.Id));

        Assert.True(missing.IsFailure);
        Assert.Equal(ErrorType.NotFound, missing.Error.Type);
        Assert.True(otherTenant.IsFailure);
        Assert.Equal(ErrorType.NotFound, otherTenant.Error.Type);
        Assert.Contains(other, _groups.AllGroups);
        Assert.Equal(0, _unitOfWork.SaveChangesCalls);
    }

    private EndpointGroup SeedGroup(string name)
    {
        var group = EndpointGroup.Create(_tenantId, name, null, Now).Value;
        _groups.Add(group);
        return group;
    }

    private EndpointGroup CreateGroup(string name, Guid tenantId)
    {
        var group = EndpointGroup.Create(tenantId, name, null, Now).Value;
        _groups.Add(group);
        return group;
    }

    private Endpoint SeedEndpoint(string name, Guid tenantId, Guid? groupId)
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
        _endpoints.Add(endpoint);
        return endpoint;
    }
}
