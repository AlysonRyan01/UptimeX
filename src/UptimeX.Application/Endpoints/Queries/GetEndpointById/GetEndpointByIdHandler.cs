using UptimeX.Application.Abstractions;
using UptimeX.Application.Endpoints.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Endpoints.Queries.GetEndpointById;

public sealed class GetEndpointByIdHandler(
    IEndpointRepository endpointRepository,
    ICurrentUser currentUser)
{
    public async Task<Result<EndpointDto>> HandleAsync(
        GetEndpointByIdQuery query,
        CancellationToken cancellationToken = default)
    {
        var endpoint = await endpointRepository.GetByIdAsync(
            currentUser.TenantId,
            query.Id,
            cancellationToken);

        if (endpoint is null)
        {
            return Result.Failure<EndpointDto>(Error.NotFound());
        }

        return Result.Success(EndpointDto.FromEntity(endpoint));
    }
}
