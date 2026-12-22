using UptimeX.Application.Abstractions;
using UptimeX.Application.Auth.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Auth.Queries.GetMe;

public sealed class GetMeHandler(IUserRepository users, ICurrentUser currentUser)
{
    public async Task<Result<UserDto>> HandleAsync(
        GetMeQuery query,
        CancellationToken cancellationToken = default)
    {
        var user = await users.GetByIdAsync(currentUser.UserId, cancellationToken);
        if (user is null || user.OrganizationId != currentUser.TenantId)
        {
            return Result.Failure<UserDto>(Error.NotFound());
        }

        var organization = await users.GetOrganizationAsync(user.OrganizationId, cancellationToken);
        return organization is null
            ? Result.Failure<UserDto>(Error.NotFound())
            : Result.Success(AuthResponses.ToUserDto(user, organization));
    }
}
