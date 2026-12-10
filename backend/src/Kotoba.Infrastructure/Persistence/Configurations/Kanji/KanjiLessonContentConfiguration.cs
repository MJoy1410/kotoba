using Kotoba.Domain.Curriculum;
using Kotoba.Domain.Kanji;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kotoba.Infrastructure.Persistence.Configurations.Kanji;

public sealed class KanjiLessonVocabularyConfiguration : IEntityTypeConfiguration<KanjiLessonVocabulary>
{
    public void Configure(EntityTypeBuilder<KanjiLessonVocabulary> b)
    {
        b.ToTable("kanji_lesson_vocabulary", t => t.HasCheckConstraint("ck_kanji_lesson_vocabulary_order", "sort_order BETWEEN 0 AND 1000000"));
        b.HasKey(x => new { x.KanjiLessonId, x.KanjiId, x.VocabularyId });
        b.Property(x => x.KanjiLessonId).HasColumnName("kanji_lesson_id");
        b.Property(x => x.KanjiId).HasColumnName("kanji_id");
        b.Property(x => x.VocabularyId).HasColumnName("vocabulary_id");
        b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.Property(x => x.Category).HasColumnName("category").HasMaxLength(80);
        b.HasIndex(x => new { x.KanjiLessonId, x.KanjiId, x.SortOrder }).IsUnique().HasDatabaseName("ux_kanji_lesson_vocabulary_order");
        b.HasIndex(x => x.VocabularyId);
        b.HasOne<KanjiLessonItem>().WithMany().HasForeignKey(x => new { x.KanjiLessonId, x.KanjiId }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<VocabularyEntry>().WithMany().HasForeignKey(x => x.VocabularyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class KanjiLessonExampleConfiguration : IEntityTypeConfiguration<KanjiLessonExample>
{
    public void Configure(EntityTypeBuilder<KanjiLessonExample> b)
    {
        b.ToTable("kanji_lesson_examples", t =>
        {
            t.HasCheckConstraint("ck_kanji_lesson_examples_order", "sort_order BETWEEN 0 AND 1000000");
            t.HasCheckConstraint("ck_kanji_lesson_examples_text", "length(btrim(sentence_ja)) > 0 AND length(btrim(reading)) > 0 AND length(btrim(translation_vi)) > 0");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.KanjiLessonId).HasColumnName("kanji_lesson_id");
        b.Property(x => x.KanjiId).HasColumnName("kanji_id");
        b.Property(x => x.SentenceJa).HasColumnName("sentence_ja").HasMaxLength(2000).IsRequired();
        b.Property(x => x.Reading).HasColumnName("reading").HasMaxLength(2000).IsRequired();
        b.Property(x => x.TranslationVi).HasColumnName("translation_vi").HasMaxLength(2000).IsRequired();
        b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.HasIndex(x => new { x.KanjiLessonId, x.KanjiId, x.SortOrder }).IsUnique().HasDatabaseName("ux_kanji_lesson_examples_order");
        b.HasOne<KanjiLessonItem>().WithMany().HasForeignKey(x => new { x.KanjiLessonId, x.KanjiId }).OnDelete(DeleteBehavior.Cascade);
    }
}
