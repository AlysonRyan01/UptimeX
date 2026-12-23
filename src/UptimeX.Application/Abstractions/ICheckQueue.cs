using UptimeX.Domain.Enums;

namespace UptimeX.Application.Abstractions;

public sealed record CheckWork(Guid EndpointId, Guid TenantId, Guid LeaseToken, CheckOrigin Origin);

public interface ICheckQueue
{
    int FreeCapacity { get; }

    bool TryEnqueue(CheckWork work);
}
