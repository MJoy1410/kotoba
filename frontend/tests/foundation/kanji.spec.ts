import { test, expect } from '@playwright/test'
import type { Page } from '@playwright/test'
import AxeBuilder from '@axe-core/playwright'
import { mockApi } from './mock-api'
import { entries, courseId, wordId } from './learning-fixtures'

const id = '14000000-0000-0000-0000-000000000001'
const lessonId = '14000000-0000-0000-0000-000000000002'
const version = '14000000-0000-0000-0000-000000000003'
const kanji = { id, character: '私', hanViet: 'Tư', meaningVi: 'Tôi; riêng tư', onReadings: ['シ'], kunReadings: ['わたし', 'わたくし'], strokeCount: 7, mnemonic: 'Phần của riêng mình.', jlptLevel: 'N5', archivedAt: null, version }
const lesson = { id: lessonId, courseId, slug: 'kanji-1', title: 'Kanji đầu tiên', description: 'Học chữ và tra từ.', sortOrder: 0, status: 'Draft', archivedAt: null, publishedAt: null, version }
const course = { kind: 'Kanji', id: courseId, slug: 'n5', title: 'Tiếng Nhật N5', jlptLevel: 'N5', description: null, status: 'Published', archivedAt: null, sortOrder: 0, version }
const pageOf = (items: unknown[]) => ({ items, page: 1, pageSize: 20, total: items.length })
async function api(page: Page, role: 'Moderator' | 'Learner' = 'Moderator', options: { empty?: boolean; conflict?: boolean; hidden?: boolean } = {}) {
  await mockApi(page, { role })
  let selected: typeof kanji[] = []
  let published = role === 'Learner'
  const calls: { path: string; body: unknown }[] = []
  await page.route('**/api/**', async route => {
    const req = route.request(); const path = new URL(req.url()).pathname; const write = req.method() !== 'GET'
    if (path.startsWith('/api/auth/')) return route.fallback()
    if (write) calls.push({ path, body: req.postDataJSON() })
    const send = (data: unknown, status = 200) => route.fulfill({ json: data, status })
    if (path === '/api/admin/kanji') return send(write ? kanji : pageOf(options.empty ? [] : [kanji]), write ? 201 : 200)
    if (path === `/api/admin/kanji/${id}`) return options.conflict ? send({ code: 'curriculum.changed' }, 409) : send(kanji)
    if (path === `/api/admin/courses/${courseId}`) return send(course)
    if (path === `/api/admin/courses/${courseId}/kanji-lessons`) return send(write ? lesson : pageOf([ { ...lesson, status: published ? 'Published' : 'Draft' } ]), write ? 201 : 200)
    if (path === `/api/admin/kanji-lessons/${lessonId}`) return send({ lesson: { ...lesson, status: published ? 'Published' : 'Draft' }, items: selected.map((entry, sortOrder) => ({ entry, sortOrder })) })
    if (path.endsWith(`/kanji-lessons/${lessonId}/items`)) { selected = [kanji]; return send({ lesson, items: [{ entry: kanji, sortOrder: 0 }] }) }
    if (path.endsWith(`/kanji-lessons/${lessonId}/publish`)) { published = true; return send({ ...lesson, status: 'Published' }) }
    if (path === '/api/admin/vocabulary') return send(pageOf([entries[0]]))
    if (path === `/api/admin/vocabulary/${wordId}/kanji`) return send({ vocabularyId: wordId, version, items: selected })
    if (path === '/api/courses') return send(pageOf([course]))
    if (path === `/api/courses/${courseId}/kanji-lessons`) return send(pageOf(options.empty ? [] : [{ ...lesson, status: 'Published' }]))
    if (path === `/api/kanji-lessons/${lessonId}`) return send({ lesson: { ...lesson, status: 'Published' }, items: [{ entry: kanji, sortOrder: 0 }] })
    if (path === `/api/kanji/${id}`) return options.hidden ? send({ code: 'curriculum.not_found' }, 404) : send(kanji)
    if (path === `/api/kanji/${id}/vocabulary`) return send(pageOf([entries[0]]))
    if (path === `/api/vocabulary/${wordId}`) return send(entries[0])
    if (path === `/api/vocabulary/${wordId}/kanji`) return send({ vocabularyId: wordId, version, items: options.empty ? [] : [kanji] })
    return send({ code: 'unexpected_kanji_request' }, 500)
  })
  return calls
}

