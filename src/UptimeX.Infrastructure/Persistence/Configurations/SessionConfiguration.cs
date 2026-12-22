using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UptimeX.Domain.Entities;

namespace UptimeX.Infrastructure.Persistence.Configurations;

public sealed class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> builder)
    {
        builder.ToTable("sessions");

        builder.HasKey(session => session.Id).HasName("PK_Sessions");

        builder.Property(session => session.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(session => session.UserId).HasColumnName("user_id").IsRequired();

        builder.Property(session => session.ExpiresAtUtc)
            .HasColumnName("expires_at_utc")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.Property(session => session.RevokedAtUtc)
            .HasColumnName("revoked_at_utc")
            .HasColumnType("timestamptz");

        builder.Property(session => session.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.HasIndex(session => session.UserId).HasDatabaseName("IX_Sessions_UserId");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(session => session.UserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Sessions_Users");

        builder.HasMany(session => session.RefreshTokens)
            .WithOne()
            .HasForeignKey(token => token.SessionId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_RefreshTokens_Sessions");

        builder.Metadata
            .FindNavigation(nameof(Session.RefreshTokens))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);
    }
}
