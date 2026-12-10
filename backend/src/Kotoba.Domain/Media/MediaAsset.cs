namespace Kotoba.Domain.Media;

public sealed class MediaAsset
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Kind { get; set; } = "";
    public string StorageKey { get; set; } = "";
    public string OriginalName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long ByteSize { get; set; }
    public string Sha256 { get; set; } = "";
    public decimal? DurationSeconds { get; set; }
    public int? PageCount { get; set; }
    public Guid UploadedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ArchivedAt { get; set; }
}

public sealed class DocumentAttachment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? LessonId { get; set; }
    public Guid? KanjiLessonId { get; set; }
    public Guid AssetId { get; set; }
    public string Title { get; set; } = "";
    public int? PageStart { get; set; }
    public int? PageEnd { get; set; }
    public int SortOrder { get; set; }
}

public sealed class LessonAudioTrack
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LessonId { get; set; }
    public Guid AssetId { get; set; }
    public string Title { get; set; } = "";
    public string? TranscriptJa { get; set; }
    public string? TranslationVi { get; set; }
    public int SortOrder { get; set; }
}
