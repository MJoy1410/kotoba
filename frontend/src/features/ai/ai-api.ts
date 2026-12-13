// Data layer for the AI features. Every call goes through authSession.curriculumRequest, which
// attaches the access token and refreshes the session, exactly like features/lessons/learning-api.ts.
//
// Timeouts: curriculumRequest takes an optional per-call timeout. Reads keep the shared 10 s
// default; the calls that wait for a provider completion pass aiCallTimeoutMs, which stays above
// the backend's own AiOptions.TimeoutSeconds (45 s) so the server decides the deadline, not fetch.
//
// The provider API key is write-only: it is sent once by saveAiKey and is never stored, returned,
// cached or logged here. AiKeyView has no key field and must never gain one.

import { useEffect, useState } from 'react'
import { authSession } from '../auth/auth-session'
import { useAuth } from '../auth/use-auth'
import type {
  AiCitation,
  AiCorrectionInput,
  AiCorrectionNote,
  AiCorrectionView,
  AiKeyInput,
  AiKeyTestResult,
  AiImportItemResult,
  AiImportResult,
  AiKeyView,
  AiKnowledgeChunkView,
  AiKnowledgeDetailView,
  AiKnowledgeInput,
  AiKnowledgeKindName,
  AiKnowledgeOriginName,
  AiKnowledgePage,
  AiKnowledgeStatusName,
  AiKnowledgeTransitionAction,
  AiKnowledgeView,
  AiLessonQaInput,
  AiLessonQaView,
  AiMessageRoleName,
  AiMessageView,
  AiProviderName,
  AiProviderView,
  AiSessionDetailView,
  AiSessionFeedback,
  AiSessionInput,
  AiSessionKindName,
  AiSessionStatusName,
  AiSessionView,
  AiStatusView,
  AiTurnCoaching,
  AiTurnInput,
  AiTurnView,
} from './types'

const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i
const jlpt = /^N[1-5]$/
const providerNames: readonly AiProviderName[] = ['Gemini', 'Ollama', 'OpenAiCompatible']
const sessionKinds: readonly AiSessionKindName[] = ['Correction', 'LessonQa', 'Conversation', 'Kaiwa']
const messageRoles: readonly AiMessageRoleName[] = ['User', 'Assistant']
const sessionStatuses: readonly AiSessionStatusName[] = ['Open', 'Closed']
const knowledgeKinds: readonly AiKnowledgeKindName[] = ['Grammar', 'Vocabulary', 'Kanji', 'Listening', 'ExamStrategy', 'Other']
const knowledgeOrigins: readonly AiKnowledgeOriginName[] = ['Manual', 'Resource', 'Web', 'YouTube']
const knowledgeStatuses: readonly AiKnowledgeStatusName[] = ['Draft', 'Published', 'Archived']
const importStatuses: readonly AiImportItemResult['status'][] = ['imported', 'duplicate', 'failed']

const invalid = () => new Error('Phản hồi từ trợ lý AI chưa hợp lệ. Hãy thử lại hoặc tải lại trang.')

