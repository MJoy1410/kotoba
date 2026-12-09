namespace Kotoba.Application.Curriculum;

public sealed record SegmentInput(string? Text, string? Reading = null, Guid? VocabularyId = null);
public sealed record ExampleInput(string? SentenceJa, string? Reading, string? TranslationVi, int? SortOrder, SegmentInput[]? Segments = null);
public sealed record VocabularyInput(string? Surface, string? Reading, string? MeaningVi, string? PartOfSpeech,
    string? JlptLevel, string? UsageNote, ExampleInput[]? Examples, Guid? Version = null);
public sealed record VocabularyLinkInput(Guid VocabularyId, int SortOrder, string? Category = null);
public sealed record VocabularyLinksInput(Guid? Version, VocabularyLinkInput[]? Items);
public sealed record GrammarInput(Guid? Version, string? Title, string? Pattern, string? ExplanationVi, int? SortOrder, ExampleInput[]? Examples);
public sealed record SegmentView(string Text, string? Reading, Guid? VocabularyId);
public sealed record ExampleView(Guid Id, string SentenceJa, string Reading, string TranslationVi, int SortOrder, SegmentView[] Segments);
public sealed record VocabularyView(Guid Id, string Surface, string Reading, string MeaningVi, string PartOfSpeech,
    string JlptLevel, string? UsageNote, Guid Version, ExampleView[] Examples);
public sealed record LinkedVocabularyView(VocabularyView Entry, int SortOrder, string? Category);
public sealed record GrammarView(Guid Id, string Title, string Pattern, string ExplanationVi, int SortOrder, ExampleView[] Examples);
public sealed record LessonContentView(LessonView Lesson, LinkedVocabularyView[] Vocabulary, GrammarView[] Grammar);

public interface ILessonContentStore
{
    Task<CurriculumResult> VocabularyListAsync(CurriculumQuery query, CancellationToken ct);
    Task<CurriculumResult> VocabularyAsync(Guid id, bool editorial, CancellationToken ct);
    Task<CurriculumResult> ContentAsync(Guid lessonId, bool editorial, CancellationToken ct);
    Task<CurriculumResult> SaveVocabularyAsync(CurriculumActor actor, Guid? id, VocabularyInput input, CancellationToken ct);
    Task<CurriculumResult> LinkVocabularyAsync(CurriculumActor actor, Guid lessonId, VocabularyLinksInput input, CancellationToken ct);
    Task<CurriculumResult> SaveGrammarAsync(CurriculumActor actor, Guid? id, Guid? lessonId, GrammarInput input, CancellationToken ct);
    Task<CurriculumResult> RemoveGrammarAsync(CurriculumActor actor, Guid id, Guid version, CancellationToken ct);
}
