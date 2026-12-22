namespace UptimeX.Domain.Entities;

public sealed class RefreshToken
{
    private RefreshToken()
    {
    }

    public Guid Id { get; private set; }

    public Guid SessionId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset ExpiresAtUtc { get; private set; }

    public DateTimeOffset? UsedAtUtc { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    internal void MarkUsed(DateTimeOffset now) => UsedAtUtc = now;

    internal static RefreshToken Issue(Guid sessionId, string tokenHash, DateTimeOffset now, TimeSpan lifetime) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            SessionId = sessionId,
            TokenHash = tokenHash,
            ExpiresAtUtc = now + lifetime,
            CreatedAtUtc = now
        };
}
