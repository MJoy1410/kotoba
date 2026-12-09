using Kotoba.Domain.Curriculum;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kotoba.Infrastructure.Persistence.Configurations.Curriculum;

public sealed class LessonConfiguration : IEntityTypeConfiguration<Lesson>
{
    public void Configure(EntityTypeBuilder<Lesson> b)
    {
        b.ToTable("lessons", t =>
        {
            t.HasCheckConstraint("ck_lessons_status", "status IN ('Draft', 'Published')");
            t.HasCheckConstraint("ck_lessons_order", "sort_order BETWEEN 0 AND 1000000");
            t.HasCheckConstraint("ck_lessons_title", "length(btrim(title)) > 0");
            t.HasCheckConstraint("ck_lessons_slug", "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
            t.HasCheckConstraint("ck_lessons_publication", "status <> 'Published' OR published_at IS NOT NULL");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.CourseId).HasColumnName("course_id");
        b.Property(x => x.Slug).HasColumnName("slug").HasMaxLength(100).IsRequired();
        b.Property(x => x.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
        b.Property(x => x.Summary).HasColumnName("summary").HasMaxLength(2000);
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.Property(x => x.PublishedAt).HasColumnName("published_at");
        b.Property(x => x.ArchivedAt).HasColumnName("archived_at");
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken().ValueGeneratedNever();
        b.HasIndex(x => new { x.CourseId, x.Slug }).IsUnique().HasDatabaseName("ux_lessons_course_slug");
        b.HasIndex(x => new { x.CourseId, x.Status, x.SortOrder }).HasDatabaseName("ix_lessons_course_status_order");
        b.HasOne<Course>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
    }
}
