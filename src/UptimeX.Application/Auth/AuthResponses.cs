using UptimeX.Application.Abstractions;
using UptimeX.Application.Auth.Dtos;
using UptimeX.Domain.Entities;

namespace UptimeX.Application.Auth;

internal static class AuthResponses
{
    public static readonly Domain.Common.Error InvalidCredentials = Domain.Common.Error.Unauthorized(
        "invalid_credentials",
        "E-mail ou senha incorretos, ou muitas tentativas. Verifique os dados ou tente novamente em alguns minutos.");

    public static UserDto ToUserDto(User user, Organization organization) =>
        new(
            user.Id,
            user.Name,
            user.Email,
            user.WhatsAppNumber,
            new OrganizationSummaryDto(organization.Id, organization.Name));

    public static AuthSession Build(
        User user,
        Organization organization,
        Session session,
        string refreshToken,
        IAccessTokenIssuer issuer,
        DateTimeOffset now)
    {
        var access = issuer.Issue(user.Id, organization.Id, session.Id, now);
        return new AuthSession(
            new AuthResultDto(access.Value, access.ExpiresInSeconds, ToUserDto(user, organization)),
            refreshToken,
            session.ExpiresAtUtc);
    }
}
