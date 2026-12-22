using UptimeX.Domain.Enums;

namespace UptimeX.Application.Abstractions;

/// <summary>Resultado bruto de uma requisição de monitoramento. Nunca carrega corpo nem cabeçalhos.</summary>
public sealed record ProbeOutcome(
    int? StatusCode,
    int? ResponseTimeMs,
    int DurationMs,
    CheckFailureCategory? Failure);

/// <summary>Fronteira de HTTP externo: executa a requisição de verificação com proteção contra destinos internos.</summary>
public interface IEndpointProbe
{
    Task<ProbeOutcome> ProbeAsync(
        string url,
        EndpointHttpMethod method,
        TimeSpan timeout,
        CancellationToken cancellationToken = default);
}
