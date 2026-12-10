using Kotoba.Application.Curriculum;

namespace Kotoba.Application.Media;

public sealed record MediaView(Guid Id, string Kind, string OriginalName, string ContentType, long ByteSize, string Sha256, decimal? DurationSeconds, int? PageCount, DateTime CreatedAt);
public sealed record DocumentInput(Guid AssetId, string? Title, int? PageStart, int? PageEnd, int SortOrder);
public sealed record AudioInput(Guid AssetId, string? Title, string? TranscriptJa, string? TranslationVi, int SortOrder);
public sealed record MediaInput(Guid? Version, DocumentInput[]? Documents, AudioInput[]? Audio);
public sealed record DocumentView(Guid Id, MediaView Asset, string Title, int? PageStart, int? PageEnd, int SortOrder);
public sealed record AudioView(Guid Id, MediaView Asset, string Title, string? TranscriptJa, string? TranslationVi, int SortOrder);
public sealed record LessonMediaView(Guid Version, DocumentView[] Documents, AudioView[] Audio);
public sealed record StoredMedia(string StorageKey, string ContentType, long ByteSize, string Sha256);
public sealed record MediaDownload(Stream Stream, string ContentType, string Name);
public sealed class MediaFileException(string code) : Exception(code) { public string Code { get; } = code; }

public interface IMediaFiles
{
    Task<StoredMedia> SaveAsync(Stream input, string name, string kind, CancellationToken ct);
    Stream? Open(string key);
    void Remove(string key);
}

public interface IMediaStore
{
    Task<CurriculumResult> UploadAsync(CurriculumActor actor, Stream stream, string name, string kind, CancellationToken ct);
    Task<CurriculumResult> MediaListAsync(CurriculumActor actor, CurriculumQuery query, CancellationToken ct);
    Task<CurriculumResult> MediaAsync(CurriculumActor actor, Guid id, bool editorial, bool download, CancellationToken ct);
    Task<CurriculumResult> LessonMediaAsync(Guid id, bool kanji, bool editorial, CancellationToken ct);
    Task<CurriculumResult> SaveLessonMediaAsync(CurriculumActor actor, Guid id, bool kanji, MediaInput input, CancellationToken ct);
}
