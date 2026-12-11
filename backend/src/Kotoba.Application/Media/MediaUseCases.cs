using Kotoba.Application.Curriculum;

namespace Kotoba.Application.Media;

public sealed class MediaUseCases(IMediaStore store)
{
    public Task<CurriculumResult> UploadAsync(CurriculumActor actor, Stream stream, string? name, string? kind, CancellationToken ct)
    {
        if (kind is not ("Pdf" or "Audio" or "ImportFile") || string.IsNullOrWhiteSpace(name) || name.Length > 255 || name.Any(c => char.IsControl(c) || c is '/' or '\\' or ':'))
            return Task.FromResult(Invalid());
        return store.UploadAsync(actor, stream, name.Trim(), kind, ct);
    }
    public Task<CurriculumResult> ListAsync(CurriculumActor actor, CurriculumQuery query, CancellationToken ct)
        => query.Page is < 1 or > 100000 || query.PageSize is < 1 or > 100 || query.Kind is not (null or "Pdf" or "Audio" or "ImportFile") ? Task.FromResult(Invalid()) : store.MediaListAsync(actor, query, ct);
    public Task<CurriculumResult> ReadAsync(CurriculumActor actor, Guid id, bool editorial, bool download, CancellationToken ct) => store.MediaAsync(actor, id, editorial, download, ct);
    public Task<CurriculumResult> LessonAsync(Guid id, bool kanji, bool editorial, CancellationToken ct) => store.LessonMediaAsync(id, kanji, editorial, ct);
    public Task<CurriculumResult> SaveAsync(CurriculumActor actor, Guid id, bool kanji, MediaInput input, CancellationToken ct)
    {
        if (input.Version is null || input.Version == Guid.Empty || input.Documents is null || input.Audio is null || input.Documents.Length > 20 || input.Audio.Length > 50 || kanji && input.Audio.Length > 0) return Task.FromResult(Invalid());
        var documents = input.Documents; var audio = input.Audio;
        if (documents.Any(d => d is null || d.AssetId == Guid.Empty || !Text(d.Title, 200) || d.SortOrder is < 0 or > 1000000 || d.PageStart.HasValue != d.PageEnd.HasValue || d.PageStart is <= 0 || d.PageEnd < d.PageStart)
            || audio.Any(a => a is null || a.AssetId == Guid.Empty || !Text(a.Title, 200) || a.SortOrder is < 0 or > 1000000 || a.TranscriptJa?.Length > 20000 || a.TranslationVi?.Length > 20000)
            || documents.Select(d => d.SortOrder).Distinct().Count() != documents.Length || audio.Select(a => a.SortOrder).Distinct().Count() != audio.Length) return Task.FromResult(Invalid());
        return store.SaveLessonMediaAsync(actor, id, kanji, input, ct);
    }
    private static bool Text(string? text, int max) => !string.IsNullOrWhiteSpace(text) && text.Length <= max;
    private static CurriculumResult Invalid() => new(Error: "validation_failed", Errors: new Dictionary<string, string[]> { ["media"] = ["Invalid file or media input."] });
}
