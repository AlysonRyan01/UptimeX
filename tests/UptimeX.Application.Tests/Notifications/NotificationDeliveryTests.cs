using UptimeX.Application.Tests.Fakes;
using UptimeX.Application.Abstractions;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Application.Tests.Notifications;

public sealed class NotificationDeliveryTests
{
    private readonly NotificationTestKit _kit = new();

    private (Notification Notice, Incident Incident, User User) SeedOpening(string endpointName = "API de pagamentos")
    {
        var user = _kit.AddUser("Ana", number: "5511988887777");
        var incident = _kit.OpenIncident(_kit.AddEndpoint(endpointName));
        return (_kit.AddNotification(incident, user), incident, user);
    }

    [Fact]
    public async Task Opening_SendsOnce_AndMarksSent()
    {
        var (notice, _, _) = SeedOpening();

        await _kit.Delivery().DeliverAsync(notice.Id);

        var sent = Assert.Single(_kit.Sender.Sent);
        Assert.Equal("5511988887777", sent.Number);
        Assert.Contains("API de pagamentos", sent.Text);
        Assert.DoesNotContain("segredo.exemplo.com", sent.Text);
        Assert.Equal(NotificationStatus.Sent, notice.Status);
        Assert.Equal(1, notice.Attempts);
    }

    [Fact]
    public async Task NonPendingNotice_IsIgnored()
    {
        var (notice, _, _) = SeedOpening();
        notice.MarkSent(NotificationTestKit.Now);

        await _kit.Delivery().DeliverAsync(notice.Id);

        Assert.Empty(_kit.Sender.Sent);
        Assert.Equal(0, _kit.Unit.SaveChangesCalls);
    }

    [Fact]
    public async Task UnknownNotice_IsIgnored()
    {
        await _kit.Delivery().DeliverAsync(Guid.NewGuid());

        Assert.Empty(_kit.Sender.Sent);
    }

    [Fact]
    public async Task Opening_ForIncidentClosedBeforeSend_IsNotSent_AndNothingGoesOut()
    {
        var (notice, incident, _) = SeedOpening();
        incident.ResolveAutomatically(NotificationTestKit.Now.AddMinutes(1));

        await _kit.Delivery().DeliverAsync(notice.Id);

        Assert.Empty(_kit.Sender.Sent);
        Assert.Equal(NotificationStatus.NotSent, notice.Status);
        Assert.Equal(Notification.ReasonIncidentClosedBeforeSend, notice.FailureReason);
    }

    [Fact]
    public async Task ProviderDisabled_IsNotSent()
    {
        var (notice, _, _) = SeedOpening();
        _kit.Sender.IsEnabled = false;

        await _kit.Delivery().DeliverAsync(notice.Id);

        Assert.Equal(NotificationStatus.NotSent, notice.Status);
        Assert.Equal(Notification.ReasonProviderDisabled, notice.FailureReason);
        Assert.Empty(_kit.Sender.Sent);
    }

    [Fact]
    public async Task MissingUser_IsNotSent()
    {
        var (notice, _, user) = SeedOpening();
        _kit.Users.Users.Remove(user);

        await _kit.Delivery().DeliverAsync(notice.Id);

        Assert.Equal(NotificationStatus.NotSent, notice.Status);
        Assert.Equal(Notification.ReasonUserNotFound, notice.FailureReason);
    }

    [Fact]
    public async Task Resolution_Automatic_SendsDuration()
    {
        var (opening, incident, user) = SeedOpening();
        opening.MarkSent(NotificationTestKit.Now);
        incident.ResolveAutomatically(NotificationTestKit.Now.AddMinutes(20));
        var resolution = _kit.AddNotification(incident, user, NotificationKind.Resolution);

        await _kit.Delivery().DeliverAsync(resolution.Id);

        var sent = Assert.Single(_kit.Sender.Sent);
        Assert.Contains("20 min", sent.Text);
        Assert.Equal(NotificationStatus.Sent, resolution.Status);
    }

