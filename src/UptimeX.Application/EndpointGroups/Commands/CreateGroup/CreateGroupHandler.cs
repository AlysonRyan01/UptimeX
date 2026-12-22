using UptimeX.Application.Abstractions;
using UptimeX.Application.Common;
using UptimeX.Application.EndpointGroups.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.EndpointGroups.Commands.CreateGroup;

public sealed class CreateGroupHandler(
    CreateGroupValidator validator,
    IEndpointGroupRepository groupRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<GroupDto>> HandleAsync(
        CreateGroupCommand command,
        CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (validation.TryGetError(out var validationError))
        {
            return Result.Failure<GroupDto>(validationError);
        }

        var normalizedName = command.Name!.Trim().ToUpperInvariant();
        if (await groupRepository.NameExistsAsync(
                currentUser.TenantId,
                normalizedName,
                excludeId: null,
                cancellationToken))
        {
            return Result.Failure<GroupDto>(
                Error.Conflict("group_name_conflict", "Já existe um grupo com este nome."));
        }

        var groupResult = EndpointGroup.Create(
            currentUser.TenantId,
            command.Name,
            command.Description,
            timeProvider.GetUtcNow());

        if (groupResult.IsFailure)
        {
            return Result.Failure<GroupDto>(groupResult.Error);
        }

        groupRepository.Add(groupResult.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var group = groupResult.Value;
        return Result.Success(
            new GroupDto(
                group.Id,
                group.Name,
                group.Description,
                0,
                group.CreatedAtUtc,
                group.UpdatedAtUtc));
    }
}
