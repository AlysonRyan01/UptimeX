using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UptimeX.Domain.Entities;

namespace UptimeX.Infrastructure.Persistence.Configurations;

public sealed class EndpointGroupConfiguration : IEntityTypeConfiguration<EndpointGroup>
{
    public void Configure(EntityTypeBuilder<EndpointGroup> builder)
    {
        builder.ToTable("endpoint_groups", table =>
        {
            table.HasCheckConstraint(
                "CK_EndpointGroups_Name_Length",
                "char_length(trim(name)) BETWEEN 1 AND 80");
            table.HasCheckConstraint(
                "CK_EndpointGroups_Description_Length",
                "description IS NULL OR char_length(description) <= 255");
        });

        builder.HasKey(group => group.Id).HasName("PK_EndpointGroups");

        builder.HasAlternateKey(group => new { group.Id, group.TenantId })
            .HasName("AK_EndpointGroups_Id_Tenant");

        builder.Property(group => group.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(group => group.TenantId)
            .HasColumnName("tenant_id")
            .IsRequired();

        builder.Property(group => group.Name)
            .HasColumnName("name")
            .HasMaxLength(EndpointGroup.MaxNameLength)
            .IsRequired();

        builder.Property(group => group.NormalizedName)
            .HasColumnName("normalized_name")
            .HasMaxLength(EndpointGroup.MaxNameLength)
            .IsRequired();

        builder.Property(group => group.Description)
            .HasColumnName("description")
            .HasMaxLength(EndpointGroup.MaxDescriptionLength);

        builder.Property(group => group.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.Property(group => group.UpdatedAtUtc)
            .HasColumnName("updated_at_utc")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.HasIndex(group => new { group.TenantId, group.NormalizedName })
            .IsUnique()
            .HasDatabaseName("UX_EndpointGroups_Tenant_NormalizedName");

        builder.HasIndex(group => new { group.TenantId, group.Name })
            .HasDatabaseName("IX_EndpointGroups_Tenant_Name");
    }
}