    [Fact]
    public async Task Resolution_Manual_NamesResolver_WithoutDescriptionText()
    {
        var (opening, incident, user) = SeedOpening();
        opening.MarkSent(NotificationTestKit.Now);
        var resolver = _kit.AddUser("Maria Silva");
        incident.ResolveManually("senha-do-banco-vazou", resolver.Id, NotificationTestKit.Now.AddMinutes(8));
        _kit.Incidents.UserNames[resolver.Id] = "Maria Silva";
        var resolution = _kit.AddNotification(incident, user, NotificationKind.Resolution);

        await _kit.Delivery().DeliverAsync(resolution.Id);

        var text = Assert.Single(_kit.Sender.Sent).Text;
        Assert.Contains("Maria Silva", text);
        Assert.Contains("descrição", text);
        Assert.DoesNotContain("senha-do-banco-vazou", text);
    }

    [Fact]
    public async Task Resolution_IsStillSentForClosedIncident()
    {
        var (_, incident, user) = SeedOpening();
        incident.ResolveAutomatically(NotificationTestKit.Now.AddMinutes(1));
        var resolution = _kit.AddNotification(incident, user, NotificationKind.Resolution);

        await _kit.Delivery().DeliverAsync(resolution.Id);

        Assert.Equal(NotificationStatus.Sent, resolution.Status);
    }

    [Fact]
    public async Task OpeningSent_ThenIncidentAlreadyResolved_PlansTheResolutionForThatUser()
    {
        // O consumidor viu o incidente aberto, enviou, e a resolução foi planejada antes da gravação do "enviado".
        var (notice, incident, user) = SeedOpening();
        var sender = new ResolveDuringSendSender(_kit.Sender, () => incident.ResolveAutomatically(NotificationTestKit.Now.AddMinutes(2)));
        var delivery = new UptimeX.Application.Notifications.NotificationDelivery(
            _kit.Notifications, _kit.Incidents, _kit.Users, sender, _kit.Planner, _kit.Unit, _kit.Time, _kit.Settings);

        await delivery.DeliverAsync(notice.Id);

        var resolution = Assert.Single(_kit.Notifications.All, item => item.Kind == NotificationKind.Resolution);
        Assert.Equal(user.Id, resolution.UserId);
        Assert.Equal(NotificationStatus.Pending, resolution.Status);
    }

    [Fact]
    public async Task OpeningSent_ThenClosedByReactivation_PlansNoResolution()
    {
        var (notice, incident, _) = SeedOpening();
        var sender = new ResolveDuringSendSender(_kit.Sender, () => incident.CloseByReactivation(NotificationTestKit.Now.AddMinutes(2)));
        var delivery = new UptimeX.Application.Notifications.NotificationDelivery(
            _kit.Notifications, _kit.Incidents, _kit.Users, sender, _kit.Planner, _kit.Unit, _kit.Time, _kit.Settings);

        await delivery.DeliverAsync(notice.Id);

        Assert.DoesNotContain(_kit.Notifications.All, item => item.Kind == NotificationKind.Resolution);
    }

    [Fact]
    public async Task Transient_SchedulesRetryWithExponentialBackoff_AndClearsPublication()
    {
        var (notice, _, _) = SeedOpening();
        _kit.Sender.Default = WhatsAppSendResult.Transient;
        var delivery = _kit.Delivery();

        await delivery.DeliverAsync(notice.Id);
        Assert.Equal(NotificationStatus.Pending, notice.Status);
        Assert.Equal(1, notice.Attempts);
        Assert.Equal(NotificationTestKit.Now.AddSeconds(30), notice.NextAttemptAtUtc);

        _kit.Time.Now = NotificationTestKit.Now.AddSeconds(30);
        await delivery.DeliverAsync(notice.Id);
        Assert.Equal(2, notice.Attempts);
        Assert.Equal(NotificationTestKit.Now.AddSeconds(30 + 60), notice.NextAttemptAtUtc);
        Assert.Null(notice.PublishedAtUtc);
    }

