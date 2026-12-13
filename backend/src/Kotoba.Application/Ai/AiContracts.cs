using Kotoba.Application.Curriculum;

namespace Kotoba.Application.Ai;

// provider keys (BYOK: the learner pastes their own key in the UI)
public sealed record AiKeyInput(string? Provider, string? Label, string? ApiKey, string? Model, string? BaseUrl);
public sealed record AiKeyView(Guid Id, string Provider, string Label, string Model, string? BaseUrl, string Hint,
    bool Active, DateTime CreatedAt, DateTime? LastUsedAt);
public sealed record AiKeyTestResult(bool Ok, string Provider, string Model, string? Sample, string? ErrorCode, int LatencyMs);

// capability / status
public sealed record AiProviderView(string Provider, string DefaultModel, bool RequiresKey, bool ServerConfigured,
    bool UserConfigured, string[] SuggestedModels);
public sealed record AiStatusView(AiProviderView[] Providers, bool AnyUsable, int DailyLimit, int DailyUsed,
    bool KnowledgeReady, int KnowledgeChunks, bool KeyStorageReady);

// sentence correction
public sealed record AiCorrectionInput(string? SentenceJa, string? JlptLevel, Guid? LessonId, string? ClientRequestId, Guid? KeyId);
public sealed record AiCorrectionNote(string Issue, string Fix, string? Grammar);
public sealed record AiCorrectionView(Guid Id, string Original, string Corrected, bool AlreadyCorrect,
    AiCorrectionNote[] Notes, string ExplanationVi, string Provider, string Model, DateTime CreatedAt);

// lesson Q&A (RAG: bounded lesson context + knowledge chunks)
public sealed record AiLessonQaInput(string? Question, string? ClientRequestId, Guid? KeyId);
public sealed record AiCitation(string Kind, string Label, string Snippet, Guid? DocumentId);
public sealed record AiLessonQaView(Guid Id, string Question, string AnswerVi, AiCitation[] Lesson,
    AiCitation[] Knowledge, string Extra, string Provider, string Model, DateTime CreatedAt);

// conversation and kaiwa (speaking practice)
public sealed record AiSessionInput(string? Kind, string? Topic, string? JlptLevel, Guid? LessonId, bool Voice = false);
public sealed record AiTurnInput(string? Text, string? ClientRequestId, Guid? KeyId, double? TranscriptConfidence);
public sealed record AiMessageView(Guid Id, string Role, string Content, string? StructuredJson, int SortOrder,
    DateTime CreatedAt, string? Provider, string? Model);
public sealed record AiSessionFeedback(string SummaryVi, string[] Strengths, string[] Improvements,
    string[] Vocabulary, int? Score);
public sealed record AiSessionView(Guid Id, string Kind, string? Topic, string? JlptLevel, Guid? LessonId, bool Voice,
    int TurnCount, string Status, DateTime CreatedAt, DateTime UpdatedAt, DateTime? ClosedAt,
    AiSessionFeedback? Feedback, Guid Version);
public sealed record AiSessionDetailView(AiSessionView Session, AiMessageView[] Messages);
public sealed record AiTurnCoaching(string? CorrectedJa, string? Reading, string ExplanationVi, string[] Suggestions);
public sealed record AiTurnView(AiMessageView User, AiMessageView Assistant, AiTurnCoaching? Coaching,
    int TurnCount, int TurnLimit);

// knowledge base (RAG store; intentionally EMPTY for now)
public sealed record AiKnowledgeInput(string? Title, string? Source, string? Kind, string? JlptLevel, Guid? LessonId,
    string? Body, Guid? Version);
public sealed record AiKnowledgeView(Guid Id, string Title, string? Source, string Origin, string? SourceUrl,
    string Kind, string? JlptLevel, Guid? LessonId, string Status, int ChunkCount, int EmbeddedCount,
    DateTime CreatedAt, DateTime UpdatedAt, DateTime? FetchedAt, Guid Version);
public sealed record AiKnowledgeChunkView(Guid Id, int Ordinal, string Content, int TokenEstimate, bool Embedded);
public sealed record AiKnowledgeDetailView(AiKnowledgeView Document, AiKnowledgeChunkView[] Chunks);
public sealed record AiChunkDraft(int Ordinal, string Content, string SearchText, int TokenEstimate);
public sealed record AiRetrievalQuery(string Text, string? JlptLevel, Guid? LessonId, int Limit = 5);
public sealed record AiRetrievedChunk(Guid DocumentId, string DocumentTitle, string? Source, Guid ChunkId,
    int Ordinal, string Content, double Score);

// lesson context snapshot used by lesson Q&A and lesson-scoped kaiwa
public sealed record AiLessonSnapshot(Guid LessonId, string CourseTitle, string LessonTitle, string JlptLevel,
    string[] Vocabulary, string[] Grammar);

// provider abstraction
public sealed record AiCredential(string Provider, string ApiKey, string Model, string? BaseUrl, Guid? KeyId);
public sealed record AiPromptMessage(string Role, string Content);  // Role: "system" | "user" | "assistant"
public sealed record AiPrompt(IReadOnlyList<AiPromptMessage> Messages, bool Json, int MaxOutputTokens, double Temperature);
public sealed record AiCompletion(string Text, string Model, int? InputTokens, int? OutputTokens, int LatencyMs);

