using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UptimeX.Domain.Entities;

namespace UptimeX.Infrastructure.Persistence.Configurations;

public sealed class EndpointConfiguration : IEntityTypeConfiguration<Endpoint>
{
    public void Configure(EntityTypeBuilder<Endpoint> builder)
    {
        builder.ToTable("endpoints", table =>
        {
            table.HasCheckConstraint(
                "CK_Endpoints_Name_Length",
                "char_length(trim(name)) BETWEEN 1 AND 100");
            table.HasCheckConstraint(
                "CK_Endpoints_HttpMethod",
                "http_method IN ('GET','POST','PUT','PATCH','DELETE','HEAD','OPTIONS')");
            table.HasCheckConstraint(
                "CK_Endpoints_IntervalSeconds",
                "interval_seconds BETWEEN 30 AND 86400");
            table.HasCheckConstraint(
                "CK_Endpoints_TimeoutSeconds",
                "timeout_seconds BETWEEN 1 AND 120 AND timeout_seconds <= interval_seconds");
            table.HasCheckConstraint(
                "CK_Endpoints_ExpectedStatusCodes",
                "cardinality(expected_status_codes) BETWEEN 1 AND 500");
            table.HasCheckConstraint(
                "CK_Endpoints_SoftDelete",
                "is_deleted = (deleted_at_utc IS NOT NULL)");
        });

        builder.HasKey(endpoint => endpoint.Id).HasName("PK_Endpoints");

        builder.Property(endpoint => endpoint.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(endpoint => endpoint.TenantId)
            .HasColumnName("tenant_id")
            .IsRequired();

        builder.Property(endpoint => endpoint.GroupId)
            .HasColumnName("group_id");

        builder.Property(endpoint => endpoint.Name)
            .HasColumnName("name")
            .HasMaxLength(Endpoint.MaxNameLength)
            .IsRequired();

        builder.Property(endpoint => endpoint.Url)
            .HasColumnName("url")
            .HasMaxLength(Endpoint.MaxUrlLength)
            .IsRequired();

        builder.Property(endpoint => endpoint.HttpMethod)
            .HasColumnName("http_method")
            .HasConversion<string>()
            .HasMaxLength(10)
            .IsRequired();

        builder.Property(endpoint => endpoint.IntervalSeconds)
            .HasColumnName("interval_seconds")
            .IsRequired();

        builder.Property(endpoint => endpoint.TimeoutSeconds)
            .HasColumnName("timeout_seconds")
            .IsRequired();

        builder.Property(endpoint => endpoint.ExpectedStatusCodes)
            .HasColumnName("expected_status_codes")
            .HasColumnType("integer[]")
            .IsRequired();

        builder.Property(endpoint => endpoint.IsActive)
            .HasColumnName("is_active")
            .IsRequired();

        builder.Property(endpoint => endpoint.IsDeleted)
            .HasColumnName("is_deleted")
            .IsRequired();

        builder.Property(endpoint => endpoint.DeletedAtUtc)
            .HasColumnName("deleted_at_utc")
            .HasColumnType("timestamptz");

        builder.Property(endpoint => endpoint.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.Property(endpoint => endpoint.UpdatedAtUtc)
            .HasColumnName("updated_at_utc")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.HasOne(endpoint => endpoint.Group)
            .WithMany()
            .HasForeignKey(endpoint => new { endpoint.GroupId, endpoint.TenantId })
            .HasPrincipalKey(group => new { group.Id, group.TenantId })
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Endpoints_EndpointGroups");

        builder.HasIndex(endpoint => new { endpoint.TenantId, endpoint.IsDeleted, endpoint.Name })
            .HasDatabaseName("IX_Endpoints_Tenant_Deleted_Name");

        builder.HasIndex(endpoint => new { endpoint.TenantId, endpoint.GroupId, endpoint.IsDeleted })
            .HasDatabaseName("IX_Endpoints_Tenant_Group_Deleted");

        builder.HasIndex(endpoint => new { endpoint.TenantId, endpoint.IsActive, endpoint.IsDeleted })
            .HasDatabaseName("IX_Endpoints_Tenant_Active_Deleted");

        builder.HasQueryFilter(endpoint => !endpoint.IsDeleted);
    }
}
