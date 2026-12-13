namespace Kotoba.Domain.Ai;

public enum AiProvider { Gemini, Ollama, OpenAiCompatible }
public enum AiSessionKind { Correction, LessonQa, Conversation, Kaiwa }
public enum AiMessageRole { User, Assistant }
public enum AiRequestStatus { Succeeded, Failed, Rejected }
public enum AiKnowledgeKind { Grammar, Vocabulary, Kanji, Listening, ExamStrategy, Other }
