using Kotoba.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Kotoba.Infrastructure.Persistence;

public class KotobaDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    public KotobaDbContext(DbContextOptions<KotobaDbContext> options) : base(options)
    {
    }

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Kotoba.Domain.Curriculum.Course> Courses => Set<Kotoba.Domain.Curriculum.Course>();
    public DbSet<Kotoba.Domain.Curriculum.Lesson> Lessons => Set<Kotoba.Domain.Curriculum.Lesson>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Ignore<IdentityUserClaim<Guid>>();
        modelBuilder.Ignore<IdentityUserPasskey<Guid>>();

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(KotobaDbContext).Assembly);
    }
}
