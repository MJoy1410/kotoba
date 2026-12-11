using Kotoba.Application.Curriculum;

namespace Kotoba.Application.Learning;

public sealed record ProgressInput(Guid? Version, string? Action, string? LastSection = null, string? Section = null, bool? Completed = null);
public sealed record NoteInput(Guid? Version, string? Body);
public sealed record ProgressView(DateTime StartedAt, DateTime LastStudiedAt, string? LastSection, DateTime? CompletedAt, Guid Version);
public sealed record NoteView(string Body, DateTime CreatedAt, DateTime UpdatedAt, Guid Version);
public sealed record LearningSectionView(string Key, string Title, bool Completed);
public sealed record CourseProgressView(Guid CourseId, int TotalLessons, int CompletedLessons, decimal Percent);
public sealed record PersonalLearningView(ProgressView? Progress, NoteView? Note, LearningSectionView[] Sections, decimal Percent, CourseProgressView Course);
public interface IPersonalLearningStore
{
    Task<CurriculumResult> CourseProgressAsync(CurriculumActor actor, Guid courseId, CancellationToken ct);
    Task<CurriculumResult> PersonalAsync(CurriculumActor actor, Guid id, bool kanji, CancellationToken ct);
    Task<CurriculumResult> ProgressAsync(CurriculumActor actor, Guid id, bool kanji, ProgressInput input, CancellationToken ct);
    Task<CurriculumResult> NoteAsync(CurriculumActor actor, Guid id, NoteInput input, CancellationToken ct, bool kanji = false);
}
public sealed class PersonalLearningUseCases(IPersonalLearningStore store)
{
    public Task<CurriculumResult> CourseAsync(CurriculumActor actor, Guid courseId, CancellationToken ct) => store.CourseProgressAsync(actor, courseId, ct);
    public Task<CurriculumResult> ReadAsync(CurriculumActor actor, Guid id, bool kanji, CancellationToken ct) => store.PersonalAsync(actor, id, kanji, ct);
    public Task<CurriculumResult> ProgressAsync(CurriculumActor actor, Guid id, bool kanji, ProgressInput input, CancellationToken ct)
        => input.Version == Guid.Empty || input.Action is not ("study" or "complete" or "reopen" or "section")
            || input.LastSection is not (null or "words" or "grammar" or "media") || kanji && input.LastSection is not null
            || (input.Action == "section" ? input.Section is not ("words" or "grammar" or "reading" or "listening" or "characters" or "compounds" or "examples" or "content") || input.Completed is null : input.Section is not null || input.Completed is not null)
            ? Task.FromResult(Invalid()) : store.ProgressAsync(actor, id, kanji, input, ct);
    public Task<CurriculumResult> NoteAsync(CurriculumActor actor, Guid id, NoteInput input, CancellationToken ct, bool kanji = false)
        => input.Version == Guid.Empty || input.Body is null || input.Body.Length > 10000 || input.Body.Contains('\0')
            ? Task.FromResult(Invalid()) : store.NoteAsync(actor, id, input, ct, kanji);
    private static CurriculumResult Invalid() => new(Error: "validation_failed", Errors: new Dictionary<string, string[]> { ["personal"] = ["Invalid progress or note input."] });
}
