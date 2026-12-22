namespace UptimeX.Application.Abstractions;

public interface ICurrentUser
{
    Guid TenantId { get; }

    Guid UserId { get; }

    Guid SessionId { get; }
}
