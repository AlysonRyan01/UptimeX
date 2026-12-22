using UptimeX.Domain.Enums;

namespace UptimeX.Application.Abstractions;

public sealed record CheckWork(Guid EndpointId, Guid TenantId, Guid LeaseToken, CheckOrigin Origin);

/// <summary>Fila em processo de verificações a executar pelo pool de workers.</summary>
public interface ICheckQueue
{
    /// <summary>Vagas livres considerando itens enfileirados e em execução.</summary>
    int FreeCapacity { get; }

    bool TryEnqueue(CheckWork work);
}
