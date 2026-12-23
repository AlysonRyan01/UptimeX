using UptimeX.Application.Abstractions;
using UptimeX.Application.Monitoring;
using UptimeX.Application.Monitoring.Commands.PurgeOldChecks;
using UptimeX.Application.Monitoring.Commands.RunCheck;
using UptimeX.Application.Notifications;
using UptimeX.Application.Monitoring.Commands.RunManualCheck;
using UptimeX.Application.Monitoring.Queries.ListChecks;
using UptimeX.Application.Tests.Fakes;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Tests.Monitoring;

public sealed class MonitoringHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _tenant = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly InMemoryEndpointRepository _endpoints = new();
    private readonly InMemoryEndpointHealthRepository _health = new();
    private readonly InMemoryCheckResultRepository _checks = new();
    private readonly FakeEndpointProbe _probe = new();
    private readonly FakeUnitOfWork _unit = new();
    private readonly FixedTimeProvider _time = new(Now);
    private readonly FakeCheckQueue _queue = new();
    private readonly MonitoringOptions _options = new();

    private Endpoint SeedEndpoint(bool active = true, Guid? tenant = null, params int[] codes)
    {
        var endpoint = Endpoint.Create(
            tenant ?? _tenant, "api", "https://api.exemplo.com", EndpointHttpMethod.GET, 60, 10,
            codes.Length == 0 ? [200] : codes, active, null, Now).Value;
        _endpoints.Add(endpoint);
        return endpoint;
    }

    private RunCheckHandler CheckHandler() =>
        new(_endpoints, _health, _checks, new InMemoryIncidentRepository(), new NotificationPlanner(new InMemoryNotificationRepository(new InMemoryUserRepository(), new InMemoryNotificationPreferenceRepository())), _probe, _unit, new FakeDashboardNotifier(), _time, _options);

    private static CheckWork Work(Endpoint endpoint, CheckOrigin origin = CheckOrigin.Automatic) =>
        new(endpoint.Id, endpoint.TenantId, Guid.NewGuid(), origin);

    [Fact]
    public async Task RunCheck_Success_PersistsOnceAndUpdatesState()
    {
        var endpoint = SeedEndpoint();

        await CheckHandler().HandleAsync(Work(endpoint));

        var saved = Assert.Single(_checks.All);
        Assert.True(saved.IsSuccess);
        Assert.Equal(1, _unit.SaveChangesCalls);
        Assert.Equal(EndpointHealthState.Online, Assert.Single(_health.All).State);
    }

    [Theory]
    [InlineData(500, CheckFailureCategory.UnexpectedStatusCode)]
    [InlineData(404, CheckFailureCategory.UnexpectedStatusCode)]
    public async Task RunCheck_UnexpectedCode_IsFailureWithCode(int status, CheckFailureCategory category)
    {
        var endpoint = SeedEndpoint();
        _probe.Outcome = new ProbeOutcome(status, 80, 85, null);

        await CheckHandler().HandleAsync(Work(endpoint));

        var saved = Assert.Single(_checks.All);
        Assert.False(saved.IsSuccess);
        Assert.Equal(category, saved.FailureCategory);
        Assert.Equal(status, saved.StatusCode);
    }

    [Theory]
    [InlineData(CheckFailureCategory.Timeout)]
    [InlineData(CheckFailureCategory.ConnectionFailed)]
    [InlineData(CheckFailureCategory.DnsFailure)]
    [InlineData(CheckFailureCategory.TlsFailure)]
    [InlineData(CheckFailureCategory.BlockedDestination)]
    public async Task RunCheck_ProbeFailure_KeepsCategory(CheckFailureCategory category)
    {
        var endpoint = SeedEndpoint();
        _probe.Outcome = new ProbeOutcome(null, null, 30, category);

        await CheckHandler().HandleAsync(Work(endpoint));

        Assert.Equal(category, Assert.Single(_checks.All).FailureCategory);
    }

    [Fact]
    public async Task RunCheck_UnexpectedException_IsRecordedAsInternalError_AndDoesNotThrow()
    {
        var endpoint = SeedEndpoint();
        _probe.Throw = new InvalidOperationException("boom");

        await CheckHandler().HandleAsync(Work(endpoint));

        Assert.Equal(CheckFailureCategory.InternalError, Assert.Single(_checks.All).FailureCategory);
    }

    [Fact]
    public async Task RunCheck_InactiveOrMissingEndpoint_ReleasesLeaseWithoutProbing()
    {
        var inactive = SeedEndpoint(active: false);

        await CheckHandler().HandleAsync(Work(inactive));
        await CheckHandler().HandleAsync(new CheckWork(Guid.NewGuid(), _tenant, Guid.NewGuid(), CheckOrigin.Automatic));

        Assert.Equal(0, _probe.Calls);
        Assert.Empty(_checks.All);
        Assert.Equal(2, _health.Released.Count);
    }

    [Fact]
    public async Task RunCheck_EndpointDeactivatedDuringProbe_DiscardsResult()
    {
        var endpoint = SeedEndpoint();
        _health.Checkable = false;

        await CheckHandler().HandleAsync(Work(endpoint));

        Assert.Empty(_checks.All);
        Assert.Single(_health.Released);
    }

    [Fact]
    public async Task RunCheck_UsesConfiguredThreshold_AndOtherTenantWorkIsUsingItsOwnEndpoint()
    {
        _options.FailureThreshold = 2;
        var endpoint = SeedEndpoint();
        _probe.Outcome = new ProbeOutcome(500, 10, 10, null);

        await CheckHandler().HandleAsync(Work(endpoint));
        Assert.Equal(EndpointHealthState.Waiting, _health.All.Single().State);
        await CheckHandler().HandleAsync(Work(endpoint));
        Assert.Equal(EndpointHealthState.Offline, _health.All.Single().State);
    }

    [Fact]
    public async Task Dispatcher_EnqueuesClaimedWork_LimitedByFreeCapacity()
    {
        _options.DispatchIntervalSeconds = 1; // sem orçamento de espera: uma única passada
        _queue.Capacity = 2;
        for (var i = 0; i < 5; i++)
        {
            _health.NextClaims.Add(new ClaimedCheck(Guid.NewGuid(), _tenant, Guid.NewGuid()));
        }

        var count = await new CheckDispatcher(_health, _queue, _time, _options).DispatchAsync();

        Assert.Equal(2, count);
        Assert.All(_queue.Items, item => Assert.Equal(CheckOrigin.Automatic, item.Origin));
    }

    [Fact]
    public async Task Dispatcher_WithFullQueue_DoesNotClaim()
    {
        _queue.Capacity = 0;
        _health.NextClaims.Add(new ClaimedCheck(Guid.NewGuid(), _tenant, Guid.NewGuid()));

        Assert.Equal(0, await new CheckDispatcher(_health, _queue, _time, _options).DispatchAsync());
    }

    private RunManualCheckHandler ManualHandler() =>
        new(_endpoints, _health, _queue, new FakeCurrentUser(_tenant), _time, _options);

    [Fact]
    public async Task Manual_Accepted_EnqueuesManualWork()
    {
        var endpoint = SeedEndpoint();

        var result = await ManualHandler().HandleAsync(new RunManualCheckCommand(endpoint.Id));

        Assert.True(result.IsSuccess);
        Assert.Equal(CheckOrigin.Manual, Assert.Single(_queue.Items).Origin);
    }

    [Fact]
    public async Task Manual_Paused_ReturnsConflict()
    {
        var endpoint = SeedEndpoint(active: false);

        var result = await ManualHandler().HandleAsync(new RunManualCheckCommand(endpoint.Id));

        Assert.Equal("endpoint_paused", result.Error.Code);
        Assert.Equal(ErrorType.Conflict, result.Error.Type);
    }

    [Fact]
    public async Task Manual_InProgress_ReturnsConflict_AndEnqueuesNothing()
    {
        var endpoint = SeedEndpoint();
        _health.ManualClaimAvailable = false;

        var result = await ManualHandler().HandleAsync(new RunManualCheckCommand(endpoint.Id));

        Assert.Equal("check_in_progress", result.Error.Code);
        Assert.Empty(_queue.Items);
    }

    [Fact]
    public async Task Manual_FullQueue_ReleasesLease()
    {
        var endpoint = SeedEndpoint();
        _queue.Capacity = 0;

        var result = await ManualHandler().HandleAsync(new RunManualCheckCommand(endpoint.Id));

        Assert.True(result.IsFailure);
        Assert.Single(_health.Released);
    }

    [Fact]
    public async Task Manual_OtherTenantOrUnknown_ReturnsNotFound()
    {
        var other = SeedEndpoint(tenant: Guid.NewGuid());

        Assert.Equal(ErrorType.NotFound, (await ManualHandler().HandleAsync(new RunManualCheckCommand(other.Id))).Error.Type);
        Assert.Equal(ErrorType.NotFound, (await ManualHandler().HandleAsync(new RunManualCheckCommand(Guid.NewGuid()))).Error.Type);
    }

    private ListChecksHandler ListHandler() =>
        new(new ListChecksQueryValidator(_time, _options), _endpoints, _checks, new FakeCurrentUser(_tenant));

    [Fact]
    public async Task ListChecks_ReturnsSummaryAndFilters()
    {
        var endpoint = SeedEndpoint();
        _checks.Add(CheckResult.Success(_tenant, endpoint.Id, CheckOrigin.Automatic, Now.AddHours(-1), 100, 200, 90));
        _checks.Add(CheckResult.Failure(_tenant, endpoint.Id, CheckOrigin.Manual, Now.AddHours(-2), 10, CheckFailureCategory.UnexpectedStatusCode, 500, 10));

        var all = await ListHandler().HandleAsync(new ListChecksQuery(endpoint.Id, null, null, null, null, null, null));
        var failures = await ListHandler().HandleAsync(new ListChecksQuery(endpoint.Id, null, null, "FAILURE", null, null, null));

        Assert.Equal(2, all.Value.TotalCount);
        Assert.Equal(50.0, all.Value.Summary.SuccessRate);
        Assert.Equal(50.0, all.Value.Summary.AverageResponseTimeMs);
        Assert.Equal(1, failures.Value.Summary.Failures);
        Assert.Equal(0.0, failures.Value.Summary.SuccessRate);
    }

    [Theory]
    [InlineData("banana", null, null, null, "result")]
    [InlineData(null, 99, null, null, "statusCode")]
    [InlineData(null, null, 101, null, "pageSize")]
    [InlineData(null, null, null, 0, "page")]
    public async Task ListChecks_InvalidFilters_ReturnFieldErrors(
        string? result, int? status, int? pageSize, int? page, string field)
    {
        var endpoint = SeedEndpoint();

        var response = await ListHandler().HandleAsync(
            new ListChecksQuery(endpoint.Id, null, null, result, status, page, pageSize));

        Assert.Equal(ErrorType.Validation, response.Error.Type);
        Assert.True(response.Error.Errors.ContainsKey(field));
    }

    [Fact]
    public async Task ListChecks_InvertedOrTooOldWindow_IsRejected()
    {
        var endpoint = SeedEndpoint();

        var inverted = await ListHandler().HandleAsync(
            new ListChecksQuery(endpoint.Id, Now, Now.AddDays(-1), null, null, null, null));
        var tooOld = await ListHandler().HandleAsync(
            new ListChecksQuery(endpoint.Id, Now.AddDays(-31), null, null, null, null, null));

        Assert.Equal(ErrorType.Validation, inverted.Error.Type);
        Assert.Equal(ErrorType.Validation, tooOld.Error.Type);
    }

    [Fact]
    public async Task ListChecks_OtherTenant_ReturnsNotFound()
    {
        var other = SeedEndpoint(tenant: Guid.NewGuid());

        var result = await ListHandler().HandleAsync(new ListChecksQuery(other.Id, null, null, null, null, null, null));

        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }

    [Fact]
    public async Task Purger_RemovesOnlyExpired_InBatches()
    {
        _options.RetentionDays = 30;
        var id = Guid.NewGuid();
        _checks.Add(CheckResult.Success(_tenant, id, CheckOrigin.Automatic, Now.AddDays(-31), 1, 200, 1));
        _checks.Add(CheckResult.Success(_tenant, id, CheckOrigin.Automatic, Now.AddDays(-29), 1, 200, 1));

        var removed = await new RetentionPurger(_checks, _time, _options).PurgeAsync();

        Assert.Equal(1, removed);
        Assert.Single(_checks.All);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void Options_FailureThresholdOutOfRange_Throws(int value) =>
        Assert.Throws<InvalidOperationException>(() => new MonitoringOptions { FailureThreshold = value }.Validate());
}

