using Microsoft.EntityFrameworkCore;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;

namespace UptimeX.Infrastructure.Persistence.Repositories;

public sealed class PasswordResetRepository(AppDbContext dbContext) : IPasswordResetRepository
{
    public void Add(PasswordResetToken token) => dbContext.PasswordResetTokens.Add(token);

    public Task<PasswordResetToken?> GetByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default) =>
        dbContext.PasswordResetTokens.FirstOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken);

    public async Task<IReadOnlyList<PasswordResetToken>> GetPendingForUserAsync(
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default) =>
        await dbContext.PasswordResetTokens
            .Where(token => token.UserId == userId
                            && token.ConsumedAtUtc == null
                            && token.InvalidatedAtUtc == null
                            && token.ExpiresAtUtc > now)
            .ToListAsync(cancellationToken);
}
