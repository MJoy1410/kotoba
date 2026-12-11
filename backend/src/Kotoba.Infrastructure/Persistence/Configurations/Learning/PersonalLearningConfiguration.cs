using Kotoba.Domain.Learning;
using Kotoba.Domain.Curriculum;
using Kotoba.Domain.Kanji;
using Kotoba.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kotoba.Infrastructure.Persistence.Configurations.Learning;

public sealed class UserLessonProgressConfiguration : IEntityTypeConfiguration<UserLessonProgress>
{
    public void Configure(EntityTypeBuilder<UserLessonProgress> b)
    {
        b.ToTable("user_lesson_progress", t =>
        {
            t.HasCheckConstraint("ck_user_lesson_progress_dates", "last_studied_at >= started_at AND (completed_at IS NULL OR completed_at >= started_at)");
            t.HasCheckConstraint("ck_user_lesson_progress_section", "last_section IS NULL OR last_section IN ('words', 'grammar', 'media')");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.LessonId).HasColumnName("lesson_id");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken().ValueGeneratedNever();
        b.HasIndex(x => new { x.UserId, x.LessonId }).IsUnique();
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Lesson>().WithMany().HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.CompletedSections).HasColumnName("completed_sections").HasDefaultValueSql("ARRAY[]::text[]").IsRequired();
        b.Property(x => x.StartedAt).HasColumnName("started_at");
        b.Property(x => x.LastStudiedAt).HasColumnName("last_studied_at");
        b.Property(x => x.CompletedAt).HasColumnName("completed_at");
        b.Property(x => x.LastSection).HasColumnName("last_section").HasMaxLength(30);
        b.HasIndex(x => new { x.UserId, x.LastStudiedAt });
    }
}

public sealed class UserKanjiLessonProgressConfiguration : IEntityTypeConfiguration<UserKanjiLessonProgress>
{
    public void Configure(EntityTypeBuilder<UserKanjiLessonProgress> b)
    {
        b.ToTable("user_kanji_lesson_progress", t =>
        {
            t.HasCheckConstraint("ck_user_kanji_lesson_progress_dates", "last_studied_at >= started_at AND (completed_at IS NULL OR completed_at >= started_at)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.KanjiLessonId).HasColumnName("kanji_lesson_id");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken().ValueGeneratedNever();
        b.HasIndex(x => new { x.UserId, x.KanjiLessonId }).IsUnique();
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<KanjiLesson>().WithMany().HasForeignKey(x => x.KanjiLessonId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.CompletedSections).HasColumnName("completed_sections").HasDefaultValueSql("ARRAY[]::text[]").IsRequired();
        b.Property(x => x.StartedAt).HasColumnName("started_at");
        b.Property(x => x.LastStudiedAt).HasColumnName("last_studied_at");
        b.Property(x => x.CompletedAt).HasColumnName("completed_at");
        b.HasIndex(x => new { x.UserId, x.LastStudiedAt });
    }
}

public sealed class UserLessonNoteConfiguration : IEntityTypeConfiguration<UserLessonNote>
{
    public void Configure(EntityTypeBuilder<UserLessonNote> b)
    {
        b.ToTable("user_lesson_notes", t =>
        {
            t.HasCheckConstraint("ck_user_lesson_notes_body", "length(body) <= 10000");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.LessonId).HasColumnName("lesson_id");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken().ValueGeneratedNever();
        b.HasIndex(x => new { x.UserId, x.LessonId }).IsUnique();
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Lesson>().WithMany().HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.Body).HasColumnName("body").IsRequired();
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
    }
}

public sealed class UserKanjiLessonNoteConfiguration : IEntityTypeConfiguration<UserKanjiLessonNote>
{
    public void Configure(EntityTypeBuilder<UserKanjiLessonNote> b)
    {
        b.ToTable("user_kanji_lesson_notes", t =>
        {
            t.HasCheckConstraint("ck_user_kanji_lesson_notes_body", "length(body) <= 10000");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.KanjiLessonId).HasColumnName("kanji_lesson_id");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken().ValueGeneratedNever();
        b.HasIndex(x => new { x.UserId, x.KanjiLessonId }).IsUnique();
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<KanjiLesson>().WithMany().HasForeignKey(x => x.KanjiLessonId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.Body).HasColumnName("body").IsRequired();
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
    }
}
