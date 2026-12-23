using UptimeX.Domain.Enums;

namespace UptimeX.Application.Abstractions;

public sealed record ProbeOutcome(
    int? StatusCode,
    int? ResponseTimeMs,
    int DurationMs,
    CheckFailureCategory? Failure);

public interface IEndpointProbe
{
    Task<ProbeOutcome> ProbeAsync(
        string url,
        EndpointHttpMethod method,
        TimeSpan timeout,
        CancellationToken cancellationToken = default);
}
