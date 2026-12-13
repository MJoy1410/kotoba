using Kotoba.Domain.Kanji;
using Kotoba.Domain.Curriculum;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kotoba.Infrastructure.Persistence.Configurations.Kanji;

public sealed class KanjiCharacterConfiguration : IEntityTypeConfiguration<KanjiCharacter>
{
    public void Configure(EntityTypeBuilder<KanjiCharacter> b)
    {
        b.ToTable("kanji_characters", t =>
        {
            t.HasCheckConstraint("ck_kanji_level", "jlpt_level IN ('N5', 'N4', 'N3', 'N2', 'N1')");
            t.HasCheckConstraint("ck_kanji_strokes", "stroke_count IS NULL OR stroke_count BETWEEN 1 AND 64");
            t.HasCheckConstraint("ck_kanji_character", "char_length(character) = 1");
            t.HasCheckConstraint("ck_kanji_text", "length(btrim(han_viet)) > 0 AND length(btrim(meaning_vi)) > 0");
            t.HasCheckConstraint("ck_kanji_readings", "cardinality(on_readings) <= 20 AND cardinality(kun_readings) <= 20");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.Character).HasColumnName("character").HasMaxLength(8).IsRequired();
        b.Property(x => x.HanViet).HasColumnName("han_viet").HasMaxLength(100).IsRequired();
        b.Property(x => x.MeaningVi).HasColumnName("meaning_vi").HasMaxLength(4000).IsRequired();
        b.Property(x => x.OnReadings).HasColumnName("on_readings").HasColumnType("text[]").IsRequired();
        b.Property(x => x.KunReadings).HasColumnName("kun_readings").HasColumnType("text[]").IsRequired();
        b.Property(x => x.StrokeCount).HasColumnName("stroke_count");
        b.Property(x => x.Mnemonic).HasColumnName("mnemonic").HasMaxLength(4000);
        b.Property(x => x.JlptLevel).HasColumnName("jlpt_level").HasMaxLength(2).IsRequired();
        b.Property(x => x.ArchivedAt).HasColumnName("archived_at");
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken().ValueGeneratedNever();
        b.HasIndex(x => x.Character).IsUnique().HasDatabaseName("ux_kanji_characters_character");
    }
}

public sealed class KanjiLessonConfiguration : IEntityTypeConfiguration<KanjiLesson>
{
    public void Configure(EntityTypeBuilder<KanjiLesson> b)
    {
        b.ToTable("kanji_lessons", t =>
        {
            t.HasCheckConstraint("ck_kanji_lessons_status", "status IN ('Draft', 'Published')");
            t.HasCheckConstraint("ck_kanji_lessons_order", "sort_order BETWEEN 0 AND 1000000");
            t.HasCheckConstraint("ck_kanji_lessons_title", "length(btrim(title)) > 0");
            t.HasCheckConstraint("ck_kanji_lessons_slug", "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
            t.HasCheckConstraint("ck_kanji_lessons_publication", "status <> 'Published' OR published_at IS NOT NULL");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.CourseId).HasColumnName("course_id");
        b.Property(x => x.Slug).HasColumnName("slug").HasMaxLength(100).IsRequired();
        b.Property(x => x.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasColumnName("description").HasMaxLength(4000);
        b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.PublishedAt).HasColumnName("published_at");
        b.Property(x => x.ArchivedAt).HasColumnName("archived_at");
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken().ValueGeneratedNever();
        b.HasIndex(x => new { x.CourseId, x.Slug }).IsUnique().HasDatabaseName("ux_kanji_lessons_course_slug");
        b.HasIndex(x => new { x.CourseId, x.Status, x.SortOrder });
        b.HasOne<Course>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class VocabularyKanjiConfiguration : IEntityTypeConfiguration<VocabularyKanji>
{
    public void Configure(EntityTypeBuilder<VocabularyKanji> b)
    {
        b.ToTable("vocabulary_kanji");
        b.HasKey(x => new { x.VocabularyId, x.KanjiId });
        b.Property(x => x.VocabularyId).HasColumnName("vocabulary_id");
        b.Property(x => x.KanjiId).HasColumnName("kanji_id");
        b.HasIndex(x => x.KanjiId);
        b.HasOne<VocabularyEntry>().WithMany().HasForeignKey(x => x.VocabularyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<KanjiCharacter>().WithMany().HasForeignKey(x => x.KanjiId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class KanjiLessonItemConfiguration : IEntityTypeConfiguration<KanjiLessonItem>
{
    public void Configure(EntityTypeBuilder<KanjiLessonItem> b)
    {
        b.ToTable("kanji_lesson_items", t => t.HasCheckConstraint("ck_kanji_lesson_items_order", "sort_order BETWEEN 0 AND 1000000"));
        b.HasKey(x => new { x.KanjiLessonId, x.KanjiId });
        b.Property(x => x.KanjiLessonId).HasColumnName("kanji_lesson_id");
        b.Property(x => x.KanjiId).HasColumnName("kanji_id");
        b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.HasIndex(x => new { x.KanjiLessonId, x.SortOrder }).IsUnique().HasDatabaseName("ux_kanji_lesson_items_order");
        b.HasIndex(x => x.KanjiId);
        b.HasOne<KanjiLesson>().WithMany().HasForeignKey(x => x.KanjiLessonId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<KanjiCharacter>().WithMany().HasForeignKey(x => x.KanjiId).OnDelete(DeleteBehavior.Restrict);
    }
}
