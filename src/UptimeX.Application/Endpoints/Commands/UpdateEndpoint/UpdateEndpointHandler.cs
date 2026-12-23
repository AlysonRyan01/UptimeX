using UptimeX.Application.Abstractions;
using UptimeX.Application.Common;
using UptimeX.Application.Endpoints.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Enums;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Endpoints.Commands.UpdateEndpoint;

public sealed class UpdateEndpointHandler(
    UpdateEndpointValidator validator,
    IEndpointRepository endpointRepository,
    IEndpointGroupRepository groupRepository,
    IEndpointHealthRepository healthRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    IDashboardNotifier dashboardNotifier,
    TimeProvider timeProvider)
{
    public async Task<Result<EndpointDto>> HandleAsync(
        UpdateEndpointCommand command,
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

        EndpointGroupSummaryDto? groupSummary = null;
        if (command.GroupId.HasValue)
        {
            var group = await groupRepository.GetByIdAsync(
                currentUser.TenantId,
                command.GroupId.Value,
                cancellationToken);

            if (group is null)
            {
                return Result.Failure<EndpointDto>(
                    Error.Validation("groupId", "O grupo informado não existe."));
            }

            groupSummary = new EndpointGroupSummaryDto(group.Id, group.Name);
        }

        var method = Enum.Parse<EndpointHttpMethod>(command.Method!, ignoreCase: false);
        var updateResult = endpoint.Update(
            command.Name,
            command.Url,
            method,
            command.IntervalSeconds,
            command.TimeoutSeconds,
            command.ExpectedStatusCodes,
            command.GroupId,
            timeProvider.GetUtcNow());

        if (updateResult.IsFailure)
        {
            return Result.Failure<EndpointDto>(updateResult.Error);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        dashboardNotifier.Changed(currentUser.TenantId);

        var health = await healthRepository.GetAsync(currentUser.TenantId, endpoint.Id, cancellationToken);
        return Result.Success(EndpointDto.FromEntity(endpoint, groupSummary, health));
    }
}
