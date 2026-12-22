namespace UptimeX.Domain.Enums;

/// <summary>Estado de saúde de um endpoint. `Paused` é derivado de `Endpoint.IsActive` e nunca armazenado.</summary>
public enum EndpointHealthState
{
    Waiting,
    Online,
    Offline,
    Paused
}
