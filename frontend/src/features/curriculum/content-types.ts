import type { ContentRow } from './types'
export interface SentenceSegment { text: string; reading: string | null; vocabularyId: string | null }
export interface ContentExample { id?: string; sentenceJa: string; reading: string; translationVi: string; sortOrder: number; segments: SentenceSegment[] }
export interface VocabularyEntry {
  id: string; surface: string; reading: string; meaningVi: string; partOfSpeech: string
  jlptLevel: string; usageNote: string | null; version: string; examples: ContentExample[]
}
export interface VocabularyPage { items: VocabularyEntry[]; page: number; pageSize: number; total: number }
export interface VocabularyLink { entry: VocabularyEntry; sortOrder: number; category: string | null }
export interface GrammarPoint { id: string; title: string; pattern: string; explanationVi: string; sortOrder: number; examples: ContentExample[] }
export interface LessonContent { lesson: ContentRow; vocabulary: VocabularyLink[]; grammar: GrammarPoint[] }
export function readEntry(value: unknown): VocabularyEntry {
  const row = value as VocabularyEntry | null
  if (!row || typeof row.id !== 'string' || typeof row.surface !== 'string' || typeof row.reading !== 'string' || typeof row.meaningVi !== 'string'
    || typeof row.version !== 'string' || !Array.isArray(row.examples)) throw new Error('Dữ liệu từ vựng không hợp lệ. Hãy tải lại.')
  for (const e of row.examples) if (!e || typeof e.sentenceJa !== 'string' || !Array.isArray(e.segments)) throw new Error('Ví dụ không hợp lệ.')
  return row
}
export function readVocabularyPage(value: unknown): VocabularyPage {
  const page = value as VocabularyPage | null
  if (!page || !Array.isArray(page.items) || !Number.isInteger(page.total) || !Number.isInteger(page.pageSize)) throw new Error('Danh sách từ không hợp lệ.')
  return { ...page, items: page.items.map(readEntry) }
}
export function readContent(value: unknown): LessonContent {
  const data = value as LessonContent | null
  if (!data || typeof data.lesson?.version !== 'string' || !Array.isArray(data.vocabulary) || !Array.isArray(data.grammar)) throw new Error('Nội dung bài học không hợp lệ.')
  data.vocabulary.forEach(v => readEntry(v.entry))
  return data
}
export function exampleInput(examples: ContentExample[]) {
  return examples.map((e, i) => ({ sentenceJa: e.sentenceJa, reading: e.reading, translationVi: e.translationVi, sortOrder: i,
    segments: e.segments.map(s => ({ text: s.text, reading: s.reading || null, vocabularyId: s.vocabularyId || null })) }))
}

export function assertExamples(examples: ContentExample[]) {
  for (let i = 0; i < examples.length; i++) {
    const e = examples[i]
    if (e.segments.length && e.segments.map(s => s.text).join('') !== e.sentenceJa) throw new Error(`Ví dụ ${i + 1}: các đoạn phải ghép đúng nguyên văn câu Nhật.`)
  }
}
