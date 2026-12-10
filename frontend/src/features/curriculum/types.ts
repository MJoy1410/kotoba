export interface ContentRow {
  id: string
  slug: string
  title: string
  status: 'Draft' | 'Published'
  sortOrder: number
  publishedAt: string | null
  archivedAt: string | null
  version: string
  description?: string | null
  kind?: 'Japanese' | 'Kanji'
  jlptLevel?: string
  summary?: string | null
  courseId?: string
}
export interface ContentPage {
  items: ContentRow[]
  page: number
  pageSize: number
  total: number
}
export function readRow(value: unknown): ContentRow {
  const row = value as ContentRow | null
  if (!row || typeof row.id !== 'string' || typeof row.title !== 'string' || typeof row.slug !== 'string'
    || typeof row.version !== 'string' || !['Draft', 'Published'].includes(row.status)
    || !Number.isInteger(row.sortOrder) || (row.archivedAt !== null && typeof row.archivedAt !== 'string'))
    throw new Error('Nội dung API không hợp lệ. Hãy tải lại.')
  if (row.kind !== undefined && row.kind !== 'Japanese' && row.kind !== 'Kanji') throw new Error('Loại khóa học không hợp lệ.')
  return { ...row, kind: row.kind ?? 'Japanese' }
}
export function readPage(value: unknown): ContentPage {
  const data = value as ContentPage | null
  if (!data || !Array.isArray(data.items) || !Number.isInteger(data.total) || !Number.isInteger(data.page)
    || !Number.isInteger(data.pageSize)) throw new Error('Danh sách không hợp lệ. Hãy tải lại.')
  return { ...data, items: data.items.map(readRow) }
}
