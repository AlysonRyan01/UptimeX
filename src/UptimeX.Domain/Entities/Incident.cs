using UptimeX.Domain.Common;
using UptimeX.Domain.Enums;

namespace UptimeX.Domain.Entities;

/// <summary>Período de indisponibilidade de um endpoint.</summary>
public sealed class Incident
{
    public const int MaxDescriptionLength = 1000;
    public const int MaxFailureMessageLength = 200;

    private Incident()
    {
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid EndpointId { get; private set; }

    public IncidentStatus Status { get; private set; }

    public DateTimeOffset StartedAtUtc { get; private set; }

    public DateTimeOffset? EndedAtUtc { get; private set; }

    public string? FailureMessage { get; private set; }

    public string? Description { get; private set; }

    public Guid? ResolvedByUserId { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public bool IsOpen => Status == IncidentStatus.Open;

    /// <summary>Erro devolvido quando o incidente já está encerrado (inclusive por corrida).</summary>
    public static Error AlreadyClosed { get; } =
        Error.Conflict("incident_already_closed", "O incidente já está encerrado.");

    /// <summary>Abre um incidente; `startedAt` é a primeira falha da sequência que levou ao Offline.</summary>
    public static Incident Open(
        Guid tenantId,
        Guid endpointId,
        DateTimeOffset startedAt,
        string? failureMessage,
        DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenantId,
            EndpointId = endpointId,
            Status = IncidentStatus.Open,
            StartedAtUtc = startedAt,
            FailureMessage = Truncate(failureMessage),
            CreatedAtUtc = now
        };

    /// <summary>Recuperação: o endpoint voltou a Online.</summary>
    public Result ResolveAutomatically(DateTimeOffset now) => Close(IncidentStatus.ResolvedAutomatically, now);

    /// <summary>Reativação do endpoint encerra o incidente que ficou aberto durante a pausa.</summary>
    public Result CloseByReactivation(DateTimeOffset now) => Close(IncidentStatus.ClosedByReactivation, now);

    /// <summary>Exclusão do endpoint encerra o incidente aberto.</summary>
    public Result CloseByDeletion(DateTimeOffset now) => Close(IncidentStatus.ClosedByDeletion, now);

    /// <summary>Resolução manual: exige descrição (1–1000 caracteres) e registra quem resolveu.</summary>
    public Result ResolveManually(string? description, Guid userId, DateTimeOffset now)
    {
        var validation = ValidateDescription(description);
        if (validation.IsFailure)
        {
            return validation;
        }

        var closed = Close(IncidentStatus.ResolvedManually, now);
        if (closed.IsFailure)
        {
            return closed;
        }

        Description = description!.Trim();
        ResolvedByUserId = userId;
        return Result.Success();
    }

    /// <summary>Edita a descrição de qualquer incidente (aberto ou encerrado).</summary>
    public Result UpdateDescription(string? description)
    {
        var validation = ValidateDescription(description);
        if (validation.IsFailure)
        {
            return validation;
        }

        Description = description!.Trim();
        return Result.Success();
    }

    public static Result ValidateDescription(string? description)
    {
        var trimmed = description?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return Result.Failure(Error.Validation("description", "A descrição é obrigatória."));
        }

        return trimmed.Length > MaxDescriptionLength
            ? Result.Failure(Error.Validation("description", $"A descrição deve ter no máximo {MaxDescriptionLength} caracteres."))
            : Result.Success();
    }

    private Result Close(IncidentStatus status, DateTimeOffset now)
    {
        if (!IsOpen)
        {
            return Result.Failure(AlreadyClosed);
        }

        Status = status;
        EndedAtUtc = now < StartedAtUtc ? StartedAtUtc : now;
        return Result.Success();
    }

    private static string? Truncate(string? message) =>
        message is { Length: > MaxFailureMessageLength } ? message[..MaxFailureMessageLength] : message;
}