// Narrow validators. Every field of every response passes through one of these before it is used.
function record(value: unknown): Record<string, unknown> {
  if (typeof value !== 'object' || value === null || Array.isArray(value)) throw invalid()
  return value as Record<string, unknown>
}
function must(source: Record<string, unknown>, key: string, max: number): string {
  const value = source[key]
  if (typeof value !== 'string' || value.length === 0 || value.length > max) throw invalid()
  return value
}
function free(source: Record<string, unknown>, key: string, max: number): string {
  const value = source[key]
  if (typeof value !== 'string' || value.length > max) throw invalid()
  return value
}
function maybe(source: Record<string, unknown>, key: string, max: number): string | null {
  const value = source[key]
  if (value === null || value === undefined) return null
  if (typeof value !== 'string' || value.length > max) throw invalid()
  return value
}
function identifier(source: Record<string, unknown>, key: string): string {
  const value = source[key]
  if (typeof value !== 'string' || !uuid.test(value)) throw invalid()
  return value
}
function maybeIdentifier(source: Record<string, unknown>, key: string): string | null {
  const value = source[key]
  if (value === null || value === undefined) return null
  if (typeof value !== 'string' || !uuid.test(value)) throw invalid()
  return value
}
function moment(source: Record<string, unknown>, key: string): string {
  const value = source[key]
  if (typeof value !== 'string' || value.length > 64 || !Number.isFinite(Date.parse(value))) throw invalid()
  return value
}
function maybeMoment(source: Record<string, unknown>, key: string): string | null {
  const value = source[key]
  if (value === null || value === undefined) return null
  if (typeof value !== 'string' || value.length > 64 || !Number.isFinite(Date.parse(value))) throw invalid()
  return value
}
function flag(source: Record<string, unknown>, key: string): boolean {
  const value = source[key]
  if (typeof value !== 'boolean') throw invalid()
  return value
}
function count(source: Record<string, unknown>, key: string, max: number): number {
  const value = source[key]
  if (typeof value !== 'number' || !Number.isInteger(value) || value < 0 || value > max) throw invalid()
  return value
}
function maybeCount(source: Record<string, unknown>, key: string, max: number): number | null {
  const value = source[key]
  if (value === null || value === undefined) return null
  if (typeof value !== 'number' || !Number.isInteger(value) || value < 0 || value > max) throw invalid()
  return value
}
function pick<T extends string>(source: Record<string, unknown>, key: string, options: readonly T[]): T {
  const value = source[key]
  if (typeof value !== 'string') throw invalid()
  const found = options.find(option => option === value)
  if (found === undefined) throw invalid()
  return found
}
function items(source: Record<string, unknown>, key: string, max: number): unknown[] {
  const value = source[key]
  if (!Array.isArray(value) || value.length > max) throw invalid()
  return value
}
function lines(source: Record<string, unknown>, key: string, maxItems: number, maxLength: number): string[] {
  return items(source, key, maxItems).map(line => {
    if (typeof line !== 'string' || line.length > maxLength) throw invalid()
    return line
  })
}
function level(source: Record<string, unknown>, key: string): string | null {
  const value = maybe(source, key, 2)
  if (value !== null && !jlpt.test(value)) throw invalid()
  return value
}

function readAiProvider(value: unknown): AiProviderView {
  const row = record(value)
  return {
    provider: pick(row, 'provider', providerNames),
    defaultModel: free(row, 'defaultModel', 120),
    requiresKey: flag(row, 'requiresKey'),
    serverConfigured: flag(row, 'serverConfigured'),
    userConfigured: flag(row, 'userConfigured'),
    suggestedModels: lines(row, 'suggestedModels', 20, 120),
  }
}
export function readAiStatus(value: unknown): AiStatusView {
  const row = record(value)
  return {
    providers: items(row, 'providers', 10).map(readAiProvider),
    anyUsable: flag(row, 'anyUsable'),
    dailyLimit: count(row, 'dailyLimit', 100000),
    dailyUsed: count(row, 'dailyUsed', 1000000),
    knowledgeReady: flag(row, 'knowledgeReady'),
    knowledgeChunks: count(row, 'knowledgeChunks', 10000000),
    keyStorageReady: flag(row, 'keyStorageReady'),
  }
}

function readAiKey(value: unknown): AiKeyView {
  const row = record(value)
  return {
    id: identifier(row, 'id'),
    provider: pick(row, 'provider', providerNames),
    label: free(row, 'label', 60),
    model: free(row, 'model', 120),
    baseUrl: maybe(row, 'baseUrl', 300),
    hint: free(row, 'hint', 8),
    active: flag(row, 'active'),
    createdAt: moment(row, 'createdAt'),
    lastUsedAt: maybeMoment(row, 'lastUsedAt'),
  }
}
export function readAiKeys(value: unknown): AiKeyView[] {
  if (!Array.isArray(value) || value.length > 50) throw invalid()
  const list: unknown[] = value
  return list.map(readAiKey)
}
export function readAiKeyTest(value: unknown): AiKeyTestResult {
  const row = record(value)
  return {
    ok: flag(row, 'ok'),
    provider: must(row, 'provider', 40),
    model: free(row, 'model', 120),
    sample: maybe(row, 'sample', 8000),
    errorCode: maybe(row, 'errorCode', 60),
    latencyMs: count(row, 'latencyMs', 600000),
  }
}

function readAiNote(value: unknown): AiCorrectionNote {
  const row = record(value)
  return { issue: free(row, 'issue', 2000), fix: free(row, 'fix', 2000), grammar: maybe(row, 'grammar', 2000) }
}
export function readAiCorrection(value: unknown): AiCorrectionView {
  const row = record(value)
  return {
    id: identifier(row, 'id'),
    original: free(row, 'original', 8000),
    corrected: free(row, 'corrected', 8000),
    alreadyCorrect: flag(row, 'alreadyCorrect'),
    notes: items(row, 'notes', 20).map(readAiNote),
    explanationVi: free(row, 'explanationVi', 8000),
    provider: must(row, 'provider', 40),
    model: free(row, 'model', 120),
    createdAt: moment(row, 'createdAt'),
  }
}

