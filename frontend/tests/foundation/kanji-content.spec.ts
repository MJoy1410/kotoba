import { test, expect } from '@playwright/test'
import AxeBuilder from '@axe-core/playwright'
import { mockApi } from './mock-api'

const kid = '16000000-0000-0000-0000-000000000001', lessonId = '16000000-0000-0000-0000-000000000002'
const wordId = '16000000-0000-0000-0000-000000000003', version = '16000000-0000-0000-0000-000000000004'
const k = { id: kid, character: '一', hanViet: 'NHẤT', meaningVi: 'Một', onReadings: ['イチ', 'イッ'], kunReadings: ['ひと'], strokeCount: 1, mnemonic: 'Một ngón tay', jlptLevel: 'N5', archivedAt: null, version }
const word = { id: wordId, version, surface: '一人', reading: 'ひとり', meaningVi: 'Một người', partOfSpeech: 'Từ/cụm từ', jlptLevel: 'N5', usageNote: null, examples: [] }
const lesson = { id: lessonId, courseId: '16000000-0000-0000-0000-000000000005', title: 'Bài 1: Số đếm (1)', slug: 'kanji-1', status: 'Draft', sortOrder: 1, archivedAt: null, version }
const example = { sentenceJa: '一人です。', reading: 'ひとりです。', translationVi: 'Là một người.', sortOrder: 0, segments: [] }

