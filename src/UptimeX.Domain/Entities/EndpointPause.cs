using UptimeX.Domain.Common;

namespace UptimeX.Domain.Entities;

/// <summary>Período em que um endpoint ficou desativado; serve para descontar o tempo pausado da disponibilidade.</summary>
public sealed class EndpointPause
{
    private EndpointPause()
    {
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid EndpointId { get; private set; }

    public DateTimeOffset StartedAtUtc { get; private set; }

    public DateTimeOffset? EndedAtUtc { get; private set; }

    public bool IsOpen => EndedAtUtc is null;

    public static EndpointPause Start(Guid tenantId, Guid endpointId, DateTimeOffset startedAt) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenantId,
            EndpointId = endpointId,
            StartedAtUtc = startedAt
        };

    public Result End(DateTimeOffset now)
    {
        if (!IsOpen)
        {
            return Result.Failure(Error.Conflict("pause_already_ended", "A pausa já foi encerrada."));
        }

        EndedAtUtc = now < StartedAtUtc ? StartedAtUtc : now;
        return Result.Success();
    }
}
