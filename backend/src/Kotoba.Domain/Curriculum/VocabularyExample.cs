namespace Kotoba.Domain.Curriculum;

public sealed class VocabularyExample
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid VocabularyId { get; set; }
    public string SentenceJa { get; set; } = "";
    public string Reading { get; set; } = "";
    public string TranslationVi { get; set; } = "";
    public int SortOrder { get; set; }
}
