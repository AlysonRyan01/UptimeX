using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UptimeX.Domain.Entities;

namespace UptimeX.Infrastructure.Persistence.Configurations;

public sealed class CheckResultConfiguration : IEntityTypeConfiguration<CheckResult>
{
    public void Configure(EntityTypeBuilder<CheckResult> builder)
    {
        builder.ToTable("check_results");
        builder.HasKey(result => result.Id).HasName("PK_CheckResults");

        builder.Property(result => result.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(result => result.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(result => result.EndpointId).HasColumnName("endpoint_id").IsRequired();
        builder.Property(result => result.Origin).HasColumnName("origin").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(result => result.StartedAtUtc).HasColumnName("started_at_utc").HasColumnType("timestamptz").IsRequired();
        builder.Property(result => result.DurationMs).HasColumnName("duration_ms").IsRequired();
        builder.Property(result => result.IsSuccess).HasColumnName("is_success").IsRequired();
        builder.Property(result => result.StatusCode).HasColumnName("status_code");
        builder.Property(result => result.ResponseTimeMs).HasColumnName("response_time_ms");
        builder.Property(result => result.FailureCategory).HasColumnName("failure_category").HasConversion<string>().HasMaxLength(40);
        builder.Property(result => result.FailureMessage).HasColumnName("failure_message").HasMaxLength(CheckResult.MaxFailureMessageLength);

        builder.HasIndex(result => new { result.EndpointId, result.StartedAtUtc })
            .IsDescending(false, true)
            .HasDatabaseName("IX_check_results_endpoint_started");
        builder.HasIndex(result => new { result.EndpointId, result.IsSuccess, result.StartedAtUtc })
            .IsDescending(false, false, true)
            .HasDatabaseName("IX_check_results_endpoint_success_started");
        builder.HasIndex(result => result.StartedAtUtc).HasDatabaseName("IX_check_results_started");
        builder.HasIndex(result => new { result.TenantId, result.StartedAtUtc })
            .IsDescending(false, true)
            .IncludeProperties(result => new { result.EndpointId, result.ResponseTimeMs })
            .HasDatabaseName("IX_check_results_tenant_started");
    }
}
