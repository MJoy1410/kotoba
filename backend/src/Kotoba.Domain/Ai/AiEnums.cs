namespace Kotoba.Domain.Ai;

public enum AiProvider { Gemini, Ollama, OpenAiCompatible }
public enum AiSessionKind { Correction, LessonQa, Conversation, Kaiwa }
public enum AiMessageRole { User, Assistant }
public enum AiRequestStatus { Succeeded, Failed, Rejected }
public enum AiKnowledgeKind { Grammar, Vocabulary, Kanji, Listening, ExamStrategy, Other }
// Where a knowledge document came from. Imported documents always start as Draft and carry
// SourceUrl/ContentHash/FetchedAt provenance so an admin can review and dedupe them.
public enum AiKnowledgeOrigin { Manual, Resource, Web, YouTube }
