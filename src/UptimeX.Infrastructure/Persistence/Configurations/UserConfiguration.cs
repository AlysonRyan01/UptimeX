using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UptimeX.Domain.Entities;

namespace UptimeX.Infrastructure.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users", table =>
        {
            table.HasCheckConstraint(
                "CK_Users_Name_Length",
                "char_length(trim(name)) BETWEEN 1 AND 100");
            table.HasCheckConstraint(
                "CK_Users_WhatsAppNumber_Format",
                "whatsapp_number ~ '^[0-9]{8,15}$'");
        });

        builder.HasKey(user => user.Id).HasName("PK_Users");

        builder.Property(user => user.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(user => user.OrganizationId).HasColumnName("organization_id").IsRequired();

        builder.Property(user => user.Name)
            .HasColumnName("name")
            .HasMaxLength(User.MaxNameLength)
            .IsRequired();

        builder.Property(user => user.Email)
            .HasColumnName("email")
            .HasMaxLength(User.MaxEmailLength)
            .IsRequired();

        builder.Property(user => user.NormalizedEmail)
            .HasColumnName("normalized_email")
            .HasMaxLength(User.MaxEmailLength)
            .IsRequired();

        builder.Property(user => user.WhatsAppNumber)
            .HasColumnName("whatsapp_number")
            .HasMaxLength(User.MaxWhatsAppDigits)
            .IsRequired();

        builder.Property(user => user.PasswordHash)
            .HasColumnName("password_hash")
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(user => user.IsActive).HasColumnName("is_active").IsRequired();

        builder.Property(user => user.FailedLoginCount)
            .HasColumnName("failed_login_count")
            .IsRequired();

        builder.Property(user => user.LockoutEndUtc)
            .HasColumnName("lockout_end_utc")
            .HasColumnType("timestamptz");

        builder.Property(user => user.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.Property(user => user.UpdatedAtUtc)
            .HasColumnName("updated_at_utc")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.HasIndex(user => user.NormalizedEmail)
            .IsUnique()
            .HasDatabaseName("UX_Users_NormalizedEmail");

        builder.HasIndex(user => user.OrganizationId).HasDatabaseName("IX_Users_OrganizationId");

        builder.HasOne<Organization>()
            .WithMany()
            .HasForeignKey(user => user.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Users_Organizations");
    }
}
