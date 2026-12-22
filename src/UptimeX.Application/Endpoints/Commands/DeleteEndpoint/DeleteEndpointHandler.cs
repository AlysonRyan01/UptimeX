using UptimeX.Application.Abstractions;
using UptimeX.Domain.Common;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Endpoints.Commands.DeleteEndpoint;

public sealed class DeleteEndpointHandler(
    IEndpointRepository endpointRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result> HandleAsync(
        DeleteEndpointCommand command,
        CancellationToken cancellationToken = default)
    {
        var endpoint = await endpointRepository.GetByIdAsync(
            currentUser.TenantId,
            command.Id,
            cancellationToken);

        if (endpoint is null)
        {
            return Result.Failure(Error.NotFound());
        }

        var result = endpoint.SoftDelete(timeProvider.GetUtcNow());
        if (result.IsFailure)
        {
            return result;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
