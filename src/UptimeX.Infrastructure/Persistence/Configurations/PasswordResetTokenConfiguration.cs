using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UptimeX.Domain.Entities;

namespace UptimeX.Infrastructure.Persistence.Configurations;

public sealed class PasswordResetTokenConfiguration : IEntityTypeConfiguration<PasswordResetToken>
{
    public void Configure(EntityTypeBuilder<PasswordResetToken> builder)
    {
        builder.ToTable("password_reset_tokens");

        builder.HasKey(token => token.Id).HasName("PK_PasswordResetTokens");

        builder.Property(token => token.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(token => token.UserId).HasColumnName("user_id").IsRequired();

        builder.Property(token => token.TokenHash)
            .HasColumnName("token_hash")
            .HasColumnType("char(64)")
            .IsRequired();

        builder.Property(token => token.ExpiresAtUtc)
            .HasColumnName("expires_at_utc")
            .HasColumnType("timestamptz")
            .IsRequired();

        // Token de concorrência: um link de uso único só pode ser consumido uma vez.
        builder.Property(token => token.ConsumedAtUtc)
            .HasColumnName("consumed_at_utc")
            .HasColumnType("timestamptz")
            .IsConcurrencyToken();

        builder.Property(token => token.InvalidatedAtUtc)
            .HasColumnName("invalidated_at_utc")
            .HasColumnType("timestamptz");

        builder.Property(token => token.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.HasIndex(token => token.TokenHash)
            .IsUnique()
            .HasDatabaseName("UX_PasswordResetTokens_TokenHash");

        builder.HasIndex(token => token.UserId).HasDatabaseName("IX_PasswordResetTokens_UserId");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(token => token.UserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_PasswordResetTokens_Users");
    }
}
