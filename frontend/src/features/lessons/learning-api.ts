import { useEffect, useState } from 'react'
import { authSession } from '../auth/auth-session'
import { useAuth } from '../auth/use-auth'
import type { ContentPage, ContentRow } from '../curriculum/types'
import { readPage, readRow } from '../curriculum/types'
import type { ContentExample, GrammarPoint, LessonContent, SentenceSegment, VocabularyEntry } from '../curriculum/content-types'
import { isJlptLevel } from '../curriculum/jlpt-levels'

const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i
const text = (value: unknown, max: number) => typeof value === 'string' && value.length > 0 && value.length <= max
const invalid = () => new Error('Nội dung nhận được chưa hợp lệ. Hãy tải lại hoặc quay về danh sách bài học.')

export function safeSegments(example: ContentExample): SentenceSegment[] {
  const segments: unknown = example.segments
  if (!Array.isArray(segments) || segments.length > 200 || segments.some(s => !s || !text(s.text, 2000)
    || s.reading !== null && (typeof s.reading !== 'string' || !s.reading.trim() || s.reading.length > 2000)
    || s.vocabularyId !== null && (typeof s.vocabularyId !== 'string' || !uuid.test(s.vocabularyId)))) return []
  if (segments.map(s => s.text).join('') !== example.sentenceJa) return []
  return segments
}
function examples(value: unknown): ContentExample[] {
  if (!Array.isArray(value) || value.length > 20) throw invalid()
  return value.map(e => {
    if (!e || !text(e.sentenceJa, 2000) || !text(e.reading, 2000) || !text(e.translationVi, 2000) || !Number.isInteger(e.sortOrder)) throw invalid()
    const result = { ...e, segments: e.segments ?? [] } as ContentExample
    return { ...result, segments: safeSegments(result) }
  })
}
export function readLearningEntry(value: unknown): VocabularyEntry {
  const v = value as VocabularyEntry | null
  if (!v || !uuid.test(v.id) || !text(v.surface, 120) || !text(v.reading, 200) || !text(v.meaningVi, 4000)
    || !text(v.partOfSpeech, 40) || !isJlptLevel(v.jlptLevel) || !uuid.test(v.version)
    || v.usageNote !== null && (typeof v.usageNote !== 'string' || v.usageNote.length > 4000)) throw invalid()
  return { ...v, examples: examples(v.examples) }
}
export function readLearningContent(value: unknown): LessonContent {
  const data = value as LessonContent | null
  if (!data || !Array.isArray(data.vocabulary) || data.vocabulary.length > 300 || !Array.isArray(data.grammar) || data.grammar.length > 50) throw invalid()
  const lesson = readRow(data.lesson)
  if (!uuid.test(lesson.id) || lesson.status !== 'Published' || lesson.archivedAt !== null || !uuid.test(lesson.courseId ?? '')) throw invalid()
  const vocabulary = data.vocabulary.map(v => {
    if (!v || !Number.isInteger(v.sortOrder) || v.category !== null && typeof v.category !== 'string') throw invalid()
    return { ...v, entry: readLearningEntry(v.entry) }
  })
  const grammar = data.grammar.map((g: GrammarPoint) => {
    if (!g || !uuid.test(g.id) || !text(g.title, 200) || !text(g.pattern, 2000) || !text(g.explanationVi, 12000) || !Number.isInteger(g.sortOrder)) throw invalid()
    return { ...g, examples: examples(g.examples) }
  })
  return { lesson, vocabulary, grammar }
}
export function readPublishedPage(value: unknown): ContentPage {
  const page = readPage(value)
  if (page.total < 0 || page.page < 1 || page.pageSize < 1 || page.pageSize > 100 || page.items.length > page.pageSize
    || page.items.some(v => !uuid.test(v.id) || v.status !== 'Published' || v.archivedAt !== null)) throw invalid()
  return page
}
export function useLearningRead<T>(path: string, read: (value: unknown) => T) {
  const { user } = useAuth()
  const allowed = !!user?.permissions.includes('learning.use')
  const [retry, setRetry] = useState(0)
  const [result, setResult] = useState<{ key: string; data?: T; error?: string; status?: number }>({ key: '' })
  const key = JSON.stringify([path, user?.id, user?.permissions, retry])
  useEffect(() => {
    if (!allowed) return
    let current = true
    void authSession.curriculumRequest(path).then(read)
      .then(data => { if (current) setResult({ key, data }) })
      .catch(failure => {
        if (current) setResult({ key, error: failure instanceof Error ? failure.message : 'Chưa tải được nội dung. Hãy thử lại.',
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
export function learningQuery(value: string | null) { return (value ?? '').slice(0, 100) }
export function learningPage(value: string | null) { const n = Number(value ?? 1); return Number.isInteger(n) && n > 0 && n <= 100000 ? n : 1 }
export function matchesWord(entry: VocabularyEntry, query: string) {
  const q = query.trim().normalize('NFKC').toLocaleLowerCase('vi')
  return [entry.surface, entry.reading, entry.meaningVi, entry.partOfSpeech].some(s => s.normalize('NFKC').toLocaleLowerCase('vi').includes(q))
}
export type PublishedLesson = ContentRow
