using Microsoft.Extensions.Options;
using UptimeX.Application.Abstractions;
using UptimeX.Application.Auth;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Tests.Fakes;

public sealed class FakePasswordHasher : IPasswordHasher
{
    public int HashCalls { get; private set; }

    public int VerifyCalls { get; private set; }

    public string Hash(string password)
    {
        HashCalls++;
        return "hash:" + password;
    }

    public PasswordVerification Verify(string passwordHash, string password)
    {
        VerifyCalls++;
        if (passwordHash == "hash:" + password)
        {
            return PasswordVerification.Success;
        }

        // Hash "legado" que precisa ser regravado com os parâmetros atuais.
        return passwordHash == "old:" + password
            ? PasswordVerification.SuccessRehashNeeded
            : PasswordVerification.Failed;
    }
}

public sealed class FakeAccessTokenIssuer : IAccessTokenIssuer
{
    public AccessToken Issue(Guid userId, Guid organizationId, Guid sessionId, DateTimeOffset now) =>
        new($"access|{userId}|{organizationId}|{sessionId}", 900);
}

public sealed class InMemoryUserRepository : IUserRepository
{
    public List<User> Users { get; } = [];

    public List<Organization> Organizations { get; } = [];

    public Task<User?> GetByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default) =>
        Task.FromResult(Users.FirstOrDefault(user => user.NormalizedEmail == normalizedEmail));

    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Users.FirstOrDefault(user => user.Id == id));

    public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken = default) =>
        Task.FromResult(Users.Any(user => user.NormalizedEmail == normalizedEmail));

    public Task<Organization?> GetOrganizationAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Organizations.FirstOrDefault(organization => organization.Id == id));

    public void Add(User user) => Users.Add(user);

    public void Add(Organization organization) => Organizations.Add(organization);
}

public sealed class InMemorySessionRepository : ISessionRepository
{
    public List<Session> Sessions { get; } = [];

    public void Add(Session session) => Sessions.Add(session);

    public Task<RefreshToken?> GetRefreshTokenByHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
        Task.FromResult(
            Sessions.SelectMany(session => session.RefreshTokens).FirstOrDefault(token => token.TokenHash == tokenHash));

    public Task<Session?> GetSessionAsync(Guid sessionId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Sessions.FirstOrDefault(session => session.Id == sessionId));

    public Task RevokeAllForUserAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        foreach (var session in Sessions.Where(session => session.UserId == userId))
        {
            session.Revoke(now);
        }

        return Task.CompletedTask;
    }

    public Task<bool> IsActiveAsync(Guid sessionId, Guid userId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        Task.FromResult(Sessions.Any(session =>
            session.Id == sessionId && session.UserId == userId && session.RevokedAtUtc is null && session.ExpiresAtUtc > now));
}

public sealed class InMemoryPasswordResetRepository : IPasswordResetRepository
{
    public List<PasswordResetToken> Tokens { get; } = [];

    public void Add(PasswordResetToken token) => Tokens.Add(token);

    public Task<PasswordResetToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
        Task.FromResult(Tokens.FirstOrDefault(token => token.TokenHash == tokenHash));

    public Task<IReadOnlyList<PasswordResetToken>> GetPendingForUserAsync(
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PasswordResetToken>>(
            Tokens.Where(token => token.UserId == userId
                                  && token.ConsumedAtUtc is null
                                  && token.InvalidatedAtUtc is null
                                  && token.ExpiresAtUtc > now).ToList());
}

public sealed class CapturingNotifier : IPasswordResetNotifier
{
    public List<(string WhatsAppNumber, string ResetLink)> Sent { get; } = [];

    public void Enqueue(string whatsAppNumber, string resetLink) => Sent.Add((whatsAppNumber, resetLink));
}

public static class TestAuthOptions
{
    public static IOptions<AuthOptions> Default() => Options.Create(new AuthOptions
    {
        FrontendBaseUrl = "http://frontend.test"
    });
}
