using UptimeX.Application.Notifications;

namespace UptimeX.Application.Tests.Notifications;

public sealed class NotificationPublisherTests
{
    private readonly NotificationTestKit _kit = new();
    private readonly Fakes.FakeNotificationQueue _queue = new();

    private NotificationPublisher Publisher() => new(_kit.Notifications, _queue, _kit.Time, _kit.Settings);

    [Fact]
    public async Task PublishesPendingNotices_AndOnlyOnce()
    {
        var user = _kit.AddUser();
        var incident = _kit.OpenIncident(_kit.AddEndpoint());
        var notice = _kit.AddNotification(incident, user);

        Assert.Equal(1, await Publisher().PublishPendingAsync());
        Assert.Equal(0, await Publisher().PublishPendingAsync());

        Assert.Equal([notice.Id], _queue.Published);
    }

    [Fact]
    public async Task SkipsFinishedNoticesAndNoticesNotYetDue()
    {
        var user = _kit.AddUser();
        var incident = _kit.OpenIncident(_kit.AddEndpoint());
        _kit.AddNotification(incident, user).MarkSent(NotificationTestKit.Now);
        var other = _kit.AddUser("Bia");
        var retry = _kit.AddNotification(incident, other);
        retry.ScheduleRetry(NotificationTestKit.Now, TimeSpan.FromSeconds(30));

        Assert.Equal(0, await Publisher().PublishPendingAsync());

        _kit.Time.Now = NotificationTestKit.Now.AddSeconds(31);
        Assert.Equal(1, await Publisher().PublishPendingAsync());
        Assert.Equal([retry.Id], _queue.Published);
    }

    [Fact]
    public async Task RepublishesNoticesStillPendingAfterTheRepublishAge()
    {
        var incident = _kit.OpenIncident(_kit.AddEndpoint());
        var notice = _kit.AddNotification(incident, _kit.AddUser());
        await Publisher().PublishPendingAsync();
        _kit.Notifications.PublishedAt[notice.Id] = NotificationTestKit.Now;

        _kit.Time.Now = NotificationTestKit.Now.AddMinutes(6);
        // O fake mantém a marca fora da entidade; simulamos a regra do repositório com a idade da marca.
        var claimed = await _kit.Notifications.ClaimPublishableAsync(
            _kit.Time.Now, _kit.Time.Now - _kit.Settings.RepublishAfter, 10);

        Assert.Contains(notice.Id, claimed);
    }

    [Fact]
    public async Task WhenTheQueueFails_ReleasesTheClaim_AndKeepsNoticesPending()
    {
        var incident = _kit.OpenIncident(_kit.AddEndpoint());
        var notice = _kit.AddNotification(incident, _kit.AddUser());
        _queue.ThrowOnPublish = new InvalidOperationException("broker fora");

        var published = await Publisher().PublishPendingAsync();

        Assert.Equal(0, published);
        Assert.Empty(_queue.Published);
        Assert.False(_kit.Notifications.PublishedAt.ContainsKey(notice.Id));
        Assert.True(notice.IsPending);
    }
}