    [Fact]
    public async Task Transient_BackoffIsCapped_AndLastAttemptLandsAtTheWindowEnd()
    {
        var (notice, _, _) = SeedOpening();
        _kit.Sender.Default = WhatsAppSendResult.Transient;
        var delivery = _kit.Delivery();

        // Tentativa 9 em diante teria espera > 5 min; a janela de 15 min limita a última tentativa.
        var deadline = NotificationTestKit.Now.AddMinutes(15);
        for (var i = 0; i < 20 && notice.IsPending; i++)
        {
            _kit.Time.Now = notice.NextAttemptAtUtc > _kit.Time.Now ? notice.NextAttemptAtUtc : _kit.Time.Now;
            await delivery.DeliverAsync(notice.Id);
            Assert.True(notice.NextAttemptAtUtc <= deadline);
        }

        Assert.Equal(NotificationStatus.Failed, notice.Status);
        Assert.Equal(Notification.ReasonRetryWindowExpired, notice.FailureReason);
        Assert.Equal(deadline, _kit.Time.Now);
    }

    [Fact]
    public async Task Transient_AfterTheWindow_FailsWithoutFurtherRetries()
    {
        var (notice, _, _) = SeedOpening();
        _kit.Sender.Default = WhatsAppSendResult.Transient;
        _kit.Time.Now = NotificationTestKit.Now.AddMinutes(16);

        await _kit.Delivery().DeliverAsync(notice.Id);

        Assert.Equal(NotificationStatus.Failed, notice.Status);
        Assert.Equal(Notification.ReasonRetryWindowExpired, notice.FailureReason);
    }

    [Fact]
    public async Task TransientThenSuccess_SendsExactlyOnce()
    {
        var (notice, _, _) = SeedOpening();
        _kit.Sender.Script.Enqueue(WhatsAppSendResult.Transient);
        _kit.Sender.Script.Enqueue(WhatsAppSendResult.Transient);
        var delivery = _kit.Delivery();

        for (var i = 0; i < 3; i++)
        {
            _kit.Time.Now = notice.NextAttemptAtUtc > _kit.Time.Now ? notice.NextAttemptAtUtc : _kit.Time.Now;
            await delivery.DeliverAsync(notice.Id);
        }

        Assert.Single(_kit.Sender.Sent);
        Assert.Equal(NotificationStatus.Sent, notice.Status);
        Assert.Equal(3, notice.Attempts);
    }

    [Fact]
    public async Task Rejected_FailsImmediately()
    {
        var (notice, _, _) = SeedOpening();
        _kit.Sender.Default = WhatsAppSendResult.Rejected;

        await _kit.Delivery().DeliverAsync(notice.Id);

        Assert.Equal(NotificationStatus.Failed, notice.Status);
        Assert.Equal(Notification.ReasonRejectedByProvider, notice.FailureReason);
        Assert.Equal(1, notice.Attempts);
    }

    [Fact]
    public async Task ConcurrencyConflictOnSave_IsSwallowed()
    {
        var (notice, _, _) = SeedOpening();
        _kit.Unit.ThrowOnSave = new ConcurrencyConflictException();

        await _kit.Delivery().DeliverAsync(notice.Id);

        Assert.True(true); // não lançou: outra instância já tratou o aviso
    }

    private sealed class ResolveDuringSendSender(FakeWhatsAppSender inner, Action afterSend) : IWhatsAppSender
    {
        public bool IsEnabled => true;

        public async Task<WhatsAppSendResult> SendAsync(string number, string text, CancellationToken cancellationToken = default)
        {
            var result = await inner.SendAsync(number, text, cancellationToken);
            afterSend();
            return result;
        }
    }
}
