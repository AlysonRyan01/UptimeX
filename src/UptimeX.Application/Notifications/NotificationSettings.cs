namespace UptimeX.Application.Notifications;

public sealed record NotificationSettings(
    TimeSpan RetryWindow,
    TimeSpan MaxBackoff,
    TimeSpan RepublishAfter)
{
    public static NotificationSettings Default { get; } =
        new(TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(5));
}
