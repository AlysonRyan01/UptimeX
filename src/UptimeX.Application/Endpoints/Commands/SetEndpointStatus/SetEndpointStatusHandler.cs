using UptimeX.Application.Abstractions;
using UptimeX.Application.Common;
using UptimeX.Application.Endpoints.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Endpoints.Commands.SetEndpointStatus;

public sealed class SetEndpointStatusHandler(
    SetEndpointStatusValidator validator,
    IEndpointRepository endpointRepository,
    IEndpointHealthRepository healthRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<EndpointDto>> HandleAsync(
        SetEndpointStatusCommand command,
        CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (validation.TryGetError(out var validationError))
        {
            return Result.Failure<EndpointDto>(validationError);
        }

        var endpoint = await endpointRepository.GetByIdAsync(
            currentUser.TenantId,
            command.Id,
            cancellationToken);

        if (endpoint is null)
        {
            return Result.Failure<EndpointDto>(Error.NotFound());
        }

        var wasActive = endpoint.IsActive;
        var now = timeProvider.GetUtcNow();
        var result = endpoint.SetActive(command.IsActive!.Value, now);
        if (result.IsFailure)
        {
            return Result.Failure<EndpointDto>(result.Error);
        }

        var health = await healthRepository.GetAsync(currentUser.TenantId, endpoint.Id, cancellationToken);
        if (!wasActive && endpoint.IsActive)
        {
            health?.Reset(now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(EndpointDto.FromEntity(endpoint, health));
    }
}
