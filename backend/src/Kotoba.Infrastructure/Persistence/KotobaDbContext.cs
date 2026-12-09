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
    public DbSet<Kotoba.Domain.Curriculum.VocabularyEntry> VocabularyEntries => Set<Kotoba.Domain.Curriculum.VocabularyEntry>();
    public DbSet<Kotoba.Domain.Curriculum.VocabularyExample> VocabularyExamples => Set<Kotoba.Domain.Curriculum.VocabularyExample>();
    public DbSet<Kotoba.Domain.Curriculum.LessonVocabulary> LessonVocabulary => Set<Kotoba.Domain.Curriculum.LessonVocabulary>();
    public DbSet<Kotoba.Domain.Curriculum.GrammarPoint> GrammarPoints => Set<Kotoba.Domain.Curriculum.GrammarPoint>();
    public DbSet<Kotoba.Domain.Curriculum.GrammarExample> GrammarExamples => Set<Kotoba.Domain.Curriculum.GrammarExample>();
    public DbSet<Kotoba.Domain.Curriculum.ExampleAnnotation> ExampleAnnotations => Set<Kotoba.Domain.Curriculum.ExampleAnnotation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Ignore<IdentityUserClaim<Guid>>();
        modelBuilder.Ignore<IdentityUserPasskey<Guid>>();

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(KotobaDbContext).Assembly);
    }
}
