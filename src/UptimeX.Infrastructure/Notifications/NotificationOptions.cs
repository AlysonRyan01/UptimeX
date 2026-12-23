namespace UptimeX.Infrastructure.Notifications;

public sealed class NotificationOptions
{
    public const string SectionName = "Notifications";

    public bool Enabled { get; set; }

    public int PublishIntervalSeconds { get; set; } = 2;

    public int RetryWindowMinutes { get; set; } = 15;

    public int MaxBackoffSeconds { get; set; } = 300;

    public int RepublishAfterMinutes { get; set; } = 5;
}