for (const width of [375, 1440]) test(`Moderator edits kanji compounds and lesson examples at ${width}px`, async ({ page }) => {
  await mockApi(page, { role: 'Moderator' })
  await page.setViewportSize({ width, height: 1000 })
  let groups = [{ kanjiId: kid, vocabulary: [{ entry: word, sortOrder: 0, category: 'Kun' }], examples: [example] }]
  let body: unknown
  await page.route('**/api/admin/kanji-lessons/**', route => {
    if (route.request().method() === 'PUT') {
      body = route.request().postDataJSON()
      const input = route.request().postDataJSON()
      groups = [{ ...groups[0], examples: input.groups[0].examples }]
    }
    return route.fulfill({ json: { lesson, items: [{ entry: k, sortOrder: 0 }], groups } })
  })
  await page.route('**/api/admin/kanji/*/vocabulary**', route => route.fulfill({ json: { items: [word], page: 1, pageSize: 20, total: 1 } }))
  await page.goto(`/admin/kanji-lessons/${lessonId}/content`)
  await expect(page.getByText('Bản nháp · 1 từ ghép · 1 ví dụ', { exact: true })).toBeVisible()
  const heading = page.locator('.kanji-content-workspace > .content-heading').first()
  await expect(heading.getByRole('link', { name: 'Mở thư viện từ vựng', exact: true })).toHaveAttribute('href', '/admin/vocabulary')
  await expect(heading.getByRole('link', { name: 'PDF của bài', exact: true })).toHaveAttribute('href', `/admin/kanji-lessons/${lessonId}/media`)
  await expect(page.getByRole('navigation', { name: 'Đường dẫn biên soạn' }).getByRole('link')).toHaveCount(1)
  await expect(page.getByText('一人 · ひとり', { exact: true })).toBeVisible()
  const kunPanel = page.getByRole('region', { name: 'Âm Kun', exact: true })
  const onPanel = page.getByRole('region', { name: 'Âm On', exact: true })
  await expect(kunPanel.getByText('一人 · ひとり', { exact: true })).toBeVisible()
  await expect(onPanel.getByText('Chưa có từ ghép nhóm On.', { exact: true })).toBeVisible()
  const image = page.getByRole('img', { name: 'Gợi nhớ chữ 一: Một ngón tay', exact: true })
  await expect(image).toBeVisible()
  await expect.poll(() => image.evaluate((i: HTMLImageElement) => i.naturalWidth)).toBeGreaterThan(0)
  const onBox = (await onPanel.boundingBox())!, kunBox = (await kunPanel.boundingBox())!
  expect(width > 640 ? Math.abs(onBox.y - kunBox.y) < 2 && kunBox.x > onBox.x : kunBox.y > onBox.y && Math.abs(kunBox.x - onBox.x) < 2).toBe(true)
  await page.getByRole('button', { name: 'Sửa từ ghép và ví dụ' }).click()
  await page.getByLabel('Bản dịch ví dụ 1', { exact: true }).fill('Chỉ có một người.')
  await page.getByRole('button', { name: 'Thêm ví dụ', exact: true }).click()
  await page.getByLabel('Câu Nhật 2', { exact: true }).fill('一人で　行きます。')
  await page.getByLabel('Cách đọc câu 2', { exact: true }).fill('ひとりで いきます。')
  await page.getByLabel('Bản dịch ví dụ 2', { exact: true }).fill('Tôi đi một mình.')
  expect((await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa']).analyze()).violations).toEqual([])
  await page.getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  expect(body).toMatchObject({ version, groups: [{ kanjiId: kid, vocabulary: [{ vocabularyId: wordId }], examples: [{ translationVi: 'Chỉ có một người.' }, { sentenceJa: '一人で　行きます。', sortOrder: 1 }] }] })
  await expect(page.getByText('Bản nháp · 1 từ ghép · 2 ví dụ', { exact: true })).toBeVisible()
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
  await page.screenshot({ path: `../output/kot14-content/editor-${width}.png`, fullPage: true })
})

test('Learner reads kanji-only compounds, full sentence reading and reverse lookup', async ({ page }) => {
  await mockApi(page, { role: 'Learner' })
  await page.route(`**/api/kanji-lessons/${lessonId}`, route => route.fulfill({ json: { lesson: { ...lesson, status: 'Published' }, items: [{ entry: k, sortOrder: 0 }], groups: [{ kanjiId: kid, vocabulary: [{ entry: word, sortOrder: 0, category: 'Kun' }], examples: [example] }] } }))
  await page.route(`**/api/vocabulary/${wordId}`, route => route.fulfill({ json: word }))
  await page.route(`**/api/vocabulary/${wordId}/kanji`, route => route.fulfill({ json: { vocabularyId: wordId, version, items: [k] } }))
  await page.goto(`/learn/kanji/lessons/${lessonId}`)
  await expect(page.getByRole('region', { name: 'Âm Kun', exact: true }).getByRole('button', { name: 'Tra từ 一人', exact: true })).toBeVisible()
  await expect(page.getByRole('img', { name: 'Gợi nhớ chữ 一: Một ngón tay', exact: true })).toBeVisible()
  await expect(page.getByText('一人です。', { exact: true })).toBeVisible()
  await page.getByText('Xem cách đọc cả câu', { exact: true }).click()
  await expect(page.getByText('ひとりです。', { exact: true })).toBeVisible()
  await page.getByRole('button', { name: 'Tra từ 一人', exact: true }).click()
  await expect(page.getByRole('dialog').locator('.lookup-reading')).toHaveText('ひとり')
  await page.getByRole('button', { name: 'Xem chi tiết', exact: true }).click()
  await expect(page.getByRole('link', { name: '一 NHẤT', exact: true })).toHaveAttribute('href', `/learn/kanji/${kid}`)
  await page.keyboard.press('Escape')
  await expect(page.getByRole('button', { name: 'Tra từ 一人', exact: true })).toBeFocused()
})

test('Published kanji content is read-only for Moderator and stale save requires reload', async ({ page }) => {
  await mockApi(page, { role: 'Moderator' })
  let published = true
  await page.route('**/api/admin/kanji-lessons/**', route => route.request().method() === 'PUT' ? route.fulfill({ status: 409, json: { code: 'curriculum.changed' } }) : route.fulfill({ json: { lesson: { ...lesson, status: published ? 'Published' : 'Draft' }, items: [{ entry: k, sortOrder: 0 }], groups: [] } }))
  await page.route('**/api/admin/kanji/*/vocabulary**', route => route.fulfill({ json: { items: [], page: 1, pageSize: 20, total: 0 } }))
  await page.goto(`/admin/kanji-lessons/${lessonId}/content`)
  await expect(page.getByRole('button', { name: 'Sửa từ ghép và ví dụ' })).toBeDisabled()
  published = false
  await page.getByRole('button', { name: 'Tải lại nội dung' }).click()
  await page.getByRole('button', { name: 'Sửa từ ghép và ví dụ' }).click()
  await page.getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  await expect(page.getByRole('dialog').getByRole('alert')).toContainText('Nội dung đã thay đổi')
  await expect(page.getByRole('button', { name: 'Lưu nội dung', exact: true })).toBeDisabled()
})
