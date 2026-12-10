using Kotoba.Domain.Curriculum;
using Kotoba.Domain.Kanji;
using Kotoba.Domain.Media;
using Kotoba.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kotoba.Infrastructure.Persistence.Configurations.Media;

public sealed class MediaAssetConfiguration : IEntityTypeConfiguration<MediaAsset>
{
    public void Configure(EntityTypeBuilder<MediaAsset> b)
    {
        b.ToTable("media_assets", t => { t.HasCheckConstraint("ck_media_kind", "kind IN ('Pdf','Audio','ImportFile')"); t.HasCheckConstraint("ck_media_size", "byte_size > 0 AND byte_size <= 52428800"); });
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(20).IsRequired();
        b.Property(x => x.StorageKey).HasColumnName("storage_key").HasMaxLength(500).IsRequired();
        b.HasIndex(x => x.StorageKey).IsUnique();
        b.Property(x => x.OriginalName).HasColumnName("original_name").HasMaxLength(255).IsRequired();
        b.Property(x => x.ContentType).HasColumnName("content_type").HasMaxLength(120).IsRequired();
        b.Property(x => x.ByteSize).HasColumnName("byte_size"); b.Property(x => x.Sha256).HasColumnName("sha256").HasMaxLength(64).IsRequired();
        b.Property(x => x.DurationSeconds).HasColumnName("duration_seconds").HasPrecision(10, 3); b.Property(x => x.PageCount).HasColumnName("page_count");
        b.Property(x => x.UploadedBy).HasColumnName("uploaded_by"); b.Property(x => x.CreatedAt).HasColumnName("created_at"); b.Property(x => x.ArchivedAt).HasColumnName("archived_at");
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UploadedBy).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class DocumentAttachmentConfiguration : IEntityTypeConfiguration<DocumentAttachment>
{
    public void Configure(EntityTypeBuilder<DocumentAttachment> b)
    {
        b.ToTable("document_attachments", t => { t.HasCheckConstraint("ck_document_owner", "(lesson_id IS NOT NULL)::int + (kanji_lesson_id IS NOT NULL)::int = 1"); t.HasCheckConstraint("ck_document_pages", "(page_start IS NULL AND page_end IS NULL) OR (page_start IS NOT NULL AND page_end IS NOT NULL AND page_start >= 1 AND page_end >= page_start)"); t.HasCheckConstraint("ck_document_order", "sort_order BETWEEN 0 AND 1000000"); });
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.LessonId).HasColumnName("lesson_id"); b.Property(x => x.KanjiLessonId).HasColumnName("kanji_lesson_id"); b.Property(x => x.AssetId).HasColumnName("asset_id");
        b.Property(x => x.Title).HasColumnName("title").HasMaxLength(200).IsRequired(); b.Property(x => x.PageStart).HasColumnName("page_start"); b.Property(x => x.PageEnd).HasColumnName("page_end"); b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.HasIndex(x => new { x.LessonId, x.SortOrder }).IsUnique().HasFilter("lesson_id IS NOT NULL"); b.HasIndex(x => new { x.KanjiLessonId, x.SortOrder }).IsUnique().HasFilter("kanji_lesson_id IS NOT NULL");
        b.HasOne<Lesson>().WithMany().HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<KanjiLesson>().WithMany().HasForeignKey(x => x.KanjiLessonId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MediaAsset>().WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class LessonAudioTrackConfiguration : IEntityTypeConfiguration<LessonAudioTrack>
{
    public void Configure(EntityTypeBuilder<LessonAudioTrack> b)
    {
        b.ToTable("lesson_audio_tracks", t => t.HasCheckConstraint("ck_audio_order", "sort_order BETWEEN 0 AND 1000000"));
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.LessonId).HasColumnName("lesson_id"); b.Property(x => x.AssetId).HasColumnName("asset_id"); b.Property(x => x.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
        b.Property(x => x.TranscriptJa).HasColumnName("transcript_ja").HasMaxLength(20000); b.Property(x => x.TranslationVi).HasColumnName("translation_vi").HasMaxLength(20000); b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.HasIndex(x => new { x.LessonId, x.SortOrder }).IsUnique();
        b.HasOne<Lesson>().WithMany().HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.Restrict); b.HasOne<MediaAsset>().WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
    }
}
