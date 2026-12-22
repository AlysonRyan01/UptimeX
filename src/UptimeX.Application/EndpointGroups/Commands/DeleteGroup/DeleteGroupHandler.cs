using UptimeX.Application.Abstractions;
using UptimeX.Domain.Common;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.EndpointGroups.Commands.DeleteGroup;

public sealed class DeleteGroupHandler(
    IEndpointGroupRepository groupRepository,
    IEndpointRepository endpointRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result> HandleAsync(
        DeleteGroupCommand command,
        CancellationToken cancellationToken = default)
    {
        var group = await groupRepository.GetByIdAsync(
            currentUser.TenantId,
            command.Id,
            cancellationToken);

        if (group is null)
        {
            return Result.Failure(Error.NotFound());
        }

        var endpoints = await endpointRepository.GetByGroupAsync(
            currentUser.TenantId,
            group.Id,
            cancellationToken);

        var now = timeProvider.GetUtcNow();
        foreach (var endpoint in endpoints)
        {
            var clearResult = endpoint.ClearGroup(now);
            if (clearResult.IsFailure)
            {
                return clearResult;
            }
        }

        groupRepository.Remove(group);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