test('Moderator creates a character with authored readings', async ({ page }) => {
  const calls = await api(page)
  await page.goto('/admin/kanji')
  await page.getByRole('button', { name: 'Thêm kanji', exact: true }).click()
  await page.getByLabel('Chữ kanji', { exact: true }).fill('私')
  await page.getByLabel('Âm Hán Việt', { exact: true }).fill('Tư')
  await page.getByLabel('Nghĩa tiếng Việt', { exact: true }).fill('Tôi; riêng tư')
  await page.getByLabel('Âm On', { exact: true }).fill('シ')
  await page.getByLabel('Âm Kun', { exact: true }).fill('わたし, わたくし')
  await page.getByLabel('Số nét (1–64)').fill('7')
  await page.getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  expect(calls[0].body).toMatchObject({ character: '私', onReadings: ['シ'], kunReadings: ['わたし', 'わたくし'], strokeCount: 7 })
})

test('Moderator selects ordered items and publishes kanji lesson', async ({ page }) => {
  const calls = await api(page)
  await page.goto(`/admin/courses/${courseId}/kanji-lessons`)
  await page.getByRole('link', { name: 'Nội dung bài', exact: true }).click()
  await page.getByRole('button', { name: 'Chọn và sắp chữ' }).click()
  await page.getByRole('button', { name: 'Thêm 私 — Tư', exact: true }).click()
  await page.getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  expect(calls[0].body).toMatchObject({ version, items: [{ kanjiId: id, sortOrder: 0 }] })
  await page.getByRole('link', { name: 'Về danh sách bài học', exact: true }).click()
  await page.getByRole('button', { name: 'Xuất bản', exact: true }).click()
  await page.getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  await expect(page.getByText('Đã xuất bản', { exact: true })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Chỉnh sửa', exact: true })).toBeDisabled()
  await page.getByRole('link', { name: 'Nội dung bài', exact: true }).click()
  await expect(page.getByRole('button', { name: 'Chọn và sắp chữ' })).toBeDisabled()
})

test('Vocabulary links use vocabulary version and explicit selected IDs', async ({ page }) => {
  const calls = await api(page)
  await page.goto('/admin/vocabulary')
  await page.getByRole('button', { name: 'Liên kết kanji: 私', exact: true }).click()
  await page.getByRole('button', { name: 'Thêm 私 — Tư', exact: true }).click()
  await page.getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  expect(calls[0].body).toMatchObject({ version, kanjiIds: [id] })
})

for (const width of [375, 1440]) test(`Learner browses independent kanji and reverse word lookup at ${width}px`, async ({ page }) => {
  await api(page, 'Learner')
  await page.setViewportSize({ width, height: 900 })
  await page.goto('/learn/kanji')
  await page.getByRole('link', { name: 'Tiếng Nhật N5', exact: true }).click()
  await page.getByRole('link', { name: 'Học Kanji đầu tiên', exact: true }).click()
  await page.getByRole('link', { name: 'Tra chữ và từ liên quan ↗', exact: true }).click()
  await expect(page.getByRole('heading', { name: 'Kanji 私 · Tư' })).toBeVisible()
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
  expect((await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa']).analyze()).violations).toEqual([])
  await page.screenshot({ path: `../output/kot14/kanji-${width}.png`, fullPage: true })
  await page.getByRole('button', { name: '私 · わたし', exact: true }).click()
  await page.getByRole('button', { name: 'Xem chi tiết', exact: true }).click()
  await expect(page.getByRole('link', { name: '私 Tư', exact: true })).toBeVisible()
  await page.keyboard.press('Escape')
  await expect(page.getByRole('button', { name: '私 · わたし', exact: true })).toBeFocused()
})

test('Stale character save blocks retry until library reload', async ({ page }) => {
  await api(page, 'Moderator', { conflict: true })
  await page.goto('/admin/kanji')
  await page.getByRole('button', { name: 'Sửa 私', exact: true }).click()
  await page.getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  await expect(page.getByRole('dialog').getByRole('alert')).toContainText('Nội dung đã thay đổi')
  await expect(page.getByRole('button', { name: 'Lưu nội dung', exact: true })).toBeDisabled()
  await page.keyboard.press('Escape')
  await expect(page.getByRole('button', { name: 'Sửa 私', exact: true })).toBeDisabled()
  await page.getByRole('button', { name: 'Tải lại thư viện', exact: true }).click()
  await expect(page.getByRole('button', { name: 'Sửa 私', exact: true })).toBeEnabled()
})

test('Learner sees empty and hidden states and cannot open editorial', async ({ page }) => {
  await api(page, 'Learner', { empty: true, hidden: true })
  await page.goto(`/learn/kanji/courses/${courseId}`)
  await expect(page.getByRole('heading', { name: 'Chưa có bài kanji xuất bản' })).toBeVisible()
  await page.goto(`/learn/kanji/${id}`)
  await expect(page.getByRole('alert')).toContainText('Nội dung chưa được xuất bản')
  await page.goto('/admin/kanji')
  await expect(page.getByRole('heading', { name: 'Bạn không có quyền biên soạn kanji' })).toBeVisible()
})
