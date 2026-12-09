namespace Kotoba.Domain.Curriculum;

public sealed class VocabularyEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Surface { get; set; } = "";
    public string Reading { get; set; } = "";
    public string MeaningVi { get; set; } = "";
    public string PartOfSpeech { get; set; } = "";
    public string JlptLevel { get; set; } = "";
    public string? UsageNote { get; set; }
    public DateTime? ArchivedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid Version { get; set; } = Guid.NewGuid();
}
