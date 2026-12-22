using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Domain.Tests.Entities;

public sealed class EndpointLifecycleTests
{
    private static readonly Guid TenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset UpdatedAt = new(2026, 12, 22, 13, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Update_WithValidValues_ReplacesConfigurableFieldsAndPreservesState()
    {
        var endpoint = CreateEndpoint(isActive: false, groupId: Guid.NewGuid());
        var newGroupId = Guid.NewGuid();

        var result = endpoint.Update(
            "  Novo Nome  ",
            "https://novo.exemplo.com/health",
            EndpointHttpMethod.PATCH,
            120,
            20,
            [503, 200, 204],
            newGroupId,
            UpdatedAt);

        Assert.True(result.IsSuccess);
        Assert.Equal("Novo Nome", endpoint.Name);
        Assert.Equal("https://novo.exemplo.com/health", endpoint.Url);
        Assert.Equal(EndpointHttpMethod.PATCH, endpoint.HttpMethod);
        Assert.Equal(120, endpoint.IntervalSeconds);
        Assert.Equal(20, endpoint.TimeoutSeconds);
        Assert.Equal([200, 204, 503], endpoint.ExpectedStatusCodes);
        Assert.Equal(newGroupId, endpoint.GroupId);
        Assert.False(endpoint.IsActive);
        Assert.Equal(TenantId, endpoint.TenantId);
        Assert.Equal(CreatedAt, endpoint.CreatedAtUtc);
        Assert.Equal(UpdatedAt, endpoint.UpdatedAtUtc);
    }

    [Fact]
    public void Update_InvalidValues_ReturnsFailureAndDoesNotMutate()
    {
        var endpoint = CreateEndpoint(isActive: true, groupId: Guid.NewGuid());
        var originalGroupId = endpoint.GroupId;

        var result = endpoint.Update(
            "Novo Nome",
            "ftp://invalido",
            EndpointHttpMethod.GET,
            30,
            60,
            [],
            Guid.NewGuid(),
            UpdatedAt);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("Health Check", endpoint.Name);
        Assert.Equal("https://api.exemplo.com/health", endpoint.Url);
        Assert.Equal(EndpointHttpMethod.GET, endpoint.HttpMethod);
        Assert.Equal(300, endpoint.IntervalSeconds);
        Assert.Equal(30, endpoint.TimeoutSeconds);
        Assert.Equal([200], endpoint.ExpectedStatusCodes);
        Assert.Equal(originalGroupId, endpoint.GroupId);
        Assert.Equal(CreatedAt, endpoint.UpdatedAtUtc);
        Assert.True(endpoint.IsActive);
    }

    [Fact]
    public void Update_DeletingGroupLink_SetsGroupIdToNull()
    {
        var endpoint = CreateEndpoint(groupId: Guid.NewGuid());

        var result = endpoint.Update(
            "Health Check",
            "https://api.exemplo.com/health",
            EndpointHttpMethod.GET,
            300,
            30,
            [200],
            null,
            UpdatedAt);

        Assert.True(result.IsSuccess);
        Assert.Null(endpoint.GroupId);
    }

    [Fact]
    public void SetActive_TogglesAndUpdatesTimestamp()
    {
        var endpoint = CreateEndpoint(isActive: true);

        var deactivate = endpoint.SetActive(false, UpdatedAt);

        Assert.True(deactivate.IsSuccess);
        Assert.False(endpoint.IsActive);
        Assert.Equal(UpdatedAt, endpoint.UpdatedAtUtc);

        var reactivate = endpoint.SetActive(true, UpdatedAt.AddMinutes(5));

        Assert.True(reactivate.IsSuccess);
        Assert.True(endpoint.IsActive);
        Assert.Equal(UpdatedAt.AddMinutes(5), endpoint.UpdatedAtUtc);
    }

    [Fact]
    public void SoftDelete_SetsFlagsAndIsNotRepeatable()
    {
        var endpoint = CreateEndpoint();

        var result = endpoint.SoftDelete(UpdatedAt);

        Assert.True(result.IsSuccess);
        Assert.True(endpoint.IsDeleted);
        Assert.Equal(UpdatedAt, endpoint.DeletedAtUtc);
        Assert.Equal(UpdatedAt, endpoint.UpdatedAtUtc);

        var secondAttempt = endpoint.SoftDelete(UpdatedAt.AddMinutes(1));

        Assert.True(secondAttempt.IsFailure);
        Assert.Equal(ErrorType.Validation, secondAttempt.Error.Type);
        Assert.Equal(UpdatedAt, endpoint.DeletedAtUtc);
    }

    [Fact]
    public void DeletedEndpoint_RejectsFurtherMutations()
    {
        var endpoint = CreateEndpoint();
        Assert.True(endpoint.SoftDelete(UpdatedAt).IsSuccess);

        var update = endpoint.Update(
            "Outro",
            "https://api.exemplo.com/outro",
            EndpointHttpMethod.GET,
            300,
            30,
            [200],
            null,
            UpdatedAt.AddMinutes(1));
        var setActive = endpoint.SetActive(false, UpdatedAt.AddMinutes(1));
        var clearGroup = endpoint.ClearGroup(UpdatedAt.AddMinutes(1));

        Assert.True(update.IsFailure);
        Assert.True(setActive.IsFailure);
        Assert.True(clearGroup.IsFailure);
        Assert.Equal("Health Check", endpoint.Name);
        Assert.True(endpoint.IsActive);
    }

    [Fact]
    public void ClearGroup_RemovesGroupLinkAndUpdatesTimestamp()
    {
        var endpoint = CreateEndpoint(groupId: Guid.NewGuid());

        var result = endpoint.ClearGroup(UpdatedAt);

        Assert.True(result.IsSuccess);
        Assert.Null(endpoint.GroupId);
        Assert.Equal(UpdatedAt, endpoint.UpdatedAtUtc);
    }

    [Fact]
    public void ClearGroup_WhenAlreadyUngrouped_ReturnsSuccessWithoutChangingTimestamp()
    {
        var endpoint = CreateEndpoint(groupId: null);

        var result = endpoint.ClearGroup(UpdatedAt);

        Assert.True(result.IsSuccess);
        Assert.Null(endpoint.GroupId);
        Assert.Equal(CreatedAt, endpoint.UpdatedAtUtc);
    }

    private static Endpoint CreateEndpoint(bool isActive = true, Guid? groupId = null)
    {
        var result = Endpoint.Create(
            TenantId,
            "Health Check",
            "https://api.exemplo.com/health",
            EndpointHttpMethod.GET,
            300,
            30,
            [200],
            isActive,
            groupId,
            CreatedAt);

        Assert.True(result.IsSuccess);
        return result.Value;
    }
}
