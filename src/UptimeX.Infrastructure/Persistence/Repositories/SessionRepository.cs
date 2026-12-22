using Microsoft.EntityFrameworkCore;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;

namespace UptimeX.Infrastructure.Persistence.Repositories;

public sealed class SessionRepository(AppDbContext dbContext) : ISessionRepository
{
    public void Add(Session session) => dbContext.Sessions.Add(session);

    public Task<RefreshToken?> GetRefreshTokenByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default) =>
        dbContext.RefreshTokens.FirstOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken);

    public Task<Session?> GetSessionAsync(Guid sessionId, CancellationToken cancellationToken = default) =>
        dbContext.Sessions.FirstOrDefaultAsync(session => session.Id == sessionId, cancellationToken);

    public async Task RevokeAllForUserAsync(
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var sessions = await dbContext.Sessions
            .Where(session => session.UserId == userId && session.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var session in sessions)
        {
            session.Revoke(now);
        }
    }

    public Task<bool> IsActiveAsync(
        Guid sessionId,
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default) =>
        (from session in dbContext.Sessions.AsNoTracking()
         join user in dbContext.Users.AsNoTracking() on session.UserId equals user.Id
         where session.Id == sessionId
               && session.UserId == userId
               && session.RevokedAtUtc == null
               && session.ExpiresAtUtc > now
               && user.IsActive
         select session.Id).AnyAsync(cancellationToken);
}
