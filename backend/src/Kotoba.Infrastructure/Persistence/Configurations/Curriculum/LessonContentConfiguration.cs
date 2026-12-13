using Kotoba.Domain.Curriculum;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kotoba.Infrastructure.Persistence.Configurations.Curriculum;

public sealed class LessonContentConfiguration : IEntityTypeConfiguration<VocabularyEntry>, IEntityTypeConfiguration<VocabularyExample>,
    IEntityTypeConfiguration<LessonVocabulary>, IEntityTypeConfiguration<GrammarPoint>, IEntityTypeConfiguration<GrammarExample>, IEntityTypeConfiguration<ExampleAnnotation>
{
    public void Configure(EntityTypeBuilder<VocabularyEntry> b)
    {
        b.ToTable("vocabulary_entries", t =>
        {
            t.HasCheckConstraint("ck_vocabulary_level", "jlpt_level IN ('N5', 'N4', 'N3', 'N2', 'N1')");
            t.HasCheckConstraint("ck_vocabulary_required", "length(btrim(surface)) > 0 AND length(btrim(reading)) > 0 AND length(btrim(meaning_vi)) > 0 AND length(btrim(part_of_speech)) > 0");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.Surface).HasColumnName("surface").HasMaxLength(120).IsRequired();
        b.Property(x => x.Reading).HasColumnName("reading").HasMaxLength(200).IsRequired();
        b.Property(x => x.MeaningVi).HasColumnName("meaning_vi").HasMaxLength(4000).IsRequired();
        b.Property(x => x.PartOfSpeech).HasColumnName("part_of_speech").HasMaxLength(40).IsRequired();
        b.Property(x => x.JlptLevel).HasColumnName("jlpt_level").HasMaxLength(2).IsRequired();
        b.Property(x => x.UsageNote).HasColumnName("usage_note").HasMaxLength(4000);
        b.Property(x => x.ArchivedAt).HasColumnName("archived_at");
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken().ValueGeneratedNever();
        b.HasIndex(x => new { x.Surface, x.Reading }).HasDatabaseName("ix_vocabulary_surface_reading");
        b.HasIndex(x => new { x.JlptLevel, x.PartOfSpeech }).HasDatabaseName("ix_vocabulary_level_pos");
    }
    public void Configure(EntityTypeBuilder<VocabularyExample> b)
    {
        b.ToTable("vocabulary_examples", t => t.HasCheckConstraint("ck_vocabulary_example_order", "sort_order BETWEEN 0 AND 1000000"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.VocabularyId).HasColumnName("vocabulary_id");
        b.Property(x => x.SentenceJa).HasColumnName("sentence_ja").HasMaxLength(2000).IsRequired();
        b.Property(x => x.Reading).HasColumnName("reading").HasMaxLength(2000).IsRequired();
        b.Property(x => x.TranslationVi).HasColumnName("translation_vi").HasMaxLength(2000).IsRequired();
        b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.HasIndex(x => new { x.VocabularyId, x.SortOrder }).IsUnique().HasDatabaseName("ux_vocabulary_examples_order");
        b.HasOne<VocabularyEntry>().WithMany().HasForeignKey(x => x.VocabularyId).OnDelete(DeleteBehavior.Restrict);
    }
    public void Configure(EntityTypeBuilder<LessonVocabulary> b)
    {
        b.ToTable("lesson_vocabulary", t => t.HasCheckConstraint("ck_lesson_vocabulary_order", "sort_order BETWEEN 0 AND 1000000"));
        b.HasKey(x => new { x.LessonId, x.VocabularyId });
        b.Property(x => x.LessonId).HasColumnName("lesson_id");
        b.Property(x => x.VocabularyId).HasColumnName("vocabulary_id");
        b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.Property(x => x.Category).HasColumnName("category").HasMaxLength(80);
        b.HasIndex(x => new { x.LessonId, x.SortOrder }).IsUnique().HasDatabaseName("ux_lesson_vocabulary_order");
        b.HasIndex(x => x.VocabularyId).HasDatabaseName("ix_lesson_vocabulary_entry");
        b.HasOne<Lesson>().WithMany().HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<VocabularyEntry>().WithMany().HasForeignKey(x => x.VocabularyId).OnDelete(DeleteBehavior.Restrict);
    }
    public void Configure(EntityTypeBuilder<GrammarPoint> b)
    {
        b.ToTable("grammar_points", t => t.HasCheckConstraint("ck_grammar_order", "sort_order BETWEEN 0 AND 1000000"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.LessonId).HasColumnName("lesson_id");
        b.Property(x => x.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
        b.Property(x => x.Pattern).HasColumnName("pattern").HasMaxLength(2000).IsRequired();
        b.Property(x => x.ExplanationVi).HasColumnName("explanation_vi").HasMaxLength(12000).IsRequired();
        b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.HasIndex(x => new { x.LessonId, x.SortOrder }).IsUnique().HasDatabaseName("ux_grammar_points_order");
        b.HasOne<Lesson>().WithMany().HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.Restrict);
    }
    public void Configure(EntityTypeBuilder<GrammarExample> b)
    {
        b.ToTable("grammar_examples", t => t.HasCheckConstraint("ck_grammar_example_order", "sort_order BETWEEN 0 AND 1000000"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.GrammarPointId).HasColumnName("grammar_point_id");
        b.Property(x => x.SentenceJa).HasColumnName("sentence_ja").HasMaxLength(2000).IsRequired();
        b.Property(x => x.Reading).HasColumnName("reading").HasMaxLength(2000).IsRequired();
        b.Property(x => x.TranslationVi).HasColumnName("translation_vi").HasMaxLength(2000).IsRequired();
        b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.HasIndex(x => new { x.GrammarPointId, x.SortOrder }).IsUnique().HasDatabaseName("ux_grammar_examples_order");
        b.HasOne<GrammarPoint>().WithMany().HasForeignKey(x => x.GrammarPointId).OnDelete(DeleteBehavior.Restrict);
    }
    public void Configure(EntityTypeBuilder<ExampleAnnotation> b)
    {
        b.ToTable("example_annotations", t =>
        {
            t.HasCheckConstraint("ck_annotation_owner", "(vocabulary_example_id IS NOT NULL)::int + (grammar_example_id IS NOT NULL)::int = 1");
            t.HasCheckConstraint("ck_annotation_order", "sort_order BETWEEN 0 AND 199");
            t.HasCheckConstraint("ck_annotation_text", "length(text) > 0");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.VocabularyExampleId).HasColumnName("vocabulary_example_id");
        b.Property(x => x.GrammarExampleId).HasColumnName("grammar_example_id");
        b.Property(x => x.VocabularyId).HasColumnName("vocabulary_id");
        b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.Property(x => x.Text).HasColumnName("text").HasMaxLength(2000).IsRequired();
        b.Property(x => x.Reading).HasColumnName("reading").HasMaxLength(2000);
        b.HasIndex(x => new { x.VocabularyExampleId, x.SortOrder }).IsUnique().HasFilter("vocabulary_example_id IS NOT NULL").HasDatabaseName("ux_annotation_vocabulary_order");
        b.HasIndex(x => new { x.GrammarExampleId, x.SortOrder }).IsUnique().HasFilter("grammar_example_id IS NOT NULL").HasDatabaseName("ux_annotation_grammar_order");
        b.HasOne<VocabularyExample>().WithMany().HasForeignKey(x => x.VocabularyExampleId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<GrammarExample>().WithMany().HasForeignKey(x => x.GrammarExampleId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<VocabularyEntry>().WithMany().HasForeignKey(x => x.VocabularyId).OnDelete(DeleteBehavior.Restrict);
    }
}
