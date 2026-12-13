namespace Kotoba.Domain.Ai;

public sealed class AiKnowledgeDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string? Source { get; set; }
    public AiKnowledgeOrigin Origin { get; set; } = AiKnowledgeOrigin.Manual;
    public string? SourceUrl { get; set; }
    // Lowercase SHA-256 hex of the normalized body; unique when present so re-imports dedupe.
    public string? ContentHash { get; set; }
    public DateTime? FetchedAt { get; set; }
    public AiKnowledgeKind Kind { get; set; }
    public string? JlptLevel { get; set; }
    public Guid? LessonId { get; set; }
    public Kotoba.Domain.Curriculum.ContentStatus Status { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ArchivedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
}

public sealed class AiKnowledgeChunk
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DocumentId { get; set; }
    public int Ordinal { get; set; }
    public string Content { get; set; } = "";
    // Lowercase NFKC of Content, used for lexical fallback search.
    public string SearchText { get; set; } = "";
    public int TokenEstimate { get; set; }
    public float[]? Embedding { get; set; }
    public string? EmbeddingModel { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
