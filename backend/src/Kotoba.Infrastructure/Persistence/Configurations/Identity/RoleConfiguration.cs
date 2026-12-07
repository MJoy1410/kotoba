using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kotoba.Infrastructure.Persistence.Configurations.Identity;

public class RoleConfiguration : IEntityTypeConfiguration<IdentityRole<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityRole<Guid>> builder)
    {
        builder.ToTable("roles");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(x => x.Name)
            .HasColumnName("name").HasMaxLength(256);

        builder.Property(x => x.NormalizedName)
            .HasColumnName("normalized_name").HasMaxLength(256);

        builder.Property(x => x.ConcurrencyStamp)
            .HasColumnName("concurrency_stamp").IsConcurrencyToken();

        builder.HasIndex(x => x.NormalizedName)
            .IsUnique().HasDatabaseName("ux_roles_normalized_name");
    }
}