namespace UptimeX.Domain.Entities;

/// <summary>Endpoint cujos avisos um usuário silenciou.</summary>
public sealed class MutedEndpoint
{
    private MutedEndpoint()
    {
    }

    public Guid UserId { get; private set; }

    public Guid EndpointId { get; private set; }

    public Guid TenantId { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static MutedEndpoint Create(Guid tenantId, Guid userId, Guid endpointId, DateTimeOffset now) =>
        new()
        {
            UserId = userId,
            EndpointId = endpointId,
            TenantId = tenantId,
            CreatedAtUtc = now
        };
}
