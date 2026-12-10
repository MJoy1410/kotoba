import type { Page } from '@playwright/test'
import { mockApi } from './mock-api'
export const courseId = '12000000-0000-0000-0000-000000000001'
export const lessonId = '12000000-0000-0000-0000-000000000002'
export const wordId = '12000000-0000-0000-0000-000000000003'
export const kanaId = '12000000-0000-0000-0000-000000000004'
export const companyId = '12000000-0000-0000-0000-000000000005'
export const hiddenId = '12000000-0000-0000-0000-000000000099'
const version = '12000000-0000-0000-0000-000000000006'
const metadata = { status: 'Published', archivedAt: null, publishedAt: '2026-12-10T00:00:00Z', createdAt: '2026-12-10T00:00:00Z', updatedAt: '2026-12-10T00:00:00Z', sortOrder: 1, version }
export const sourceExample = { sentenceJa: '私は会社員です。', reading: 'わたしはかいしゃいんです。', translationVi: 'Tôi là nhân viên công ty.', sortOrder: 0,
  segments: [{ text: '私', reading: 'わたし', vocabularyId: wordId }, { text: 'は', reading: null, vocabularyId: null }, { text: '会社員', reading: 'かいしゃいん', vocabularyId: companyId }, { text: 'です。', reading: null, vocabularyId: null }] }
const baseEntry = { surface: '私', reading: 'わたし', meaningVi: 'Tôi, ngôi thứ nhất', partOfSpeech: 'Đại từ', jlptLevel: 'N5', usageNote: 'Nguồn bài 1, phần xưng hô.', version, examples: [sourceExample] }
export const entries = [
  { ...baseEntry, id: wordId },
  { ...baseEntry, id: kanaId, surface: 'あなた', reading: 'あなた', meaningVi: 'Bạn, anh, chị', examples: [] },
  { ...baseEntry, id: companyId, surface: '会社員', reading: 'かいしゃいん', meaningVi: 'Nhân viên công ty', partOfSpeech: 'Danh từ', examples: [{ ...sourceExample, segments: [] }] },
]
const lessons = [
  { ...metadata, id: lessonId, courseId, slug: 'bai-1', title: 'Bài 1: Tên của bạn là gì?', summary: 'Giới thiệu bản thân và chào hỏi.' },
  { ...metadata, id: '12000000-0000-0000-0000-000000000012', courseId, slug: 'bai-2', title: 'Bài 2: Bạn đến từ đâu?', summary: 'Quê quán và quốc tịch.', sortOrder: 2 },
  { ...metadata, id: '12000000-0000-0000-0000-000000000025', courseId, slug: 'bai-25', title: 'Bài 25: Học tự do', summary: 'Chọn bài sau mà không cần học bài trước.', sortOrder: 25 },
]
export function sourceContent() {
  return structuredClone({ lesson: lessons[0], vocabulary: entries.map((entry, i) => ({ entry, sortOrder: i, category: 'Từ trong bài' })),
    grammar: [{ id: '12000000-0000-0000-0000-000000000020', title: 'N1 là N2', pattern: 'N1 は N2 です。', explanationVi: 'Giới thiệu thông tin cá nhân. Trợ từ は đọc là わ.', sortOrder: 0,
      examples: [sourceExample, { sentenceJa: 'あなたです。', reading: 'あなたです。', translationVi: 'Là bạn.', sortOrder: 1, segments: [{ text: 'あなた', reading: null, vocabularyId: kanaId }, { text: 'です。', reading: null, vocabularyId: null }] }] }] })
}
export async function learningApi(page: Page, options: {
  role?: 'Learner' | 'Moderator' | 'Admin'; anonymous?: boolean
  empty?: boolean; contentError?: number; courseError?: number; lookupError?: number
  brokenAnnotation?: boolean; unknownTarget?: boolean; longTitle?: boolean
} = {}) {
  await mockApi(page, options.anonymous ? {} : { role: options.role ?? 'Learner' })
  const calls: string[] = []
  let lookupError = options.lookupError
  const content = sourceContent()
  if (options.brokenAnnotation) content.vocabulary[0].entry.examples[0].segments[0].text = '彼'
  if (options.unknownTarget) content.vocabulary[0].entry.examples[0].segments[0].vocabularyId = hiddenId
  await page.route('https://localhost:7041/api/**', async route => {
    const url = new URL(route.request().url())
    const path = url.pathname
    if (path.startsWith('/api/auth/')) return route.fallback()
    calls.push(`${route.request().method()} ${path}${url.search}`)
    const respond = (json: unknown, status = 200) => route.fulfill({ json, status })
    if (path === '/api/courses') {
      if (options.courseError) return respond({ code: 'server_error' }, options.courseError)
      const q = (url.searchParams.get('query') ?? '').toLowerCase()
      const items = options.empty || q && !'tiếng nhật n5'.includes(q) ? [] : [{ ...metadata, id: courseId, slug: 'jlpt-n5', title: 'Tiếng Nhật N5', description: 'Học tiếng Nhật qua những câu chuyện nhỏ.', jlptLevel: 'N5' }]
      return respond({ items, page: 1, pageSize: 12, total: items.length })
    }
    if (path === `/api/courses/${courseId}/lessons`) {
      const q = (url.searchParams.get('query') ?? '').toLowerCase()
      const items = options.empty ? [] : lessons.filter(l => l.title.toLowerCase().includes(q) || l.slug.includes(q))
      return respond({ items: options.longTitle ? items.map(l => ({ ...l, title: 'Tiếng Nhật 日本語 '.repeat(10) })) : items, page: 1, pageSize: 20, total: items.length })
    }
    if (path.startsWith('/api/lessons/') && path.endsWith('/content')) {
      if (options.contentError) return respond({ code: options.contentError === 404 ? 'curriculum.not_found' : 'server_error' }, options.contentError)
      const lesson = lessons.find(l => path.includes(l.id))
      if (!lesson) return respond({ code: 'curriculum.not_found' }, 404)
      return respond({ ...content, lesson, ...(options.empty ? { vocabulary: [], grammar: [] } : {}) })
    }
    if (path.startsWith('/api/vocabulary/')) {
      if (lookupError) return respond({ code: lookupError === 404 ? 'curriculum.not_found' : 'server_error' }, lookupError)
      if (path.endsWith('/kanji')) {
        const entry = entries.find(e => path === `/api/vocabulary/${e.id}/kanji`)
        return entry ? respond({ vocabularyId: entry.id, version, items: [] }) : respond({ code: 'curriculum.not_found' }, 404)
      }
      const entry = entries.find(e => path === `/api/vocabulary/${e.id}`)
      return entry ? respond(entry) : respond({ code: 'curriculum.not_found' }, 404)
    }
    return route.fallback()
  })
  return { calls, setLookupError: (value?: number) => { lookupError = value } }
}
