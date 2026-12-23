using UptimeX.Application.Endpoints.Commands.CreateEndpoint;
using UptimeX.Application.Tests.Fakes;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Application.Tests.Endpoints;

public sealed class CreateEndpointTests
{
    private readonly Guid _tenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly InMemoryEndpointRepository _endpoints = new();
    private readonly InMemoryEndpointGroupRepository _groups = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly InMemoryIncidentRepository _incidents = new();
    private readonly InMemoryEndpointPauseRepository _pauses = new();
    private readonly FixedTimeProvider _time = new(new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero));

    private CreateEndpointHandler CreateHandler() =>
        new(
            new CreateEndpointValidator(),
            _endpoints,
            _groups,
            _pauses,
            new FakeCurrentUser(_tenantId),
            _unitOfWork, new FakeDashboardNotifier(),
            _time);

    [Fact]
    public async Task Handle_WithDefaults_AppliesDefaultsAndSavesOnce()
    {
        var handler = CreateHandler();
        var command = new CreateEndpointCommand(
            "  Health Check  ",
            "https://api.exemplo.com/health",
            "GET",
            null,
            null,
            null,
            null,
            null);

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        var dto = result.Value;
        Assert.Equal(_tenantId, _endpoints.AllEndpoints.Single().TenantId);
        Assert.Equal("Health Check", dto.Name);
        Assert.Equal(EndpointHttpMethod.GET, dto.Method);
        Assert.Equal(300, dto.IntervalSeconds);
        Assert.Equal(30, dto.TimeoutSeconds);
        Assert.Equal([200], dto.ExpectedStatusCodes);
        Assert.True(dto.IsActive);
        Assert.Null(dto.Group);
        Assert.Equal(_time.Now, dto.CreatedAt);
        Assert.Equal(_time.Now, dto.UpdatedAt);
        Assert.Equal(1, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Handle_WithCustomValuesAndGroup_PersistsGroupSummary()
    {
        var group = EndpointGroup.Create(_tenantId, "Pagamentos", "APIs de pagamento", _time.Now).Value;
        _groups.Add(group);
        var handler = CreateHandler();
        var command = new CreateEndpointCommand(
            "API de Pagamentos",
            "https://pagamentos.exemplo.com/health",
            "POST",
            60,
            10,
            [204, 200],
            false,
            group.Id);

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        var dto = result.Value;
        Assert.Equal(EndpointHttpMethod.POST, dto.Method);
        Assert.Equal(60, dto.IntervalSeconds);
        Assert.Equal(10, dto.TimeoutSeconds);
        Assert.Equal([200, 204], dto.ExpectedStatusCodes);
        Assert.False(dto.IsActive);
        Assert.NotNull(dto.Group);
        Assert.Equal(group.Id, dto.Group!.Id);
        Assert.Equal("Pagamentos", dto.Group.Name);
        Assert.Equal(1, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Handle_InvalidFields_ReturnsValidationErrorWithoutPersisting()
    {
        var handler = CreateHandler();
        var command = new CreateEndpointCommand(
            " ",
            "ftp://invalida",
            "TRACE",
            30,
            60,
            [99, 99],
            true,
            Guid.Empty);

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("name", result.Error.Errors.Keys);
        Assert.Contains("url", result.Error.Errors.Keys);
        Assert.Contains("method", result.Error.Errors.Keys);
        Assert.Contains("timeoutSeconds", result.Error.Errors.Keys);
        Assert.Contains("expectedStatusCodes", result.Error.Errors.Keys);
        Assert.Contains("groupId", result.Error.Errors.Keys);
        Assert.Empty(_endpoints.AllEndpoints);
        Assert.Equal(0, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Handle_DefaultTimeoutGreaterThanSmallCustomInterval_ReturnsValidationError()
    {
        var handler = CreateHandler();
        var command = new CreateEndpointCommand(
            "API",
            "https://api.exemplo.com",
            "GET",
            20,
            null,
            null,
            null,
            null);

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsFailure);
        Assert.Contains("intervalSeconds", result.Error.Errors.Keys);
    }

    [Fact]
    public async Task Handle_GroupNotFoundOrFromAnotherTenant_ReturnsValidationError()
    {
        var otherTenantGroup = EndpointGroup.Create(Guid.NewGuid(), "Outro", null, _time.Now).Value;
        _groups.Add(otherTenantGroup);
        var handler = CreateHandler();
        var command = new CreateEndpointCommand(
            "API",
            "https://api.exemplo.com",
            "GET",
            null,
            null,
            null,
            null,
            otherTenantGroup.Id);

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("groupId", result.Error.Errors.Keys);
        Assert.Contains("O grupo informado não existe.", result.Error.Errors["groupId"]);
        Assert.Empty(_endpoints.AllEndpoints);
        Assert.Equal(0, _unitOfWork.SaveChangesCalls);
    }
}
