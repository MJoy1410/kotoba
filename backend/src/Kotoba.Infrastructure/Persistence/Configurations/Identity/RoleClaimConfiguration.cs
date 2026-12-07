using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kotoba.Infrastructure.Persistence.Configurations.Identity;

public class RoleClaimConfiguration : IEntityTypeConfiguration<IdentityRoleClaim<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityRoleClaim<Guid>> builder)
    {
        builder.ToTable("role_claims");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id").ValueGeneratedOnAdd();

        builder.Property(x => x.RoleId).HasColumnName("role_id");

        builder.Property(x => x.ClaimType)
            .HasColumnName("claim_type").HasMaxLength(100).IsRequired();

        builder.Property(x => x.ClaimValue)
            .HasColumnName("claim_value").HasMaxLength(200).IsRequired();

        builder.HasIndex(x => new { x.RoleId, x.ClaimType, x.ClaimValue })
            .IsUnique().HasDatabaseName("ux_role_claims_role_type_value");
    }
}