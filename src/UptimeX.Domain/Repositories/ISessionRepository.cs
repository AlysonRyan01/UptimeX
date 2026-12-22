using UptimeX.Domain.Entities;

namespace UptimeX.Domain.Repositories;

public interface ISessionRepository
{
    void Add(Session session);

    Task<RefreshToken?> GetRefreshTokenByHashAsync(string tokenHash, CancellationToken cancellationToken = default);

    Task<Session?> GetSessionAsync(Guid sessionId, CancellationToken cancellationToken = default);

    Task RevokeAllForUserAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken = default);

    Task<bool> IsActiveAsync(
        Guid sessionId,
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);
}