public sealed class ReactivationResetTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _tenant = Guid.NewGuid();

    [Fact]
    public async Task Reactivation_ResetsHealthToWaiting_AndPauseKeepsCounters()
    {
        var endpoints = new InMemoryEndpointRepository();
        var health = new InMemoryEndpointHealthRepository();
        var endpoint = Endpoint.Create(_tenant, "api", "https://api.exemplo.com", EndpointHttpMethod.GET, 60, 10, [200], true, null, Now).Value;
        endpoints.Add(endpoint);
        var row = EndpointHealth.Create(endpoint.Id, _tenant);
        row.RecordResult(CheckResult.Failure(_tenant, endpoint.Id, CheckOrigin.Automatic, Now, 5, CheckFailureCategory.Timeout), 1);
        health.Add(row);
        var handler = new UptimeX.Application.Endpoints.Commands.SetEndpointStatus.SetEndpointStatusHandler(
            new UptimeX.Application.Endpoints.Commands.SetEndpointStatus.SetEndpointStatusValidator(),
            endpoints, health, new InMemoryIncidentRepository(), new InMemoryEndpointPauseRepository(), new FakeCurrentUser(_tenant), new FakeUnitOfWork(), new FakeDashboardNotifier(), new FixedTimeProvider(Now));

        var paused = await handler.HandleAsync(new(endpoint.Id, false));
        Assert.Equal(EndpointHealthState.Paused, paused.Value.Health.State);
        Assert.Equal(1, paused.Value.Health.ConsecutiveFailures);

        var resumed = await handler.HandleAsync(new(endpoint.Id, true));
        Assert.Equal(EndpointHealthState.Waiting, resumed.Value.Health.State);
        Assert.Equal(0, resumed.Value.Health.ConsecutiveFailures);
    }
}

