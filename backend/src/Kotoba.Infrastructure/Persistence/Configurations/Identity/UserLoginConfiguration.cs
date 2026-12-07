using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kotoba.Infrastructure.Persistence.Configurations.Identity;

public class UserLoginConfiguration : IEntityTypeConfiguration<IdentityUserLogin<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserLogin<Guid>> builder)
    {
        builder.ToTable("user_logins");

        builder.HasKey(x => new { x.LoginProvider, x.ProviderKey });

        builder.Property(x => x.LoginProvider)
            .HasColumnName("login_provider").HasMaxLength(128).IsRequired();

        builder.Property(x => x.ProviderKey)
            .HasColumnName("provider_key").HasMaxLength(128).IsRequired();

        builder.Property(x => x.ProviderDisplayName)
            .HasColumnName("provider_display_name");

        builder.Property(x => x.UserId).HasColumnName("user_id");
    }
}