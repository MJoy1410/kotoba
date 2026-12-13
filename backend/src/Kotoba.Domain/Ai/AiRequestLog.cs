namespace Kotoba.Domain.Ai;

public sealed class AiRequestLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid? SessionId { get; set; }
    public AiSessionKind Kind { get; set; }
    // Null when the request was rejected or failed before any provider was chosen: a quota rejection
    // is not a Gemini call, and the audit trail must not claim it was.
    public AiProvider? Provider { get; set; }
    public string Model { get; set; } = "";
    public AiRequestStatus Status { get; set; }
    public string? ErrorCode { get; set; }
    public int LatencyMs { get; set; }
    public int? InputTokens { get; set; }
    public int? OutputTokens { get; set; }
    // Caller supplied idempotency key, unique per user.
    public string ClientRequestId { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
