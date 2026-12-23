namespace UptimeX.Domain.Enums;

/// <summary>Situação do incidente. Somente <see cref="Open"/> é "aberto"; as demais são encerramentos.</summary>
public enum IncidentStatus
{
    Open,
    ResolvedAutomatically,
    ResolvedManually,
    ClosedByReactivation,
    ClosedByDeletion
}
