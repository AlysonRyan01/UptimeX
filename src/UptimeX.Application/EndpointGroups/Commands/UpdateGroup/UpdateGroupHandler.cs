using UptimeX.Application.Abstractions;
using UptimeX.Application.Common;
using UptimeX.Application.EndpointGroups.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.EndpointGroups.Commands.UpdateGroup;

public sealed class UpdateGroupHandler(
    UpdateGroupValidator validator,
    IEndpointGroupRepository groupRepository,
    IEndpointRepository endpointRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<GroupDto>> HandleAsync(
        UpdateGroupCommand command,
        CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (validation.TryGetError(out var validationError))
        {
            return Result.Failure<GroupDto>(validationError);
        }

        var group = await groupRepository.GetByIdAsync(
            currentUser.TenantId,
            command.Id,
            cancellationToken);

        if (group is null)
        {
            return Result.Failure<GroupDto>(Error.NotFound());
        }

        var normalizedName = command.Name!.Trim().ToUpperInvariant();
        if (await groupRepository.NameExistsAsync(
                currentUser.TenantId,
                normalizedName,
                excludeId: group.Id,
                cancellationToken))
        {
            return Result.Failure<GroupDto>(
                Error.Conflict("group_name_conflict", "Já existe um grupo com este nome."));
        }

        var updateResult = group.Update(command.Name, command.Description, timeProvider.GetUtcNow());
        if (updateResult.IsFailure)
        {
            return Result.Failure<GroupDto>(updateResult.Error);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var counts = await endpointRepository.CountByGroupIdsAsync(
            currentUser.TenantId,
            [group.Id],
            cancellationToken);

        return Result.Success(
            new GroupDto(
                group.Id,
                group.Name,
                group.Description,
                counts.GetValueOrDefault(group.Id),
                group.CreatedAtUtc,
                group.UpdatedAtUtc));
    }
}
