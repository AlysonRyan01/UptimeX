using UptimeX.Domain.Entities;

namespace UptimeX.Domain.Repositories;

public interface IPasswordResetRepository
{
    void Add(PasswordResetToken token);

    Task<PasswordResetToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PasswordResetToken>> GetPendingForUserAsync(
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);
}
