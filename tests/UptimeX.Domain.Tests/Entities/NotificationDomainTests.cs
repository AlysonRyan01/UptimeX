using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Domain.Tests.Entities;

public sealed class NotificationDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    private static Notification NewNotification(NotificationKind kind = NotificationKind.Open) =>
        Notification.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), kind, Now);

    [Fact]
    public void Create_StartsPending_WithZeroAttempts_AndDueNow()
    {
        var notification = NewNotification();

        Assert.Equal(NotificationStatus.Pending, notification.Status);
        Assert.Equal(0, notification.Attempts);
        Assert.Equal(Now, notification.NextAttemptAtUtc);
        Assert.Equal(Now, notification.CreatedAtUtc);
        Assert.Null(notification.PublishedAtUtc);
        Assert.Null(notification.SentAtUtc);
        Assert.Null(notification.FailureReason);
    }

    [Fact]
    public void MarkSent_RecordsAttemptAndTime()
    {
        var notification = NewNotification();

        var result = notification.MarkSent(Now.AddSeconds(5));

        Assert.True(result.IsSuccess);
        Assert.Equal(NotificationStatus.Sent, notification.Status);
        Assert.Equal(1, notification.Attempts);
        Assert.Equal(Now.AddSeconds(5), notification.SentAtUtc);
    }

    [Fact]
    public void ScheduleRetry_KeepsPending_CountsAttempt_AndClearsPublication()
    {
        var notification = NewNotification();

        var result = notification.ScheduleRetry(Now, TimeSpan.FromSeconds(30));

        Assert.True(result.IsSuccess);
        Assert.Equal(NotificationStatus.Pending, notification.Status);
        Assert.Equal(1, notification.Attempts);
        Assert.Equal(Now.AddSeconds(30), notification.NextAttemptAtUtc);
        Assert.Null(notification.PublishedAtUtc);
        Assert.Equal(Notification.ReasonProviderUnavailable, notification.FailureReason);
    }

    [Fact]
    public void MarkFailed_RecordsReason_AndCountsAttemptOnlyWhenAsked()
    {
        var counted = NewNotification();
        var notCounted = NewNotification();

        counted.MarkFailed(Notification.ReasonRejectedByProvider);
        notCounted.MarkFailed(Notification.ReasonRetryWindowExpired, countAttempt: false);

        Assert.Equal(NotificationStatus.Failed, counted.Status);
        Assert.Equal(1, counted.Attempts);
        Assert.Equal(Notification.ReasonRejectedByProvider, counted.FailureReason);
        Assert.Equal(0, notCounted.Attempts);
    }

    [Fact]
    public void MarkNotSent_DoesNotCountAttempt()
    {
        var notification = NewNotification();

        notification.MarkNotSent(Notification.ReasonProviderDisabled);

        Assert.Equal(NotificationStatus.NotSent, notification.Status);
        Assert.Equal(0, notification.Attempts);
        Assert.Equal(Notification.ReasonProviderDisabled, notification.FailureReason);
    }

    [Fact]
    public void FailureReason_IsLimitedToItsMaxLength()
    {
        var notification = NewNotification();

        notification.MarkNotSent(new string('x', 200));

        Assert.Equal(Notification.MaxFailureReasonLength, notification.FailureReason!.Length);
    }

    [Theory]
    [InlineData("sent")]
    [InlineData("failed")]
    [InlineData("notsent")]
    public void TerminalNotification_RejectsEveryTransition_WithoutChange(string terminal)
    {
        var notification = NewNotification();
        _ = terminal switch
        {
            "sent" => notification.MarkSent(Now),
            "failed" => notification.MarkFailed("x"),
            _ => notification.MarkNotSent("x")
        };
        var status = notification.Status;
        var attempts = notification.Attempts;

        var results = new[]
        {
            notification.MarkSent(Now.AddMinutes(1)),
            notification.MarkFailed("outro"),
            notification.MarkNotSent("outro"),
            notification.ScheduleRetry(Now, TimeSpan.FromSeconds(1))
        };

        Assert.All(results, result =>
        {
            Assert.True(result.IsFailure);
            Assert.Equal("notification_not_pending", result.Error.Code);
        });
        Assert.Equal(status, notification.Status);
        Assert.Equal(attempts, notification.Attempts);
    }

    [Fact]
    public void Preference_DefaultsAreSettable()
    {
        var tenant = Guid.NewGuid();
        var user = Guid.NewGuid();
        var preference = NotificationPreference.Create(tenant, user, false, Now);

        Assert.False(preference.IncidentAlertsEnabled);

        preference.SetIncidentAlerts(true, Now.AddMinutes(1));

        Assert.True(preference.IncidentAlertsEnabled);
        Assert.Equal(Now.AddMinutes(1), preference.UpdatedAtUtc);
    }

    [Fact]
    public void MutedEndpoint_KeepsOwnerAndEndpoint()
    {
        var muted = MutedEndpoint.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Now);

        Assert.NotEqual(Guid.Empty, muted.EndpointId);
        Assert.Equal(Now, muted.CreatedAtUtc);
    }
}
