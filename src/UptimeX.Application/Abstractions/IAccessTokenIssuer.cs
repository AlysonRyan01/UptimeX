namespace UptimeX.Application.Abstractions;

public sealed record AccessToken(string Value, int ExpiresInSeconds);

public interface IAccessTokenIssuer
{
    AccessToken Issue(Guid userId, Guid organizationId, Guid sessionId, DateTimeOffset now);
}
