using Microsoft.Extensions.Logging;
using UptimeX.Application.Abstractions;
using UptimeX.Domain.Common;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Endpoints.Commands.DeleteEndpoint;

public sealed class DeleteEndpointHandler(
    IEndpointRepository endpointRepository,
    IIncidentRepository incidentRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    IDashboardNotifier dashboardNotifier,
    TimeProvider timeProvider,
    ILogger<DeleteEndpointHandler>? logger = null)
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

        var now = timeProvider.GetUtcNow();
        var result = endpoint.SoftDelete(now);
        if (result.IsFailure)
        {
            return result;
        }

        var incident = await incidentRepository.GetOpenByEndpointAsync(
            currentUser.TenantId,
            endpoint.Id,
            cancellationToken);
        var closed = incident is not null && incident.CloseByDeletion(now).IsSuccess;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        dashboardNotifier.Changed(currentUser.TenantId);

        if (closed)
        {
            logger?.LogInformation(
                "IncidentClosed incident {IncidentId} endpoint {EndpointId} status {Status}",
                incident!.Id,
                endpoint.Id,
                incident.Status);
        }

        return Result.Success();
    }
}
