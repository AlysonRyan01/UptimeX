using UptimeX.Application.Endpoints.Commands.DeleteEndpoint;
using UptimeX.Application.Endpoints.Queries.GetEndpointById;
using UptimeX.Application.Tests.Fakes;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Application.Tests.Endpoints;

public sealed class DeleteEndpointTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = new(2026, 12, 22, 13, 0, 0, TimeSpan.Zero);
    private readonly Guid _tenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly InMemoryEndpointRepository _endpoints = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly InMemoryIncidentRepository _incidents = new();
    private readonly FixedTimeProvider _time = new(Now);

    private DeleteEndpointHandler CreateHandler() =>
        new(
            _endpoints,
            _incidents,
            new FakeCurrentUser(_tenantId),
            _unitOfWork, new FakeDashboardNotifier(),
            _time);

    [Fact]
    public async Task Handle_ExistingEndpoint_SoftDeletesAndPreservesRecord()
    {
        var endpoint = SeedEndpoint(_tenantId);
        _time.Now = Later;
        var handler = CreateHandler();

        var result = await handler.HandleAsync(new DeleteEndpointCommand(endpoint.Id));

        Assert.True(result.IsSuccess);
        Assert.Equal(1, _unitOfWork.SaveChangesCalls);
        Assert.True(endpoint.IsDeleted);
        Assert.Equal(Later, endpoint.DeletedAtUtc);
        Assert.Equal(Later, endpoint.UpdatedAtUtc);
        Assert.Contains(endpoint, _endpoints.AllEndpoints);

        var getResult = await new GetEndpointByIdHandler(
            _endpoints,
            new InMemoryEndpointHealthRepository(),
            new FakeCurrentUser(_tenantId)).HandleAsync(new GetEndpointByIdQuery(endpoint.Id));
        Assert.True(getResult.IsFailure);
        Assert.Equal(ErrorType.NotFound, getResult.Error.Type);
    }

    [Fact]
    public async Task Handle_MissingEndpoint_ReturnsNotFound()
    {
        var result = await CreateHandler().HandleAsync(new DeleteEndpointCommand(Guid.NewGuid()));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Equal(0, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Handle_OtherTenantEndpoint_ReturnsNotFoundAndDoesNotDelete()
    {
        var endpoint = SeedEndpoint(Guid.NewGuid());

        var result = await CreateHandler().HandleAsync(new DeleteEndpointCommand(endpoint.Id));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.False(endpoint.IsDeleted);
        Assert.Equal(0, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Handle_AlreadyDeletedEndpoint_ReturnsNotFound()
    {
        var endpoint = SeedEndpoint(_tenantId);
        endpoint.SoftDelete(Later);

        var result = await CreateHandler().HandleAsync(new DeleteEndpointCommand(endpoint.Id));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Equal(0, _unitOfWork.SaveChangesCalls);
    }

    private Endpoint SeedEndpoint(Guid tenantId)
    {
        var endpoint = Endpoint.Create(
            tenantId,
            "Health Check",
            "https://api.exemplo.com/health",
            EndpointHttpMethod.GET,
            300,
            30,
            [200],
            true,
            null,
            Now).Value;
        _endpoints.Add(endpoint);
        return endpoint;
    }
}
