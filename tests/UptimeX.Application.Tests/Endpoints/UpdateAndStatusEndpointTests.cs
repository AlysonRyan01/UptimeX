using UptimeX.Application.Endpoints.Commands.SetEndpointStatus;
using UptimeX.Application.Endpoints.Commands.UpdateEndpoint;
using UptimeX.Application.Tests.Fakes;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Application.Tests.Endpoints;

public sealed class UpdateAndStatusEndpointTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = new(2026, 12, 22, 13, 0, 0, TimeSpan.Zero);
    private readonly Guid _tenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly InMemoryEndpointRepository _endpoints = new();
    private readonly InMemoryEndpointGroupRepository _groups = new();
    private readonly InMemoryEndpointHealthRepository _health = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly InMemoryIncidentRepository _incidents = new();
    private readonly InMemoryEndpointPauseRepository _pauses = new();
    private readonly FixedTimeProvider _time = new(Now);

    private UpdateEndpointHandler CreateUpdateHandler() =>
        new(
            new UpdateEndpointValidator(),
            _endpoints,
            _groups,
            _health,
            new FakeCurrentUser(_tenantId),
            _unitOfWork, new FakeDashboardNotifier(),
            _time);

    private SetEndpointStatusHandler CreateStatusHandler() =>
        new(
            new SetEndpointStatusValidator(),
            _endpoints,
            _health,
            _incidents,
            _pauses,
            new FakeCurrentUser(_tenantId),
            _unitOfWork, new FakeDashboardNotifier(),
            _time);

    [Fact]
    public async Task Update_ValidValues_UpdatesEndpointAndSavesOnce()
    {
        var group = EndpointGroup.Create(_tenantId, "Produção", null, Now).Value;
        _groups.Add(group);
        var endpoint = SeedEndpoint(groupId: null);
        _time.Now = Later;
        var handler = CreateUpdateHandler();

        var result = await handler.HandleAsync(new UpdateEndpointCommand(
            endpoint.Id,
            "  API de Pagamentos v2  ",
            "https://pagamentos.exemplo.com/health",
            "HEAD",
            120,
            15,
            [301, 200, 204],
            group.Id));

        Assert.True(result.IsSuccess);
        var dto = result.Value;
        Assert.Equal("API de Pagamentos v2", dto.Name);
        Assert.Equal(EndpointHttpMethod.HEAD, dto.Method);
        Assert.Equal(120, dto.IntervalSeconds);
        Assert.Equal(15, dto.TimeoutSeconds);
        Assert.Equal([200, 204, 301], dto.ExpectedStatusCodes);
        Assert.Equal(group.Id, dto.Group!.Id);
        Assert.Equal("Produção", dto.Group.Name);
        Assert.Equal(1, _unitOfWork.SaveChangesCalls);
        Assert.Equal(endpoint.Id, _endpoints.AllEndpoints.Single().Id);
        Assert.Equal("API de Pagamentos v2", endpoint.Name);
        Assert.Equal(Later, endpoint.UpdatedAtUtc);
    }

    [Fact]
    public async Task Update_InvalidValues_PreservesPreviousConfiguration()
    {
        var endpoint = SeedEndpoint(groupId: null);
        var handler = CreateUpdateHandler();

        var result = await handler.HandleAsync(new UpdateEndpointCommand(
            endpoint.Id,
            "Nome alterado",
            "ftp://invalido",
            "GET",
            30,
            60,
            [99],
            Guid.NewGuid()));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("url", result.Error.Errors.Keys);
        Assert.Contains("timeoutSeconds", result.Error.Errors.Keys);
        Assert.Contains("expectedStatusCodes", result.Error.Errors.Keys);
        Assert.Equal("Health Check", endpoint.Name);
        Assert.Equal("https://api.exemplo.com/health", endpoint.Url);
        Assert.Equal(300, endpoint.IntervalSeconds);
        Assert.Equal(30, endpoint.TimeoutSeconds);
        Assert.Equal([200], endpoint.ExpectedStatusCodes);
        Assert.Null(endpoint.GroupId);
        Assert.Equal(Now, endpoint.UpdatedAtUtc);
        Assert.Equal(0, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Update_GroupFromAnotherTenant_ReturnsValidationErrorWithoutMutation()
    {
        var otherGroup = EndpointGroup.Create(Guid.NewGuid(), "Outro", null, Now).Value;
        _groups.Add(otherGroup);
        var endpoint = SeedEndpoint(groupId: null);
        var handler = CreateUpdateHandler();

        var result = await handler.HandleAsync(new UpdateEndpointCommand(
            endpoint.Id,
            "Novo nome",
            "https://api.exemplo.com/health",
            "GET",
            300,
            30,
            [200],
            otherGroup.Id));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("groupId", result.Error.Errors.Keys);
        Assert.Equal("Health Check", endpoint.Name);
        Assert.Null(endpoint.GroupId);
        Assert.Equal(0, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Update_MissingOrOtherTenantEndpoint_ReturnsNotFound()
    {
        var otherEndpoint = SeedEndpoint(tenantId: Guid.NewGuid());
        var handler = CreateUpdateHandler();

        var missing = await handler.HandleAsync(new UpdateEndpointCommand(
            Guid.NewGuid(), "Novo", "https://api.exemplo.com", "GET", 30, 10, [200], null));
        var otherTenant = await handler.HandleAsync(new UpdateEndpointCommand(
            otherEndpoint.Id, "Novo", "https://api.exemplo.com", "GET", 30, 10, [200], null));

        Assert.True(missing.IsFailure);
        Assert.Equal(ErrorType.NotFound, missing.Error.Type);
        Assert.True(otherTenant.IsFailure);
        Assert.Equal(ErrorType.NotFound, otherTenant.Error.Type);
        Assert.Equal(0, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task SetStatus_DeactivateAndActivate_PersistsState()
    {
        var endpoint = SeedEndpoint(isActive: true);
        var handler = CreateStatusHandler();

        var deactivate = await handler.HandleAsync(new SetEndpointStatusCommand(endpoint.Id, false));

        Assert.True(deactivate.IsSuccess);
        Assert.False(deactivate.Value.IsActive);
        Assert.False(endpoint.IsActive);
        Assert.Equal(1, _unitOfWork.SaveChangesCalls);

        _time.Now = Later;
        var activate = await handler.HandleAsync(new SetEndpointStatusCommand(endpoint.Id, true));

        Assert.True(activate.IsSuccess);
        Assert.True(activate.Value.IsActive);
        Assert.True(endpoint.IsActive);
        Assert.Equal(2, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task SetStatus_MissingIsActive_ReturnsValidationError()
    {
        var endpoint = SeedEndpoint();
        var handler = CreateStatusHandler();

        var result = await handler.HandleAsync(new SetEndpointStatusCommand(endpoint.Id, null));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("isActive", result.Error.Errors.Keys);
        Assert.Equal(0, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task SetStatus_MissingOrOtherTenant_ReturnsNotFound()
    {
        var otherEndpoint = SeedEndpoint(tenantId: Guid.NewGuid());
        var handler = CreateStatusHandler();

        var missing = await handler.HandleAsync(new SetEndpointStatusCommand(Guid.NewGuid(), false));
        var otherTenant = await handler.HandleAsync(new SetEndpointStatusCommand(otherEndpoint.Id, false));

        Assert.True(missing.IsFailure);
        Assert.Equal(ErrorType.NotFound, missing.Error.Type);
        Assert.True(otherTenant.IsFailure);
        Assert.Equal(ErrorType.NotFound, otherTenant.Error.Type);
        Assert.Equal(0, _unitOfWork.SaveChangesCalls);
    }

    private Endpoint SeedEndpoint(bool isActive = true, Guid? groupId = null, Guid? tenantId = null)
    {
        var endpoint = Endpoint.Create(
            tenantId ?? _tenantId,
            "Health Check",
            "https://api.exemplo.com/health",
            EndpointHttpMethod.GET,
            300,
            30,
            [200],
            isActive,
            groupId,
            Now).Value;
        _endpoints.Add(endpoint);
        return endpoint;
    }
}