public sealed class AiProviderException(string code, string? detail = null) : Exception(detail ?? code)
{
    public string Code { get; } = code;   // one of the ai.* codes in the shared contract
}

// request record written to ai_requests
public sealed record AiRequestRecord(Guid UserId, Guid? SessionId, string Kind, string Provider, string Model,
    string Status, string? ErrorCode, int LatencyMs, int? InputTokens, int? OutputTokens, string ClientRequestId);

public interface IAiCompletionProvider
{
    string Provider { get; }           // "Gemini" | "Ollama" | "OpenAiCompatible"
    bool RequiresKey { get; }
    string DefaultModel { get; }
    string[] SuggestedModels { get; }
    bool ServerConfigured { get; }     // a server-side key / reachable base URL exists
    Task<AiCompletion> CompleteAsync(AiPrompt prompt, AiCredential credential, CancellationToken ct);
}

public interface IAiEmbeddingProvider
{
    string Provider { get; }
    string Model { get; }
    Task<float[][]> EmbedAsync(IReadOnlyList<string> inputs, AiCredential credential, CancellationToken ct);
}

public interface IAiKeyCipher
{
    bool Enabled { get; }
    (string CipherText, string Nonce, string Tag, string Fingerprint, string Hint) Protect(string apiKey, Guid userId);
    string Unprotect(string cipherText, string nonce, string tag, Guid userId);
}

public interface IAiKeyStore
{
    Task<CurriculumResult> SaveKeyAsync(CurriculumActor actor, AiKeyInput input, CancellationToken ct);
    Task<CurriculumResult> ListKeysAsync(CurriculumActor actor, CancellationToken ct);
    Task<CurriculumResult> RevokeKeyAsync(CurriculumActor actor, Guid id, CancellationToken ct);
    Task<CurriculumResult> ReadKeyAsync(CurriculumActor actor, Guid id, CancellationToken ct);
    Task<AiCredential?> ResolveAsync(Guid userId, Guid? keyId, CancellationToken ct);
    Task TouchKeyAsync(Guid userId, Guid keyId, CancellationToken ct);
}

public interface IAiSessionStore
{
    Task<CurriculumResult> CreateSessionAsync(CurriculumActor actor, AiSessionInput input, CancellationToken ct);
    Task<CurriculumResult> ListSessionsAsync(CurriculumActor actor, CurriculumQuery query, CancellationToken ct);
    Task<CurriculumResult> ReadSessionAsync(CurriculumActor actor, Guid id, CancellationToken ct);
    // Appends the user turn and the assistant turn in one transaction and bumps TurnCount.
    Task<CurriculumResult> AppendTurnAsync(CurriculumActor actor, Guid sessionId, string userText,
        string assistantText, string? structuredJson, string provider, string model, int latencyMs, CancellationToken ct);
    Task<CurriculumResult> CloseSessionAsync(CurriculumActor actor, Guid sessionId, AiSessionFeedback feedback, CancellationToken ct);
    // History for the prompt, newest `maxTurns` turns, oldest first.
    Task<(AiSessionView Session, AiPromptMessage[] History)?> SessionContextAsync(Guid userId, Guid sessionId,
        int maxTurns, CancellationToken ct);
    Task LogRequestAsync(AiRequestRecord record, CancellationToken ct);
    Task<int> UsageTodayAsync(Guid userId, CancellationToken ct);
    // Idempotency: returns true when this (user, clientRequestId) pair was already recorded.
    Task<bool> SeenRequestAsync(Guid userId, string clientRequestId, CancellationToken ct);
}

public interface IAiKnowledgeStore
{
    Task<CurriculumResult> SaveDocumentAsync(CurriculumActor actor, Guid? id, AiKnowledgeInput input,
        IReadOnlyList<AiChunkDraft> chunks, CancellationToken ct);
    Task<CurriculumResult> ListDocumentsAsync(CurriculumQuery query, CancellationToken ct);
    Task<CurriculumResult> ReadDocumentAsync(Guid id, CancellationToken ct);
    Task<CurriculumResult> TransitionDocumentAsync(CurriculumActor actor, Guid id, string action, Guid version, CancellationToken ct);
    // Ingestion: provenance-aware create used by the resource/web/YouTube importers. Always Draft.
    Task<CurriculumResult> SaveImportedAsync(CurriculumActor actor, AiKnowledgeInput input, string origin,
        string? sourceUrl, string contentHash, IReadOnlyList<AiChunkDraft> chunks, CancellationToken ct);
    Task<Guid?> FindByContentHashAsync(string contentHash, CancellationToken ct);
    Task<CurriculumResult> SaveEmbeddingsAsync(Guid documentId, string model, IReadOnlyList<(Guid ChunkId, float[] Embedding)> embeddings, CancellationToken ct);
    Task<Guid[]> PendingEmbeddingChunksAsync(Guid documentId, CancellationToken ct);
    Task<AiRetrievedChunk[]> SearchAsync(AiRetrievalQuery query, float[]? embedding, CancellationToken ct);
    Task<int> ChunkCountAsync(CancellationToken ct);
}

public interface IAiLessonContext
{
    // Published lessons only. Caps: 40 vocabulary lines, 12 grammar lines.
    Task<AiLessonSnapshot?> LessonSnapshotAsync(Guid lessonId, CancellationToken ct);
}