function readAiCitation(value: unknown): AiCitation {
  const row = record(value)
  return {
    kind: must(row, 'kind', 40),
    label: free(row, 'label', 300),
    snippet: free(row, 'snippet', 4000),
    documentId: maybeIdentifier(row, 'documentId'),
  }
}
export function readAiLessonQa(value: unknown): AiLessonQaView {
  const row = record(value)
  return {
    id: identifier(row, 'id'),
    question: free(row, 'question', 8000),
    answerVi: free(row, 'answerVi', 8000),
    lesson: items(row, 'lesson', 10).map(readAiCitation),
    knowledge: items(row, 'knowledge', 10).map(readAiCitation),
    extra: free(row, 'extra', 8000),
    provider: must(row, 'provider', 40),
    model: free(row, 'model', 120),
    createdAt: moment(row, 'createdAt'),
  }
}

function readAiMessage(value: unknown): AiMessageView {
  const row = record(value)
  return {
    id: identifier(row, 'id'),
    role: pick(row, 'role', messageRoles),
    content: free(row, 'content', 8000),
    structuredJson: maybe(row, 'structuredJson', 12000),
    sortOrder: count(row, 'sortOrder', 1000000),
    createdAt: moment(row, 'createdAt'),
    provider: maybe(row, 'provider', 40),
    model: maybe(row, 'model', 120),
  }
}
function readAiFeedback(value: unknown): AiSessionFeedback | null {
  if (value === null || value === undefined) return null
  const row = record(value)
  return {
    summaryVi: free(row, 'summaryVi', 8000),
    strengths: lines(row, 'strengths', 50, 2000),
    improvements: lines(row, 'improvements', 50, 2000),
    vocabulary: lines(row, 'vocabulary', 50, 2000),
    score: maybeCount(row, 'score', 100),
  }
}
export function readAiSession(value: unknown): AiSessionView {
  const row = record(value)
  return {
    id: identifier(row, 'id'),
    kind: pick(row, 'kind', sessionKinds),
    topic: maybe(row, 'topic', 120),
    jlptLevel: level(row, 'jlptLevel'),
    lessonId: maybeIdentifier(row, 'lessonId'),
    voice: flag(row, 'voice'),
    turnCount: count(row, 'turnCount', 100000),
    status: pick(row, 'status', sessionStatuses),
    createdAt: moment(row, 'createdAt'),
    updatedAt: moment(row, 'updatedAt'),
    closedAt: maybeMoment(row, 'closedAt'),
    feedback: readAiFeedback(row.feedback),
    version: identifier(row, 'version'),
  }
}
export function readAiSessionDetail(value: unknown): AiSessionDetailView {
  const row = record(value)
  return {
    session: readAiSession(row.session),
    messages: items(row, 'messages', 400).map(readAiMessage),
  }
}
export function readAiSessionPage(value: unknown): { items: AiSessionView[]; page: number; pageSize: number; total: number } {
  const row = record(value)
  const page = count(row, 'page', 100000)
  const pageSize = count(row, 'pageSize', 100)
  const total = count(row, 'total', 10000000)
  const list = items(row, 'items', 50).map(readAiSession)
  if (page < 1 || pageSize < 1 || list.length > pageSize) throw invalid()
  return { items: list, page, pageSize, total }
}
function readAiCoaching(value: unknown): AiTurnCoaching | null {
  if (value === null || value === undefined) return null
  const row = record(value)
  return {
    correctedJa: maybe(row, 'correctedJa', 8000),
    reading: maybe(row, 'reading', 8000),
    explanationVi: free(row, 'explanationVi', 8000),
    suggestions: lines(row, 'suggestions', 50, 2000),
  }
}
export function readAiTurn(value: unknown): AiTurnView {
  const row = record(value)
  return {
    user: readAiMessage(row.user),
    assistant: readAiMessage(row.assistant),
    coaching: readAiCoaching(row.coaching),
    turnCount: count(row, 'turnCount', 100000),
    turnLimit: count(row, 'turnLimit', 100000),
  }
}

