namespace Kotoba.Domain.Ai;

public sealed class AiSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public AiSessionKind Kind { get; set; }
    public string? Topic { get; set; }
    public string? JlptLevel { get; set; }
    public Guid? LessonId { get; set; }
    public bool Voice { get; set; }
    public int TurnCount { get; set; }
    public string? FeedbackJson { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ClosedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
}

public sealed class AiMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SessionId { get; set; }
    public AiMessageRole Role { get; set; }
    public string Content { get; set; } = "";
    public string? StructuredJson { get; set; }
    public int SortOrder { get; set; }
    public AiProvider? Provider { get; set; }
    public string? Model { get; set; }
    public int? LatencyMs { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
