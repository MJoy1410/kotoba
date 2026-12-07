using Kotoba.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kotoba.Infrastructure.Persistence.Configurations.Identity;

public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_tokens", table =>
        {
            table.HasCheckConstraint(
                "ck_refresh_tokens_expiry",
                "expires_at > created_at");

            table.HasCheckConstraint(
                "ck_refresh_tokens_replacement",
                "replaced_by_id IS NULL OR replaced_by_id <> id");

            table.HasCheckConstraint(
                "ck_refresh_tokens_used_at",
                "used_at IS NULL OR used_at >= created_at");

            table.HasCheckConstraint(
                "ck_refresh_tokens_revoked_at",
                "revoked_at IS NULL OR revoked_at >= created_at");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id").ValueGeneratedNever();

        builder.Property(x => x.UserId).HasColumnName("user_id");

        builder.Property(x => x.TokenHash)
            .HasColumnName("token_hash").HasColumnType("char(64)").IsRequired();

        builder.Property(x => x.FamilyId).HasColumnName("family_id");

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at").HasColumnType("timestamp with time zone");

        builder.Property(x => x.ExpiresAt)
            .HasColumnName("expires_at").HasColumnType("timestamp with time zone");

        builder.Property(x => x.UsedAt)
            .HasColumnName("used_at").HasColumnType("timestamp with time zone");

        builder.Property(x => x.RevokedAt)
            .HasColumnName("revoked_at").HasColumnType("timestamp with time zone");

        builder.Property(x => x.RevokedReason)
            .HasColumnName("revoked_reason").HasMaxLength(80);

        builder.Property(x => x.ReplacedById).HasColumnName("replaced_by_id");

        builder.Property(x => x.Version)
            .HasColumnName("version").IsConcurrencyToken().ValueGeneratedNever();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<RefreshToken>()
            .WithOne()
            .HasForeignKey<RefreshToken>(x => x.ReplacedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.TokenHash)
            .IsUnique().HasDatabaseName("ux_refresh_tokens_token_hash");

        builder.HasIndex(x => x.ReplacedById)
            .IsUnique().HasDatabaseName("ux_refresh_tokens_replaced_by_id");

        builder.HasIndex(x => new { x.UserId, x.FamilyId })
            .HasDatabaseName("ix_refresh_tokens_user_family");

        builder.HasIndex(x => x.ExpiresAt)
            .HasDatabaseName("ix_refresh_tokens_expires_at");
    }
}