namespace Kotoba.Domain.Curriculum;

public sealed class GrammarPoint
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LessonId { get; set; }
    public string Title { get; set; } = "";
    public string Pattern { get; set; } = "";
    public string ExplanationVi { get; set; } = "";
    public int SortOrder { get; set; }
}
