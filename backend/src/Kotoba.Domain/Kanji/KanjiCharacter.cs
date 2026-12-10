namespace Kotoba.Domain.Kanji;

public sealed class KanjiCharacter
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Character { get; set; } = string.Empty;
    public string HanViet { get; set; } = string.Empty;
    public string MeaningVi { get; set; } = string.Empty;
    public string[] OnReadings { get; set; } = [];
    public string[] KunReadings { get; set; } = [];
    public int? StrokeCount { get; set; }
    public string? Mnemonic { get; set; }
    public string JlptLevel { get; set; } = string.Empty;
    public DateTime? ArchivedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid Version { get; set; } = Guid.NewGuid();
}