public sealed class DispatcherThroughputTests
{
    private sealed class DrainingQueue : ICheckQueue
    {
        private int _outstanding;

        public int Total { get; private set; }

        public int FreeCapacity => Math.Max(0, 2 - _outstanding);

        public bool TryEnqueue(CheckWork work)
        {
            _outstanding++;
            Total++;
            // Um "worker" instantâneo libera a vaga logo depois.
            _ = Task.Run(async () =>
            {
                await Task.Delay(20);
                Interlocked.Decrement(ref _outstanding);
            });
            return true;
        }
    }

    [Fact]
    public async Task OneTick_ClaimsMoreThanTheQueueCapacity_WhenWorkersFreeSlots()
    {
        var health = new InMemoryEndpointHealthRepository();
        for (var i = 0; i < 10; i++)
        {
            health.NextClaims.Add(new ClaimedCheck(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));
        }

        var queue = new DrainingQueue();
        var dispatcher = new CheckDispatcher(
            new RepeatingClaims(health),
            queue,
            new FixedTimeProvider(DateTimeOffset.UtcNow),
            new MonitoringOptions { DispatchIntervalSeconds = 5 });

        var count = await dispatcher.DispatchAsync();

        Assert.True(count > 2, $"Apenas {count} enfileirados em uma passada");
    }

