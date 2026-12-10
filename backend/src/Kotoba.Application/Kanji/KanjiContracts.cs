using Kotoba.Application.Curriculum;

namespace Kotoba.Application.Kanji;

public sealed record KanjiInput(string? Character, string? HanViet, string? MeaningVi, string[]? OnReadings,
    string[]? KunReadings, int? StrokeCount, string? Mnemonic, string? JlptLevel, Guid? Version = null);
public sealed record KanjiView(Guid Id, string Character, string HanViet, string MeaningVi, string[] OnReadings,
    string[] KunReadings, int? StrokeCount, string? Mnemonic, string JlptLevel, DateTime? ArchivedAt, Guid Version);
public sealed record KanjiLessonInput(string? Slug, string? Title, string? Description, int? SortOrder, Guid? Version = null);
public sealed record KanjiLessonView(Guid Id, Guid CourseId, string Slug, string Title, string? Description, int SortOrder,
    string Status, DateTime? PublishedAt, DateTime? ArchivedAt, Guid Version);
public sealed record KanjiItemInput(Guid KanjiId, int SortOrder);
public sealed record KanjiItemsInput(Guid? Version, KanjiItemInput[]? Items);
public sealed record KanjiItemView(KanjiView Entry, int SortOrder);
public sealed record KanjiExampleInput(string? SentenceJa, string? Reading, string? TranslationVi, int SortOrder);
public sealed record KanjiStudyGroupInput(Guid KanjiId, VocabularyLinkInput[]? Vocabulary, KanjiExampleInput[]? Examples);
public sealed record KanjiContentInput(Guid? Version, KanjiStudyGroupInput[]? Groups);
public sealed record KanjiStudyGroupView(Guid KanjiId, LinkedVocabularyView[] Vocabulary, ExampleView[] Examples);
public sealed record KanjiLessonContentView(KanjiLessonView Lesson, KanjiItemView[] Items, KanjiStudyGroupView[]? Groups = null);
public sealed record VocabularyKanjiInput(Guid? Version, Guid[]? KanjiIds);
public sealed record VocabularyKanjiView(Guid VocabularyId, Guid Version, KanjiView[] Items);

public interface IKanjiStore
{
    Task<CurriculumResult> KanjiListAsync(CurriculumQuery query, CancellationToken ct);
    Task<CurriculumResult> KanjiAsync(Guid id, bool editorial, CancellationToken ct);
    Task<CurriculumResult> SaveKanjiAsync(CurriculumActor actor, Guid? id, KanjiInput input, CancellationToken ct);
    Task<CurriculumResult> ArchiveKanjiAsync(CurriculumActor actor, Guid id, Guid version, CancellationToken ct);
    Task<CurriculumResult> KanjiLessonsAsync(Guid courseId, CurriculumQuery query, bool editorial, CancellationToken ct);
    Task<CurriculumResult> KanjiLessonAsync(Guid id, bool editorial, CancellationToken ct);
    Task<CurriculumResult> SaveKanjiLessonAsync(CurriculumActor actor, Guid? id, Guid? courseId, KanjiLessonInput input, CancellationToken ct);
    Task<CurriculumResult> KanjiItemsAsync(CurriculumActor actor, Guid id, KanjiItemsInput input, CancellationToken ct);
    Task<CurriculumResult> SaveKanjiContentAsync(CurriculumActor actor, Guid id, KanjiContentInput input, CancellationToken ct);
    Task<CurriculumResult> KanjiTransitionAsync(CurriculumActor actor, Guid id, string action, Guid version, CancellationToken ct);
    Task<CurriculumResult> VocabularyKanjiAsync(Guid id, bool editorial, CancellationToken ct);
    Task<CurriculumResult> LinkKanjiAsync(CurriculumActor actor, Guid id, VocabularyKanjiInput input, CancellationToken ct);
    Task<CurriculumResult> KanjiVocabularyAsync(Guid id, CurriculumQuery query, bool editorial, CancellationToken ct);
}
