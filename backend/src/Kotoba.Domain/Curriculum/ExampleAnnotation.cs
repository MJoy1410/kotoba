namespace Kotoba.Domain.Curriculum;

public sealed class ExampleAnnotation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? VocabularyExampleId { get; set; }
    public Guid? GrammarExampleId { get; set; }
    public int SortOrder { get; set; }
    public string Text { get; set; } = "";
    public string? Reading { get; set; }
    public Guid? VocabularyId { get; set; }
}
