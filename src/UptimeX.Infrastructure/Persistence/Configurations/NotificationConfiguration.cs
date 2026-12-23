using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UptimeX.Domain.Entities;

namespace UptimeX.Infrastructure.Persistence.Configurations;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications");
        builder.HasKey(notification => notification.Id).HasName("PK_Notifications");
        builder.Ignore(notification => notification.IsPending);

        builder.Property(notification => notification.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(notification => notification.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(notification => notification.IncidentId).HasColumnName("incident_id").IsRequired();
        builder.Property(notification => notification.UserId).HasColumnName("user_id").IsRequired();
        builder.Property(notification => notification.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(20).IsRequired();

        // Tokens de concorrência: duas instâncias não finalizam (nem reagendam) o mesmo aviso.
        builder.Property(notification => notification.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired()
            .IsConcurrencyToken();
        builder.Property(notification => notification.Attempts).HasColumnName("attempts").IsRequired().IsConcurrencyToken();

        builder.Property(notification => notification.NextAttemptAtUtc).HasColumnName("next_attempt_at_utc").HasColumnType("timestamptz").IsRequired();
        builder.Property(notification => notification.PublishedAtUtc).HasColumnName("published_at_utc").HasColumnType("timestamptz");
        builder.Property(notification => notification.SentAtUtc).HasColumnName("sent_at_utc").HasColumnType("timestamptz");
        builder.Property(notification => notification.FailureReason).HasColumnName("failure_reason").HasMaxLength(Notification.MaxFailureReasonLength);
        builder.Property(notification => notification.CreatedAtUtc).HasColumnName("created_at_utc").HasColumnType("timestamptz").IsRequired();

        builder.HasIndex(notification => new { notification.IncidentId, notification.UserId, notification.Kind })
            .IsUnique()
            .HasDatabaseName("UX_notifications_incident_user_kind");
        builder.HasIndex(notification => notification.NextAttemptAtUtc)
            .HasFilter("status = 'Pending'")
            .HasDatabaseName("IX_notifications_pending_next_attempt");
        builder.HasIndex(notification => new { notification.TenantId, notification.IncidentId })
            .HasDatabaseName("IX_notifications_tenant_incident");
    }
}

public sealed class NotificationPreferenceConfiguration : IEntityTypeConfiguration<NotificationPreference>
{
    public void Configure(EntityTypeBuilder<NotificationPreference> builder)
    {
        builder.ToTable("notification_preferences");
        builder.HasKey(preference => preference.UserId).HasName("PK_NotificationPreferences");

        builder.Property(preference => preference.UserId).HasColumnName("user_id").ValueGeneratedNever();
        builder.Property(preference => preference.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(preference => preference.IncidentAlertsEnabled).HasColumnName("incident_alerts_enabled").IsRequired();
        builder.Property(preference => preference.UpdatedAtUtc).HasColumnName("updated_at_utc").HasColumnType("timestamptz").IsRequired();
    }
}

public sealed class MutedEndpointConfiguration : IEntityTypeConfiguration<MutedEndpoint>
{
    public void Configure(EntityTypeBuilder<MutedEndpoint> builder)
    {
        builder.ToTable("notification_muted_endpoints");
        builder.HasKey(muted => new { muted.UserId, muted.EndpointId }).HasName("PK_NotificationMutedEndpoints");

        builder.Property(muted => muted.UserId).HasColumnName("user_id").ValueGeneratedNever();
        builder.Property(muted => muted.EndpointId).HasColumnName("endpoint_id").ValueGeneratedNever();
        builder.Property(muted => muted.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(muted => muted.CreatedAtUtc).HasColumnName("created_at_utc").HasColumnType("timestamptz").IsRequired();
    }
}