export function readAiKnowledgeView(value: unknown): AiKnowledgeView {
  const row = record(value)
  return {
    id: identifier(row, 'id'),
    title: free(row, 'title', 300),
    source: maybe(row, 'source', 300),
    origin: pick(row, 'origin', knowledgeOrigins),
    sourceUrl: maybe(row, 'sourceUrl', 1000),
    kind: pick(row, 'kind', knowledgeKinds),
    jlptLevel: level(row, 'jlptLevel'),
    lessonId: maybeIdentifier(row, 'lessonId'),
    status: pick(row, 'status', knowledgeStatuses),
    chunkCount: count(row, 'chunkCount', 1000000),
    embeddedCount: count(row, 'embeddedCount', 1000000),
    createdAt: moment(row, 'createdAt'),
    updatedAt: moment(row, 'updatedAt'),
    fetchedAt: maybeMoment(row, 'fetchedAt'),
    version: identifier(row, 'version'),
  }
}
function readAiKnowledgeChunk(value: unknown): AiKnowledgeChunkView {
  const row = record(value)
  return {
    id: identifier(row, 'id'),
    ordinal: count(row, 'ordinal', 1000000),
    content: free(row, 'content', 100000),
    tokenEstimate: count(row, 'tokenEstimate', 1000000),
    embedded: flag(row, 'embedded'),
  }
}
export function readAiKnowledgeDetail(value: unknown): AiKnowledgeDetailView {
  const row = record(value)
  return {
    document: readAiKnowledgeView(row.document),
    chunks: items(row, 'chunks', 1000).map(readAiKnowledgeChunk),
  }
}
export function readAiKnowledgePage(value: unknown): AiKnowledgePage {
  const row = record(value)
  const page = count(row, 'page', 100000)
  const pageSize = count(row, 'pageSize', 100)
  const total = count(row, 'total', 10000000)
  const list = items(row, 'items', 50).map(readAiKnowledgeView)
  if (page < 1 || pageSize < 1 || list.length > pageSize) throw invalid()
  return { items: list, page, pageSize, total }
}
function readAiImportItem(value: unknown): AiImportItemResult {
  const row = record(value)
  return {
    source: free(row, 'source', 1000),
    status: pick(row, 'status', importStatuses),
    message: maybe(row, 'message', 2000),
    documentId: maybeIdentifier(row, 'documentId'),
    title: maybe(row, 'title', 300),
    chunkCount: count(row, 'chunkCount', 1000000),
  }
}
export function readAiImportResult(value: unknown): AiImportResult {
  const row = record(value)
  return {
    items: items(row, 'items', 200).map(readAiImportItem),
    imported: count(row, 'imported', 100000),
    duplicates: count(row, 'duplicates', 100000),
    failed: count(row, 'failed', 100000),
  }
}

// ClientRequestId for the idempotency guard. A fresh id per attempt: resending the same id makes the
// backend answer ai.busy, so every user-triggered retry must call this again.
export function aiRequestId(): string {
  return crypto.randomUUID().replace(/[^A-Za-z0-9-]/g, '').slice(0, 64)
}

// Ids always come from a validated response, but never interpolate an unchecked value into a path.
function pathId(id: string): string {
  if (!uuid.test(id)) throw invalid()
  return id
}
const trimmed = (value: string | null | undefined, max: number) => {
  const text = (value ?? '').trim()
  return text.length === 0 ? null : text.slice(0, max)
}

// A provider completion may take tens of seconds; stay above the backend timeout of 45 s so the
// server decides the deadline instead of fetch aborting a request that is still being answered.
const aiCallTimeoutMs = 50_000

