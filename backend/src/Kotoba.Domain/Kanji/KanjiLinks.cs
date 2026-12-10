namespace Kotoba.Domain.Kanji;

public sealed class VocabularyKanji
{
    public Guid VocabularyId { get; set; }
    public Guid KanjiId { get; set; }
}

public sealed class KanjiLessonItem
{
    public Guid KanjiLessonId { get; set; }
    public Guid KanjiId { get; set; }
    public int SortOrder { get; set; }
}
