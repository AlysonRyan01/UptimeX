using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UptimeX.Domain.Entities;

namespace UptimeX.Infrastructure.Persistence.Configurations;

public sealed class EndpointPauseConfiguration : IEntityTypeConfiguration<EndpointPause>
{
    public void Configure(EntityTypeBuilder<EndpointPause> builder)
    {
        builder.ToTable("endpoint_pauses", table =>
            table.HasCheckConstraint(
                "CK_endpoint_pauses_end_after_start",
                "ended_at_utc IS NULL OR ended_at_utc >= started_at_utc"));
        builder.HasKey(pause => pause.Id).HasName("PK_EndpointPauses");

        builder.Property(pause => pause.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(pause => pause.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(pause => pause.EndpointId).HasColumnName("endpoint_id").IsRequired();
        builder.Property(pause => pause.StartedAtUtc).HasColumnName("started_at_utc").HasColumnType("timestamptz").IsRequired();
        builder.Property(pause => pause.EndedAtUtc).HasColumnName("ended_at_utc").HasColumnType("timestamptz");

        builder.HasIndex(pause => pause.EndpointId)
            .IsUnique()
            .HasFilter("ended_at_utc IS NULL")
            .HasDatabaseName("UX_endpoint_pauses_open");
        builder.HasIndex(pause => new { pause.TenantId, pause.EndpointId, pause.StartedAtUtc })
            .HasDatabaseName("IX_endpoint_pauses_tenant_endpoint_started");
    }
}