export async function aiStatus(): Promise<AiStatusView> {
  return readAiStatus(await authSession.curriculumRequest('ai/status'))
}
export async function aiKeys(): Promise<AiKeyView[]> {
  return readAiKeys(await authSession.curriculumRequest('ai/keys'))
}
export async function saveAiKey(input: AiKeyInput): Promise<AiKeyView> {
  // The key is passed straight to the request body and is never kept, echoed or logged here.
  return readAiKey(
    await authSession.curriculumRequest('ai/keys', 'POST', {
      provider: input.provider,
      label: input.label.trim(),
      // An empty key is sent as null: Ollama on the learner's own machine needs no key.
      apiKey: input.apiKey.length === 0 ? null : input.apiKey,
      model: trimmed(input.model, 120),
      baseUrl: trimmed(input.baseUrl, 300),
    }),
  )
}
export async function testAiKey(id: string): Promise<AiKeyTestResult> {
  return readAiKeyTest(await authSession.curriculumRequest(`ai/keys/${pathId(id)}/test`, 'POST', undefined, aiCallTimeoutMs))
}
export async function revokeAiKey(id: string): Promise<void> {
  await authSession.curriculumRequest(`ai/keys/${pathId(id)}`, 'DELETE')
}
// A caller-supplied clientRequestId on correctSentence/askLesson/sendAiTurn is ignored on purpose:
// every attempt below gets a fresh id so a retry is never read as a duplicate submit.
export async function correctSentence(input: AiCorrectionInput): Promise<AiCorrectionView> {
  return readAiCorrection(
    await authSession.curriculumRequest('ai/correct', 'POST', {
      sentenceJa: input.sentenceJa,
      jlptLevel: trimmed(input.jlptLevel, 2),
      lessonId: input.lessonId ? pathId(input.lessonId) : null,
      clientRequestId: aiRequestId(),
      keyId: input.keyId ? pathId(input.keyId) : null,
    }, aiCallTimeoutMs),
  )
}
export async function askLesson(lessonId: string, input: AiLessonQaInput): Promise<AiLessonQaView> {
  return readAiLessonQa(
    await authSession.curriculumRequest(`ai/lessons/${pathId(lessonId)}/qa`, 'POST', {
      question: input.question,
      clientRequestId: aiRequestId(),
      keyId: input.keyId ? pathId(input.keyId) : null,
    }, aiCallTimeoutMs),
  )
}
export async function startAiSession(input: AiSessionInput): Promise<AiSessionView> {
  return readAiSession(
    await authSession.curriculumRequest('ai/sessions', 'POST', {
      kind: input.kind,
      topic: trimmed(input.topic, 120),
      jlptLevel: trimmed(input.jlptLevel, 2),
      lessonId: input.lessonId ? pathId(input.lessonId) : null,
      voice: input.voice === true,
    }),
  )
}
export async function listAiSessions(page = 1): Promise<{ items: AiSessionView[]; page: number; pageSize: number; total: number }> {
  const wanted = Number.isInteger(page) && page > 0 && page <= 100000 ? page : 1
  return readAiSessionPage(await authSession.curriculumRequest(`ai/sessions?page=${wanted}&pageSize=20`))
}
export async function readAiSessionById(id: string): Promise<AiSessionDetailView> {
  return readAiSessionDetail(await authSession.curriculumRequest(`ai/sessions/${pathId(id)}`))
}
export async function sendAiTurn(id: string, input: AiTurnInput): Promise<AiTurnView> {
  return readAiTurn(
    await authSession.curriculumRequest(`ai/sessions/${pathId(id)}/turns`, 'POST', {
      text: input.text,
      clientRequestId: aiRequestId(),
      keyId: input.keyId ? pathId(input.keyId) : null,
      transcriptConfidence: typeof input.transcriptConfidence === 'number' && Number.isFinite(input.transcriptConfidence)
        ? Math.min(1, Math.max(0, input.transcriptConfidence))
        : null,
    }, aiCallTimeoutMs),
  )
}
export async function closeAiSession(id: string): Promise<AiSessionView> {
  return readAiSession(await authSession.curriculumRequest(`ai/sessions/${pathId(id)}/close`, 'POST', undefined, aiCallTimeoutMs))
}

// Knowledge-base admin (requires ai.knowledge.write on the server). Imports can fetch and chunk
// remote content server-side, so they get a longer timeout than ordinary AI calls.
const importTimeoutMs = 120_000

function knowledgeBody(input: AiKnowledgeInput) {
  return {
    title: input.title.trim().slice(0, 300),
    source: trimmed(input.source, 300),
    kind: knowledgeKinds.includes(input.kind) ? input.kind : 'Other',
    jlptLevel: trimmed(input.jlptLevel, 2),
    lessonId: input.lessonId ? pathId(input.lessonId) : null,
    body: input.body.slice(0, 200000),
    version: input.version,
  }
}
function levelValue(value: string | null): string | null {
  const text = trimmed(value, 2)
  return text !== null && jlpt.test(text) ? text : null
}
function kindValue(value: AiKnowledgeKindName | null): AiKnowledgeKindName | null {
  return value !== null && knowledgeKinds.includes(value) ? value : null
}
function cleanUrls(urls: string[]): string[] {
  return urls.map(u => u.trim()).filter(u => u.length > 0).slice(0, 50).map(u => u.slice(0, 1000))
}

