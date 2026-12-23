using UptimeX.Application.Abstractions;
using UptimeX.Application.Common;
using UptimeX.Application.Endpoints.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Endpoints.Commands.CreateEndpoint;

public sealed class CreateEndpointHandler(
    CreateEndpointValidator validator,
    IEndpointRepository endpointRepository,
    IEndpointGroupRepository groupRepository,
    IEndpointPauseRepository pauseRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    IDashboardNotifier dashboardNotifier,
    TimeProvider timeProvider)
{
    public async Task<Result<EndpointDto>> HandleAsync(
        CreateEndpointCommand command,
        CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (validation.TryGetError(out var validationError))
        {
            return Result.Failure<EndpointDto>(validationError);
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
        var endpointResult = Endpoint.Create(
            currentUser.TenantId,
            command.Name,
            command.Url,
            method,
            command.IntervalSeconds,
            command.TimeoutSeconds,
            command.ExpectedStatusCodes,
            command.IsActive,
            command.GroupId,
            timeProvider.GetUtcNow());

        if (endpointResult.IsFailure)
        {
            return Result.Failure<EndpointDto>(endpointResult.Error);
        }

        endpointRepository.Add(endpointResult.Value);
        if (!endpointResult.Value.IsActive)
        {
            pauseRepository.Add(
                EndpointPause.Start(currentUser.TenantId, endpointResult.Value.Id, endpointResult.Value.CreatedAtUtc));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        dashboardNotifier.Changed(currentUser.TenantId);

        return Result.Success(EndpointDto.FromEntity(endpointResult.Value, groupSummary));
    }
}
