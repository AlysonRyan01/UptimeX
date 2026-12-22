using UptimeX.Domain.Entities;

namespace UptimeX.Domain.Repositories;

public interface IUserRepository
{
    Task<User?> GetByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);

    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken = default);

    Task<Organization?> GetOrganizationAsync(Guid id, CancellationToken cancellationToken = default);

    void Add(User user);

    void Add(Organization organization);
}
