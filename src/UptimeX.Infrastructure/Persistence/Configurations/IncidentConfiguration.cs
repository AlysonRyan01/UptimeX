using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UptimeX.Domain.Entities;

namespace UptimeX.Infrastructure.Persistence.Configurations;

public sealed class IncidentConfiguration : IEntityTypeConfiguration<Incident>
{
    public void Configure(EntityTypeBuilder<Incident> builder)
    {
        builder.ToTable("incidents", table =>
            table.HasCheckConstraint(
                "CK_incidents_closed_has_end",
                "(status = 'Open') = (ended_at_utc IS NULL)"));
        builder.HasKey(incident => incident.Id).HasName("PK_Incidents");
        builder.Ignore(incident => incident.IsOpen);

        builder.Property(incident => incident.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(incident => incident.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(incident => incident.EndpointId).HasColumnName("endpoint_id").IsRequired();

        // Token de concorrência: dois encerramentos simultâneos do mesmo incidente não podem ter sucesso.
        builder.Property(incident => incident.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(30)
            .IsRequired()
            .IsConcurrencyToken();

        builder.Property(incident => incident.StartedAtUtc).HasColumnName("started_at_utc").HasColumnType("timestamptz").IsRequired();
        builder.Property(incident => incident.EndedAtUtc).HasColumnName("ended_at_utc").HasColumnType("timestamptz");
        builder.Property(incident => incident.FailureMessage).HasColumnName("failure_message").HasMaxLength(Incident.MaxFailureMessageLength);
        builder.Property(incident => incident.Description).HasColumnName("description").HasMaxLength(Incident.MaxDescriptionLength);
        builder.Property(incident => incident.ResolvedByUserId).HasColumnName("resolved_by_user_id");
        builder.Property(incident => incident.CreatedAtUtc).HasColumnName("created_at_utc").HasColumnType("timestamptz").IsRequired();

        builder.HasIndex(incident => incident.EndpointId)
            .IsUnique()
            .HasFilter("status = 'Open'")
            .HasDatabaseName("UX_incidents_open_endpoint");
        builder.HasIndex(incident => new { incident.TenantId, incident.StartedAtUtc, incident.Id })
            .IsDescending(false, true, true)
            .HasDatabaseName("IX_incidents_tenant_started");
        builder.HasIndex(incident => new { incident.TenantId, incident.EndpointId, incident.StartedAtUtc })
            .IsDescending(false, false, true)
            .HasDatabaseName("IX_incidents_tenant_endpoint_started");
        builder.HasIndex(incident => new { incident.TenantId, incident.StartedAtUtc })
            .IsDescending(false, true)
            .HasFilter("status = 'Open'")
            .HasDatabaseName("IX_incidents_tenant_open");
    }
}
