using Kotoba.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kotoba.Infrastructure.Persistence.Configurations.Identity;

public class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.ToTable("users");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(x => x.UserName)
            .HasColumnName("user_name").HasMaxLength(256).IsRequired();

        builder.Property(x => x.NormalizedUserName)
            .HasColumnName("normalized_user_name").HasMaxLength(256).IsRequired();

        builder.Property(x => x.Email)
            .HasColumnName("email").HasMaxLength(256).IsRequired();

        builder.Property(x => x.NormalizedEmail)
            .HasColumnName("normalized_email").HasMaxLength(256).IsRequired();

        builder.Property(x => x.EmailConfirmed)
            .HasColumnName("email_confirmed").HasDefaultValue(false);

        builder.Property(x => x.PasswordHash).HasColumnName("password_hash");
        builder.Property(x => x.SecurityStamp).HasColumnName("security_stamp");

        builder.Property(x => x.ConcurrencyStamp)
            .HasColumnName("concurrency_stamp").IsConcurrencyToken();

        builder.Property(x => x.PhoneNumber).HasColumnName("phone_number");

        builder.Property(x => x.PhoneNumberConfirmed)
            .HasColumnName("phone_number_confirmed").HasDefaultValue(false);

        builder.Property(x => x.TwoFactorEnabled)
            .HasColumnName("two_factor_enabled").HasDefaultValue(false);

        builder.Property(x => x.LockoutEnd)
            .HasColumnName("lockout_end").HasColumnType("timestamp with time zone");

        builder.Property(x => x.LockoutEnabled)
            .HasColumnName("lockout_enabled").HasDefaultValue(true);

        builder.Property(x => x.AccessFailedCount)
            .HasColumnName("access_failed_count").HasDefaultValue(0);

        builder.Property(x => x.DisplayName)
            .HasColumnName("display_name").HasMaxLength(100).IsRequired();

        builder.Property(x => x.TimeZone)
            .HasColumnName("time_zone").HasMaxLength(80)
            .IsRequired().HasDefaultValue("Asia/Bangkok");

        builder.Property(x => x.IsActive)
            .HasColumnName("is_active").HasDefaultValue(true);

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at").HasColumnType("timestamp with time zone");

        builder.Property(x => x.UpdatedAt)
            .HasColumnName("updated_at").HasColumnType("timestamp with time zone");

        builder.HasIndex(x => x.NormalizedUserName)
            .IsUnique().HasDatabaseName("ux_users_normalized_user_name");

        builder.HasIndex(x => x.NormalizedEmail)
            .IsUnique().HasDatabaseName("ux_users_normalized_email");
    }
}