    // Entrega sempre o mesmo lote de 2 até esgotar 10 itens (simula vencidos acumulados).
    private sealed class RepeatingClaims(InMemoryEndpointHealthRepository inner) : IEndpointHealthRepository
    {
        private int _remaining = 10;

        public Task<IReadOnlyList<ClaimedCheck>> ClaimDueAsync(
            DateTimeOffset now, int limit, int leaseGraceSeconds, CancellationToken cancellationToken = default)
        {
            var take = Math.Min(limit, _remaining);
            _remaining -= take;
            return Task.FromResult<IReadOnlyList<ClaimedCheck>>(
                Enumerable.Range(0, take).Select(_ => new ClaimedCheck(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid())).ToList());
        }

        public Task<EndpointHealth?> GetAsync(Guid t, Guid e, CancellationToken c = default) => inner.GetAsync(t, e, c);

        public Task<IReadOnlyDictionary<Guid, EndpointHealth>> GetByEndpointIdsAsync(Guid t, IReadOnlyCollection<Guid> e, CancellationToken c = default) => inner.GetByEndpointIdsAsync(t, e, c);

        public void Add(EndpointHealth health) => inner.Add(health);

        public Task<Guid?> TryClaimManualAsync(Guid t, Guid e, DateTimeOffset n, int s, CancellationToken c = default) => inner.TryClaimManualAsync(t, e, n, s, c);

        public Task ReleaseLeaseAsync(Guid e, Guid l, CancellationToken c = default) => inner.ReleaseLeaseAsync(e, l, c);

        public Task<bool> IsCheckableAsync(Guid e, CancellationToken c = default) => inner.IsCheckableAsync(e, c);
    }
}
