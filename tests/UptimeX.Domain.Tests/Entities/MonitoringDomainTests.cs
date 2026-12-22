using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Domain.Tests.Entities;

public sealed class MonitoringDomainTests
{
    private static readonly Guid Tenant = Guid.NewGuid();
    private static readonly Guid EndpointId = Guid.NewGuid();
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    private static Endpoint NewEndpoint(params int[] codes) =>
        Endpoint.Create(Tenant, "api", "https://api.exemplo.com", EndpointHttpMethod.GET, 60, 10, codes, true, null, T0).Value;

    private static CheckResult Ok(int minutes = 0) =>
        CheckResult.Success(Tenant, EndpointId, CheckOrigin.Automatic, T0.AddMinutes(minutes), 120, 200, 110);

    private static CheckResult Fail(int minutes = 0) =>
        CheckResult.Failure(Tenant, EndpointId, CheckOrigin.Automatic, T0.AddMinutes(minutes), 50, CheckFailureCategory.Timeout);

    [Theory]
    [InlineData(200, true)]
    [InlineData(204, true)]
    [InlineData(500, false)]
    [InlineData(302, false)]
    public void Evaluate_SucceedsOnlyForExpectedCodes(int status, bool expected) =>
        Assert.Equal(expected, NewEndpoint(200, 204).Evaluate(status));

    [Fact]
    public void Success_HasStatusAndResponseTime_AndNoFailureInfo()
    {
        var result = Ok();

        Assert.True(result.IsSuccess);
        Assert.Equal(200, result.StatusCode);
        Assert.Equal(110, result.ResponseTimeMs);
        Assert.Null(result.FailureCategory);
        Assert.Null(result.FailureMessage);
    }

    [Fact]
    public void Failure_HasCategoryAndFixedPortugueseMessage_NeverEchoesTarget()
    {
        var result = CheckResult.Failure(Tenant, EndpointId, CheckOrigin.Manual, T0, 10, CheckFailureCategory.BlockedDestination);

        Assert.False(result.IsSuccess);
        Assert.Equal(CheckFailureCategory.BlockedDestination, result.FailureCategory);
        Assert.Equal("destino não permitido", result.FailureMessage);
        Assert.Null(result.StatusCode);
        Assert.Equal(CheckOrigin.Manual, result.Origin);
        Assert.All(
            Enum.GetValues<CheckFailureCategory>(),
            category => Assert.InRange(CheckResult.MessageFor(category, 500).Length, 1, CheckResult.MaxFailureMessageLength));
    }

    [Fact]
    public void UnexpectedStatus_MessageMentionsReceivedCode() =>
        Assert.Contains("503", CheckResult.MessageFor(CheckFailureCategory.UnexpectedStatusCode, 503));

    [Fact]
    public void NewHealth_IsWaitingWithoutFailures()
    {
        var health = EndpointHealth.Create(EndpointId, Tenant);

        Assert.Equal(EndpointHealthState.Waiting, health.State);
        Assert.Equal(0, health.ConsecutiveFailures);
    }

    [Fact]
    public void FirstSuccess_MovesToOnline()
    {
        var health = EndpointHealth.Create(EndpointId, Tenant);

        health.RecordResult(Ok(), 3);

        Assert.Equal(EndpointHealthState.Online, health.State);
        Assert.Equal(T0, health.LastStateChangedAtUtc);
        Assert.True(health.LastCheckSucceeded);
        Assert.Equal(200, health.LastStatusCode);
    }

    [Fact]
    public void Failures_GoOfflineOnlyAtThreshold()
    {
        var health = EndpointHealth.Create(EndpointId, Tenant);
        health.RecordResult(Ok(), 3);

        health.RecordResult(Fail(1), 3);
        health.RecordResult(Fail(2), 3);
        Assert.Equal(EndpointHealthState.Online, health.State);
        Assert.Equal(2, health.ConsecutiveFailures);

        health.RecordResult(Fail(3), 3);
        Assert.Equal(EndpointHealthState.Offline, health.State);
        Assert.Equal(T0.AddMinutes(3), health.LastStateChangedAtUtc);
        Assert.NotNull(health.LastFailureMessage);
    }

    [Fact]
    public void FailuresBeforeAnySuccess_KeepWaitingUntilThreshold()
    {
        var health = EndpointHealth.Create(EndpointId, Tenant);

        health.RecordResult(Fail(), 2);
        Assert.Equal(EndpointHealthState.Waiting, health.State);

        health.RecordResult(Fail(1), 2);
        Assert.Equal(EndpointHealthState.Offline, health.State);
    }

    [Fact]
    public void Offline_RecoversOnFirstSuccess_AndClearsFailures()
    {
        var health = EndpointHealth.Create(EndpointId, Tenant);
        health.RecordResult(Fail(0), 1);
        Assert.Equal(EndpointHealthState.Offline, health.State);

        health.RecordResult(Ok(5), 1);

        Assert.Equal(EndpointHealthState.Online, health.State);
        Assert.Equal(0, health.ConsecutiveFailures);
        Assert.Null(health.LastFailureMessage);
    }

    [Fact]
    public void Success_BreaksTheFailureStreak()
    {
        var health = EndpointHealth.Create(EndpointId, Tenant);
        health.RecordResult(Fail(0), 3);
        health.RecordResult(Fail(1), 3);
        health.RecordResult(Ok(2), 3);
        health.RecordResult(Fail(3), 3);

        Assert.Equal(1, health.ConsecutiveFailures);
        Assert.Equal(EndpointHealthState.Online, health.State);
    }

    [Fact]
    public void Reset_ReturnsToWaiting_ClearsFailuresAndSchedule()
    {
        var health = EndpointHealth.Create(EndpointId, Tenant);
        health.RecordResult(Fail(0), 1);

        health.Reset(T0.AddHours(1));

        Assert.Equal(EndpointHealthState.Waiting, health.State);
        Assert.Equal(0, health.ConsecutiveFailures);
        Assert.Null(health.LastScheduledStartedAtUtc);
        Assert.Equal(T0.AddHours(1), health.LastStateChangedAtUtc);
    }

    [Fact]
    public void ReleaseLease_OnlyForTheHolder()
    {
        var health = EndpointHealth.Create(EndpointId, Tenant);
        health.ReleaseLease(Guid.NewGuid()); // sem trava: nada a fazer
        Assert.Null(health.LeaseToken);
    }
}
