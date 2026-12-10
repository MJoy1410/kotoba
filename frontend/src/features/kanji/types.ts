import type { ContentExample, VocabularyLink } from '../curriculum/content-types'
import { readEntry } from '../curriculum/content-types'

export interface Kanji {
  id: string; character: string; hanViet: string; meaningVi: string; onReadings: string[]; kunReadings: string[]
  strokeCount: number | null; mnemonic: string | null; jlptLevel: string; archivedAt: string | null; version: string
}
export interface KanjiLesson {
  id: string; courseId: string; slug: string; title: string; description: string | null; sortOrder: number
  status: string; publishedAt: string | null; archivedAt: string | null; version: string
}
export interface Page<T> { items: T[]; page: number; pageSize: number; total: number }
export interface KanjiGroup { kanjiId: string; vocabulary: VocabularyLink[]; examples: ContentExample[] }
export interface KanjiContent { lesson: KanjiLesson; items: { entry: Kanji; sortOrder: number }[]; groups: KanjiGroup[] }
export interface WordKanji { vocabularyId: string; version: string; items: Kanji[] }
export function readKanji(value: unknown): Kanji {
  const k = value as Kanji | null
  if (!k || typeof k.id !== 'string' || typeof k.character !== 'string' || typeof k.hanViet !== 'string'
    || typeof k.meaningVi !== 'string' || typeof k.version !== 'string' || !Array.isArray(k.onReadings) || !k.onReadings.every(x => typeof x === 'string')
    || !Array.isArray(k.kunReadings) || !k.kunReadings.every(x => typeof x === 'string')) throw new Error('Dữ liệu kanji không hợp lệ. Hãy tải lại.')
  return k
}
export function readKanjiPage(value: unknown): Page<Kanji> { return readPage(value, readKanji) }
export function readLesson(value: unknown): KanjiLesson {
  const l = value as KanjiLesson | null
  if (!l || typeof l.id !== 'string' || typeof l.courseId !== 'string' || typeof l.title !== 'string' || typeof l.version !== 'string'
    || !['Draft', 'Published'].includes(l.status) || !Number.isInteger(l.sortOrder)) throw new Error('Dữ liệu bài kanji không hợp lệ.')
  return l
}
export function readLessonPage(value: unknown): Page<KanjiLesson> { return readPage(value, readLesson) }
export function readPage<T>(value: unknown, read: (v: unknown) => T): Page<T> {
  const p = value as Page<unknown> | null
  if (!p || !Array.isArray(p.items) || !Number.isInteger(p.total) || p.total < 0 || !Number.isInteger(p.page) || p.page < 1
    || !Number.isInteger(p.pageSize) || p.pageSize < 1 || p.pageSize > 100) throw new Error('Danh sách không hợp lệ.')
  return { ...p, items: p.items.map(read) }
}
export function readContent(value: unknown): KanjiContent {
  const c = value as KanjiContent | null
  if (!c || !Array.isArray(c.items) || c.items.some(i => !i || !Number.isInteger(i.sortOrder))) throw new Error('Nội dung kanji không hợp lệ.')
  const groups = c.groups ?? []
  if (!Array.isArray(groups) || groups.some(g => !g || typeof g.kanjiId !== 'string' || !Array.isArray(g.vocabulary) || !Array.isArray(g.examples))) throw new Error('Nội dung từ ghép/ví dụ không hợp lệ.')
  for (const g of groups) {
    g.vocabulary.forEach(v => readEntry(v.entry))
    if (g.examples.some(e => !e || typeof e.sentenceJa !== 'string' || typeof e.reading !== 'string' || typeof e.translationVi !== 'string')) throw new Error('Ví dụ kanji không hợp lệ.')
  }
  return { lesson: readLesson(c.lesson), items: c.items.map(i => ({ ...i, entry: readKanji(i.entry) })), groups }
}
export function readWordKanji(value: unknown): WordKanji {
  const w = value as WordKanji | null
  if (!w || typeof w.vocabularyId !== 'string' || typeof w.version !== 'string' || !Array.isArray(w.items)) throw new Error('Liên kết kanji không hợp lệ.')
  return { ...w, items: w.items.map(readKanji) }
}
