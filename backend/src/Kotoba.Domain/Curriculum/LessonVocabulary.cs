namespace Kotoba.Domain.Curriculum;

public sealed class LessonVocabulary
{
    public Guid LessonId { get; set; }
    public Guid VocabularyId { get; set; }
    public int SortOrder { get; set; }
    public string? Category { get; set; }
}
