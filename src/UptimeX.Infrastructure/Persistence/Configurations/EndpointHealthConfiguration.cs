using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UptimeX.Domain.Entities;

namespace UptimeX.Infrastructure.Persistence.Configurations;

public sealed class EndpointHealthConfiguration : IEntityTypeConfiguration<EndpointHealth>
{
    public void Configure(EntityTypeBuilder<EndpointHealth> builder)
    {
        builder.ToTable("endpoint_health");
        builder.HasKey(health => health.EndpointId).HasName("PK_EndpointHealth");

        builder.Property(health => health.EndpointId).HasColumnName("endpoint_id").ValueGeneratedNever();
        builder.Property(health => health.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(health => health.State).HasColumnName("state").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(health => health.ConsecutiveFailures).HasColumnName("consecutive_failures").IsRequired();
        builder.Property(health => health.LastCheckStartedAtUtc).HasColumnName("last_check_started_at_utc").HasColumnType("timestamptz");
        builder.Property(health => health.LastCheckSucceeded).HasColumnName("last_check_succeeded");
        builder.Property(health => health.LastStatusCode).HasColumnName("last_status_code");
        builder.Property(health => health.LastResponseTimeMs).HasColumnName("last_response_time_ms");
        builder.Property(health => health.LastFailureMessage).HasColumnName("last_failure_message").HasMaxLength(CheckResult.MaxFailureMessageLength);
        builder.Property(health => health.LastStateChangedAtUtc).HasColumnName("last_state_changed_at_utc").HasColumnType("timestamptz");
        builder.Property(health => health.LastScheduledStartedAtUtc).HasColumnName("last_scheduled_started_at_utc").HasColumnType("timestamptz");
        builder.Property(health => health.FailureStreakStartedAtUtc).HasColumnName("failure_streak_started_at_utc").HasColumnType("timestamptz");
        builder.Property(health => health.LeaseUntilUtc).HasColumnName("lease_until_utc").HasColumnType("timestamptz");
        builder.Property(health => health.LeaseToken).HasColumnName("lease_token");

        builder.HasIndex(health => health.TenantId).HasDatabaseName("IX_endpoint_health_tenant");
    }
}
