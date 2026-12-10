namespace Kotoba.Domain.Kanji;

public sealed class KanjiLessonVocabulary
{
    public Guid KanjiLessonId { get; set; }
    public Guid KanjiId { get; set; }
    public Guid VocabularyId { get; set; }
    public int SortOrder { get; set; }
    public string? Category { get; set; }
}

public sealed class KanjiLessonExample
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid KanjiLessonId { get; set; }
    public Guid KanjiId { get; set; }
    public string SentenceJa { get; set; } = "";
    public string Reading { get; set; } = "";
    public string TranslationVi { get; set; } = "";
    public int SortOrder { get; set; }
}
