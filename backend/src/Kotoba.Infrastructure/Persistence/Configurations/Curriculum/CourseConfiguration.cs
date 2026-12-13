using Kotoba.Domain.Curriculum;
using Kotoba.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kotoba.Infrastructure.Persistence.Configurations.Curriculum;

public sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> b)
    {
        b.ToTable("courses", t =>
        {
            t.HasCheckConstraint("ck_courses_status", "status IN ('Draft', 'Published')");
            t.HasCheckConstraint("ck_courses_level", "jlpt_level IN ('N5', 'N4', 'N3', 'N2', 'N1')");
            t.HasCheckConstraint("ck_courses_kind", "kind IN ('Japanese', 'Kanji')");
            t.HasCheckConstraint("ck_courses_order", "sort_order BETWEEN 0 AND 1000000");
            t.HasCheckConstraint("ck_courses_title", "length(btrim(title)) > 0");
            t.HasCheckConstraint("ck_courses_slug", "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
            t.HasCheckConstraint("ck_courses_publication", "status <> 'Published' OR published_at IS NOT NULL");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.Slug).HasColumnName("slug").HasMaxLength(100).IsRequired();
        b.Property(x => x.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasColumnName("description").HasMaxLength(4000);
        b.Property(x => x.JlptLevel).HasColumnName("jlpt_level").HasMaxLength(2).IsRequired();
        b.Property(x => x.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(20).HasDefaultValue(CourseKind.Japanese);
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.Property(x => x.PublishedAt).HasColumnName("published_at");
        b.Property(x => x.ArchivedAt).HasColumnName("archived_at");
        b.Property(x => x.CreatedBy).HasColumnName("created_by");
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken().ValueGeneratedNever();
        b.HasIndex(x => x.Slug).IsUnique().HasDatabaseName("ux_courses_slug");
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
    }
}
