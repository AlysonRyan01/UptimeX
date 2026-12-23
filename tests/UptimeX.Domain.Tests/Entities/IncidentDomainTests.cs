using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Domain.Tests.Entities;

public sealed class IncidentDomainTests
{
    private static readonly Guid Tenant = Guid.NewGuid();
    private static readonly Guid EndpointId = Guid.NewGuid();
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    private static CheckResult Ok(int minutes = 0) =>
        CheckResult.Success(Tenant, EndpointId, CheckOrigin.Automatic, T0.AddMinutes(minutes), 120, 200, 110);

    private static CheckResult Fail(int minutes = 0) =>
        CheckResult.Failure(Tenant, EndpointId, CheckOrigin.Automatic, T0.AddMinutes(minutes), 50, CheckFailureCategory.Timeout);

    [Fact]
    public void Open_StartsOpenWithStartAndReason_AndNoEnd()
    {
        var incident = Incident.Open(Tenant, EndpointId, T0, "o destino não respondeu", T0.AddMinutes(2));

        Assert.NotEqual(Guid.Empty, incident.Id);
        Assert.Equal(Tenant, incident.TenantId);
        Assert.Equal(EndpointId, incident.EndpointId);
        Assert.Equal(IncidentStatus.Open, incident.Status);
        Assert.True(incident.IsOpen);
        Assert.Equal(T0, incident.StartedAtUtc);
        Assert.Null(incident.EndedAtUtc);
        Assert.Equal("o destino não respondeu", incident.FailureMessage);
        Assert.Null(incident.Description);
        Assert.Null(incident.ResolvedByUserId);
    }

    [Fact]
    public void Open_TruncatesLongFailureMessage()
    {
        var incident = Incident.Open(Tenant, EndpointId, T0, new string('x', 500), T0);

        Assert.Equal(Incident.MaxFailureMessageLength, incident.FailureMessage!.Length);
    }

    [Fact]
    public void ResolveAutomatically_ClosesWithEndAndStatus()
    {
        var incident = Incident.Open(Tenant, EndpointId, T0, null, T0);

        var result = incident.ResolveAutomatically(T0.AddMinutes(10));

        Assert.True(result.IsSuccess);
        Assert.Equal(IncidentStatus.ResolvedAutomatically, incident.Status);
        Assert.False(incident.IsOpen);
        Assert.Equal(T0.AddMinutes(10), incident.EndedAtUtc);
    }

    [Fact]
    public void ResolveAutomatically_OnClosedIncident_FailsWithoutChangingState()
    {
        var incident = Incident.Open(Tenant, EndpointId, T0, null, T0);
        incident.ResolveAutomatically(T0.AddMinutes(10));

        var again = incident.ResolveAutomatically(T0.AddMinutes(20));

        Assert.True(again.IsFailure);
        Assert.Equal("incident_already_closed", again.Error.Code);
        Assert.Equal(T0.AddMinutes(10), incident.EndedAtUtc);
        Assert.Equal(IncidentStatus.ResolvedAutomatically, incident.Status);
    }

    [Fact]
    public void FailureStreak_StartsAtFirstFailure_AndIsKeptOnLaterFailures()
    {
        var health = EndpointHealth.Create(EndpointId, Tenant);

        health.RecordResult(Fail(0), 3);
        health.RecordResult(Fail(1), 3);
        health.RecordResult(Fail(2), 3);

        Assert.Equal(T0, health.FailureStreakStartedAtUtc);
        Assert.Equal(EndpointHealthState.Offline, health.State);
    }

    [Fact]
    public void FailureStreak_IsClearedOnSuccess_AndRestartsOnNextFailure()
    {
        var health = EndpointHealth.Create(EndpointId, Tenant);
        health.RecordResult(Fail(0), 3);
        health.RecordResult(Ok(1), 3);

        Assert.Null(health.FailureStreakStartedAtUtc);

        health.RecordResult(Fail(5), 3);

        Assert.Equal(T0.AddMinutes(5), health.FailureStreakStartedAtUtc);
    }

    [Fact]
    public void FailureStreak_IsClearedOnReset()
    {
        var health = EndpointHealth.Create(EndpointId, Tenant);
        health.RecordResult(Fail(0), 1);

        health.Reset(T0.AddMinutes(3));

        Assert.Null(health.FailureStreakStartedAtUtc);
        Assert.Equal(0, health.ConsecutiveFailures);
    }
}

public sealed class IncidentClosingDomainTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);
    private static Incident NewIncident() => Incident.Open(Guid.NewGuid(), Guid.NewGuid(), Start, "falha", Start);

    [Fact]
    public void CloseByReactivation_AndDeletion_SetStatusAndEnd_AndFailWhenClosed()
    {
        var reactivated = NewIncident();
        var deleted = NewIncident();

        Assert.True(reactivated.CloseByReactivation(Start.AddHours(1)).IsSuccess);
        Assert.True(deleted.CloseByDeletion(Start.AddHours(2)).IsSuccess);

        Assert.Equal(IncidentStatus.ClosedByReactivation, reactivated.Status);
        Assert.Equal(Start.AddHours(1), reactivated.EndedAtUtc);
        Assert.Equal(IncidentStatus.ClosedByDeletion, deleted.Status);
        Assert.Equal(Incident.AlreadyClosed, reactivated.CloseByDeletion(Start.AddHours(3)).Error);
        Assert.Equal(Incident.AlreadyClosed, deleted.CloseByReactivation(Start.AddHours(3)).Error);
    }

    [Fact]
    public void ResolveManually_RequiresDescription_RecordsUser_AndCannotRepeat()
    {
        var incident = NewIncident();
        var user = Guid.NewGuid();

        Assert.Equal(ErrorType.Validation, incident.ResolveManually("  ", user, Start.AddHours(1)).Error.Type);
        Assert.Equal(ErrorType.Validation, incident.ResolveManually(new string('a', 1001), user, Start.AddHours(1)).Error.Type);
        Assert.True(incident.IsOpen);

        Assert.True(incident.ResolveManually("  causa: deploy  ", user, Start.AddHours(1)).IsSuccess);
        Assert.Equal(IncidentStatus.ResolvedManually, incident.Status);
        Assert.Equal("causa: deploy", incident.Description);
        Assert.Equal(user, incident.ResolvedByUserId);
        Assert.Equal(Incident.AlreadyClosed, incident.ResolveManually("outra", user, Start.AddHours(2)).Error);
        Assert.Equal("causa: deploy", incident.Description);
    }

    [Fact]
    public void UpdateDescription_WorksOnOpenAndClosed_AndValidates()
    {
        var incident = NewIncident();

        Assert.True(incident.UpdateDescription("aberto").IsSuccess);
        incident.ResolveAutomatically(Start.AddHours(1));
        Assert.True(incident.UpdateDescription("fechado").IsSuccess);
        Assert.Equal("fechado", incident.Description);
        Assert.True(incident.UpdateDescription(null).IsFailure);
        Assert.True(incident.UpdateDescription(new string('a', 1000)).IsSuccess);
    }

    [Fact]
    public void EndpointPause_StartsOpen_EndsOnce_NotBeforeStart()
    {
        var pause = EndpointPause.Start(Guid.NewGuid(), Guid.NewGuid(), Start);

        Assert.True(pause.IsOpen);
        Assert.True(pause.End(Start.AddMinutes(-5)).IsSuccess);
        Assert.Equal(Start, pause.EndedAtUtc);
        Assert.True(pause.End(Start.AddHours(1)).IsFailure);
    }
}
