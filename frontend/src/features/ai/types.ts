// Frontend mirror of Kotoba.Application.Ai contracts (camelCase over the wire).
// Shapes here are the hard contract shared with the AI tutor and kaiwa pages; never add a field
// that carries a provider API key: the key is write-only and leaves the browser exactly once.

export type AiProviderName = 'Gemini' | 'Ollama' | 'OpenAiCompatible'
export type AiSessionKindName = 'Correction' | 'LessonQa' | 'Conversation' | 'Kaiwa'
export type AiMessageRoleName = 'User' | 'Assistant'
export type AiSessionStatusName = 'Open' | 'Closed'
export type AiKnowledgeKindName = 'Grammar' | 'Vocabulary' | 'Kanji' | 'Listening' | 'ExamStrategy' | 'Other'
export type AiKnowledgeOriginName = 'Manual' | 'Resource' | 'Web' | 'YouTube'
export type AiKnowledgeStatusName = 'Draft' | 'Published' | 'Archived'

// Provider keys (BYOK: the learner pastes their own key). AiKeyView never carries the key itself.
export interface AiKeyView {
  id: string
  provider: AiProviderName
  label: string
  model: string
  baseUrl: string | null
  hint: string
  active: boolean
  createdAt: string
  lastUsedAt: string | null
}
export interface AiProviderView {
  provider: AiProviderName
  defaultModel: string
  requiresKey: boolean
  serverConfigured: boolean
  userConfigured: boolean
  suggestedModels: string[]
}
export interface AiStatusView {
  providers: AiProviderView[]
  anyUsable: boolean
  dailyLimit: number
  dailyUsed: number
  knowledgeReady: boolean
  knowledgeChunks: number
  keyStorageReady: boolean
}
export interface AiKeyTestResult {
  ok: boolean
  provider: string
  model: string
  sample: string | null
  errorCode: string | null
  latencyMs: number
}

// Sentence correction.
export interface AiCorrectionNote {
  issue: string
  fix: string
  grammar: string | null
}
export interface AiCorrectionView {
  id: string
  original: string
  corrected: string
  alreadyCorrect: boolean
  notes: AiCorrectionNote[]
  explanationVi: string
  provider: string
  model: string
  createdAt: string
}

// Lesson Q&A (bounded lesson context plus knowledge chunks).
export interface AiCitation {
  kind: string
  label: string
  snippet: string
  documentId: string | null
}
export interface AiLessonQaView {
  id: string
  question: string
  answerVi: string
  lesson: AiCitation[]
  knowledge: AiCitation[]
  extra: string
  provider: string
  model: string
  createdAt: string
}

// Conversation and kaiwa (speaking practice).
export interface AiMessageView {
  id: string
  role: AiMessageRoleName
  content: string
  structuredJson: string | null
  sortOrder: number
  createdAt: string
  provider: string | null
  model: string | null
}
export interface AiSessionFeedback {
  summaryVi: string
  strengths: string[]
  improvements: string[]
  vocabulary: string[]
  score: number | null
}
export interface AiSessionView {
  id: string
  kind: AiSessionKindName
  topic: string | null
  jlptLevel: string | null
  lessonId: string | null
  voice: boolean
  turnCount: number
  status: AiSessionStatusName
  createdAt: string
  updatedAt: string
  closedAt: string | null
  feedback: AiSessionFeedback | null
  version: string
}
export interface AiSessionDetailView {
  session: AiSessionView
  messages: AiMessageView[]
}
export interface AiTurnCoaching {
  correctedJa: string | null
  reading: string | null
  explanationVi: string
  suggestions: string[]
}
export interface AiTurnView {
  user: AiMessageView
  assistant: AiMessageView
  coaching: AiTurnCoaching | null
  turnCount: number
  turnLimit: number
}

// Knowledge base (RAG store) managed through the admin knowledge endpoints.
export interface AiKnowledgeView {
  id: string
  title: string
  source: string | null
  origin: AiKnowledgeOriginName
  sourceUrl: string | null
  kind: AiKnowledgeKindName
  jlptLevel: string | null
  lessonId: string | null
  status: AiKnowledgeStatusName
  chunkCount: number
  embeddedCount: number
  createdAt: string
  updatedAt: string
  fetchedAt: string | null
  version: string
}
export interface AiKnowledgeChunkView {
  id: string
  ordinal: number
  content: string
  tokenEstimate: number
  embedded: boolean
}
export interface AiKnowledgeDetailView {
  document: AiKnowledgeView
  chunks: AiKnowledgeChunkView[]
}
export interface AiImportItemResult {
  source: string
  status: 'imported' | 'duplicate' | 'failed'
  message: string | null
  documentId: string | null
  title: string | null
  chunkCount: number
}
export interface AiImportResult {
  items: AiImportItemResult[]
  imported: number
  duplicates: number
  failed: number
}
export interface AiKnowledgePage {
  items: AiKnowledgeView[]
  page: number
  pageSize: number
  total: number
}
export interface AiKnowledgeInput {
  title: string
  source: string | null
  kind: AiKnowledgeKindName
  jlptLevel: string | null
  lessonId: string | null
  body: string
  version: string | null
}
export type AiKnowledgeTransitionAction = 'publish' | 'unpublish' | 'archive'

// Request bodies sent by ai-api.ts. `clientRequestId` is accepted for convenience but ai-api.ts
// always overwrites it with a fresh aiRequestId() per attempt, so a user-triggered retry is never
// read as a duplicate submit (ai.busy).
export interface AiKeyInput {
  provider: AiProviderName
  label: string
  apiKey: string
  model: string
  baseUrl: string | null
}
export interface AiCorrectionInput {
  sentenceJa: string
  jlptLevel?: string | null
  lessonId?: string | null
  keyId?: string | null
  clientRequestId?: string | null
}
export interface AiLessonQaInput {
  question: string
  keyId?: string | null
  clientRequestId?: string | null
}
export interface AiSessionInput {
  kind: AiSessionKindName
  topic?: string | null
  jlptLevel?: string | null
  lessonId?: string | null
  voice?: boolean
}
export interface AiTurnInput {
  text: string
  keyId?: string | null
  transcriptConfidence?: number | null
  clientRequestId?: string | null
}