export async function listAiKnowledge(page = 1, query = ''): Promise<AiKnowledgePage> {
  const wanted = Number.isInteger(page) && page > 0 && page <= 100000 ? page : 1
  const params = new URLSearchParams({ page: String(wanted), pageSize: '20' })
  const clean = query.trim().slice(0, 100)
  if (clean) params.set('query', clean)
  return readAiKnowledgePage(await authSession.curriculumRequest(`admin/ai/knowledge?${params}`))
}
export async function readAiKnowledge(id: string): Promise<AiKnowledgeDetailView> {
  return readAiKnowledgeDetail(await authSession.curriculumRequest(`admin/ai/knowledge/${pathId(id)}`))
}
export async function createAiKnowledge(input: AiKnowledgeInput): Promise<AiKnowledgeView> {
  return readAiKnowledgeView(await authSession.curriculumRequest('admin/ai/knowledge', 'POST', { ...knowledgeBody(input), version: null }))
}
export async function updateAiKnowledge(id: string, input: AiKnowledgeInput): Promise<AiKnowledgeView> {
  return readAiKnowledgeView(await authSession.curriculumRequest(`admin/ai/knowledge/${pathId(id)}`, 'PUT', knowledgeBody(input)))
}
export async function transitionAiKnowledge(id: string, action: AiKnowledgeTransitionAction, version: string): Promise<AiKnowledgeView> {
  return readAiKnowledgeView(await authSession.curriculumRequest(`admin/ai/knowledge/${pathId(id)}/transition`, 'POST', { action, version }))
}
export async function embedAiKnowledge(id: string): Promise<AiKnowledgeDetailView> {
  return readAiKnowledgeDetail(await authSession.curriculumRequest(`admin/ai/knowledge/${pathId(id)}/embed`, 'POST', { keyId: null }, importTimeoutMs))
}
export async function importAiKnowledgeResource(jlptLevel: string | null): Promise<AiImportResult> {
  return readAiImportResult(await authSession.curriculumRequest('admin/ai/knowledge/import/resource', 'POST', { jlptLevel: levelValue(jlptLevel) }, importTimeoutMs))
}
export async function importAiKnowledgeWeb(urls: string[], kind: AiKnowledgeKindName | null, jlptLevel: string | null): Promise<AiImportResult> {
  return readAiImportResult(await authSession.curriculumRequest('admin/ai/knowledge/import/web', 'POST', { urls: cleanUrls(urls), kind: kindValue(kind), jlptLevel: levelValue(jlptLevel) }, importTimeoutMs))
}
export async function importAiKnowledgeYouTube(urls: string[], kind: AiKnowledgeKindName | null, jlptLevel: string | null, transcript: string | null): Promise<AiImportResult> {
  const cleanTranscript = transcript?.trim() ? transcript.slice(0, 200000) : null
  return readAiImportResult(await authSession.curriculumRequest('admin/ai/knowledge/import/youtube', 'POST', { urls: cleanUrls(urls), kind: kindValue(kind), jlptLevel: levelValue(jlptLevel), transcript: cleanTranscript }, importTimeoutMs))
}

// Same shape and semantics as useLearningRead, gated on the 'ai.use' permission.
export function useAiRead<T>(path: string, read: (value: unknown) => T) {
  const { user } = useAuth()
  const allowed = !!user?.permissions.includes('ai.use')
  const [retry, setRetry] = useState(0)
  const [result, setResult] = useState<{ key: string; data?: T; error?: string; status?: number }>({ key: '' })
  const key = JSON.stringify([path, user?.id, user?.permissions, retry])
  useEffect(() => {
    if (!allowed) return
    let current = true
    void authSession.curriculumRequest(path).then(read)
      .then(data => { if (current) setResult({ key, data }) })
      .catch(failure => {
        if (current) setResult({ key, error: failure instanceof Error ? failure.message : 'Chưa tải được dữ liệu AI. Hãy thử lại.',
          status: failure && typeof failure === 'object' && 'status' in failure ? Number(failure.status) : 0 })
      })
    return () => { current = false }
  }, [path, read, key, allowed])
  return {
    identity: key, allowed, loading: allowed && result.key !== key,
    data: allowed && result.key === key ? result.data : undefined,
    error: result.key === key ? result.error : undefined,
    status: result.key === key ? result.status : undefined,
    reload: () => setRetry(x => x + 1),
  }
}
