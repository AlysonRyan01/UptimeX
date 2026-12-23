using UptimeX.Domain.Common;
using UptimeX.Domain.Enums;

namespace UptimeX.Domain.Entities;

public sealed class Notification
{
    public const int MaxFailureReasonLength = 40;

    public const string ReasonProviderUnavailable = "provider_unavailable";
    public const string ReasonRejectedByProvider = "rejected_by_provider";
    public const string ReasonRetryWindowExpired = "retry_window_expired";
    public const string ReasonProviderDisabled = "provider_disabled";
    public const string ReasonIncidentClosedBeforeSend = "incident_closed_before_send";
    public const string ReasonUserNotFound = "user_not_found";

    private Notification()
    {
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid IncidentId { get; private set; }

    public Guid UserId { get; private set; }

    public NotificationKind Kind { get; private set; }

    public NotificationStatus Status { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset NextAttemptAtUtc { get; private set; }

    public DateTimeOffset? PublishedAtUtc { get; private set; }

    public DateTimeOffset? SentAtUtc { get; private set; }

    public string? FailureReason { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public bool IsPending => Status == NotificationStatus.Pending;

    public static Error NotPending { get; } =
        Error.Conflict("notification_not_pending", "O aviso já foi finalizado.");

    public static Notification Create(
        Guid tenantId,
        Guid incidentId,
        Guid userId,
        NotificationKind kind,
        DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenantId,
            IncidentId = incidentId,
            UserId = userId,
            Kind = kind,
            Status = NotificationStatus.Pending,
            NextAttemptAtUtc = now,
            CreatedAtUtc = now
        };

    public Result MarkSent(DateTimeOffset now)
    {
        if (!IsPending)
        {
            return Result.Failure(NotPending);
        }

        Attempts++;
        Status = NotificationStatus.Sent;
        SentAtUtc = now;
        FailureReason = null;
        return Result.Success();
    }

    public Result MarkFailed(string reason, bool countAttempt = true)
    {
        if (!IsPending)
        {
            return Result.Failure(NotPending);
        }

        if (countAttempt)
        {
            Attempts++;
        }

        Status = NotificationStatus.Failed;
        FailureReason = Limit(reason);
        return Result.Success();
    }

    public Result MarkNotSent(string reason)
    {
        if (!IsPending)
        {
            return Result.Failure(NotPending);
        }

        Status = NotificationStatus.NotSent;
        FailureReason = Limit(reason);
        return Result.Success();
    }

    public Result ScheduleRetry(DateTimeOffset now, TimeSpan delay)
    {
        if (!IsPending)
        {
            return Result.Failure(NotPending);
        }

        Attempts++;
        NextAttemptAtUtc = now + delay;
        PublishedAtUtc = null;
        FailureReason = ReasonProviderUnavailable;
        return Result.Success();
    }

    private static string Limit(string reason) =>
        reason.Length > MaxFailureReasonLength ? reason[..MaxFailureReasonLength] : reason;
}
