using UptimeX.Domain.Enums;

namespace UptimeX.Domain.Entities;

public sealed class EndpointHealth
{
    private EndpointHealth()
    {
    }

    public Guid EndpointId { get; private set; }

    public Guid TenantId { get; private set; }

    public EndpointHealthState State { get; private set; }

    public int ConsecutiveFailures { get; private set; }

    public DateTimeOffset? LastCheckStartedAtUtc { get; private set; }

    public bool? LastCheckSucceeded { get; private set; }

    public int? LastStatusCode { get; private set; }

    public int? LastResponseTimeMs { get; private set; }

    public string? LastFailureMessage { get; private set; }

    public DateTimeOffset? LastStateChangedAtUtc { get; private set; }

    public DateTimeOffset? LastScheduledStartedAtUtc { get; private set; }

    public DateTimeOffset? FailureStreakStartedAtUtc { get; private set; }

    public DateTimeOffset? LeaseUntilUtc { get; private set; }

    public Guid? LeaseToken { get; private set; }

    public static EndpointHealth Create(Guid endpointId, Guid tenantId) =>
        new()
        {
            EndpointId = endpointId,
            TenantId = tenantId,
            State = EndpointHealthState.Waiting
        };

    public void RecordResult(CheckResult result, int threshold)
    {
        LastCheckStartedAtUtc = result.StartedAtUtc;
        LastCheckSucceeded = result.IsSuccess;
        LastStatusCode = result.StatusCode;
        LastResponseTimeMs = result.ResponseTimeMs;

        EndpointHealthState next;
        if (result.IsSuccess)
        {
            ConsecutiveFailures = 0;
            FailureStreakStartedAtUtc = null;
            LastFailureMessage = null;
            next = EndpointHealthState.Online;
        }
        else
        {
            if (ConsecutiveFailures == 0)
            {
                FailureStreakStartedAtUtc = result.StartedAtUtc;
            }

            ConsecutiveFailures++;
            LastFailureMessage = result.FailureMessage;
            next = ConsecutiveFailures >= threshold ? EndpointHealthState.Offline : State;
        }

        ChangeState(next, result.StartedAtUtc);
    }

    public void Reset(DateTimeOffset now)
    {
        ConsecutiveFailures = 0;
        FailureStreakStartedAtUtc = null;
        LastScheduledStartedAtUtc = null;
        ChangeState(EndpointHealthState.Waiting, now);
    }

    public void ReleaseLease(Guid? token)
    {
        if (token is not null && LeaseToken != token)
        {
            return;
        }

        LeaseUntilUtc = null;
        LeaseToken = null;
    }

    private void ChangeState(EndpointHealthState next, DateTimeOffset at)
    {
        if (State == next)
        {
            return;
        }

        State = next;
        LastStateChangedAtUtc = at;
    }
}
