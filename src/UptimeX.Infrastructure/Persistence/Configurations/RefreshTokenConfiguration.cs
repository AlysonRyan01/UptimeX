using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UptimeX.Domain.Entities;

namespace UptimeX.Infrastructure.Persistence.Configurations;

public sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_tokens");

        builder.HasKey(token => token.Id).HasName("PK_RefreshTokens");

        builder.Property(token => token.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(token => token.SessionId).HasColumnName("session_id").IsRequired();

        builder.Property(token => token.TokenHash)
            .HasColumnName("token_hash")
            .HasColumnType("char(64)")
            .IsRequired();

        builder.Property(token => token.ExpiresAtUtc)
            .HasColumnName("expires_at_utc")
            .HasColumnType("timestamptz")
            .IsRequired();

        // Token de concorrência: duas renovações simultâneas do mesmo token não podem ter sucesso.
        builder.Property(token => token.UsedAtUtc)
            .HasColumnName("used_at_utc")
            .HasColumnType("timestamptz")
            .IsConcurrencyToken();

        builder.Property(token => token.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.HasIndex(token => token.TokenHash)
            .IsUnique()
            .HasDatabaseName("UX_RefreshTokens_TokenHash");

        builder.HasIndex(token => token.SessionId).HasDatabaseName("IX_RefreshTokens_SessionId");
    }
}
