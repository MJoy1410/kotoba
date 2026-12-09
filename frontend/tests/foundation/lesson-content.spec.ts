import { test, expect } from '@playwright/test'
import AxeBuilder from '@axe-core/playwright'
import { mockApi } from './mock-api'
const id = '11000000-0000-0000-0000-000000000001'
const lessonId = '11000000-0000-0000-0000-000000000002'
const courseId = '11000000-0000-0000-0000-000000000003'
const version = '11000000-0000-0000-0000-000000000004'
const example = { sentenceJa: '私は会社員です。', reading: 'わたしはかいしゃいんです。', translationVi: 'Tôi là nhân viên công ty.', sortOrder: 0,
  segments: [{ text: '私', reading: 'わたし', vocabularyId: id }, { text: 'は会社員です。', reading: null, vocabularyId: null }] }
const entry = { id, surface: '私', reading: 'わたし', meaningVi: 'Tôi, ngôi thứ nhất', partOfSpeech: 'Đại từ', jlptLevel: 'N5', usageNote: 'Nguồn: lesson-01.md', version, examples: [example] }
const lesson = { id: lessonId, courseId, slug: 'bai-1', title: 'Tên của bạn là gì?', status: 'Draft', archivedAt: null, version }
const data = { lesson, vocabulary: [{ entry, sortOrder: 0, category: 'Cách xưng hô' }], grammar: [] }

for (const width of [375, 1440]) test(`source vocabulary and annotation form remain accessible at ${width}px`, async ({ page }) => {
  await page.setViewportSize({ width, height: 1000 })
  await mockApi(page, { role: 'Moderator' })
  let writes = 0
  await page.route('**/api/admin/vocabulary**', async route => {
    if (route.request().method() !== 'GET') { writes++; return route.fulfill({ json: entry }) }
    return route.fulfill({ json: { items: [entry], page: 1, pageSize: 20, total: 1 } })
  })
  await page.goto('/admin/vocabulary')
  await expect(page.getByRole('heading', { name: '私 わたし' })).toBeVisible()
  await page.getByRole('button', { name: 'Sửa từ: 私', exact: true }).click()
  const dialog = page.getByRole('dialog')
  await expect(dialog).toBeVisible()
  await expect(dialog.locator('ruby rt')).toHaveText('わたし')
  expect((await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa', 'wcag22aa']).analyze()).violations).toEqual([])
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
  await dialog.getByLabel('Câu Nhật 1', { exact: true }).fill('あなたは会社員です。')
  await dialog.getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  await expect(dialog.getByRole('alert')).toBeFocused()
  await expect(dialog.getByRole('alert')).toContainText('các đoạn phải ghép đúng')
  expect(writes).toBe(0)
  await dialog.getByLabel('Câu Nhật 1', { exact: true }).fill('私は会社員です。')
  await page.screenshot({ path: `../output/kot11-ui/annotation-${width}.png`, fullPage: true })
  await dialog.getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  await expect(dialog).toHaveCount(0)
  expect(writes).toBe(1)
})
test('lesson content editor handles grammar and membership with current lesson version', async ({ page }) => {
  await mockApi(page, { role: 'Moderator' })
  let payload: unknown
  await page.route('**/api/admin/lessons/**', async route => {
    if (route.request().method() !== 'GET') payload = route.request().postDataJSON()
    return route.fulfill({ json: data })
  })
  await page.route('**/api/admin/vocabulary**', route => route.fulfill({ json: { items: [entry], page: 1, pageSize: 20, total: 1 } }))
  await page.goto(`/admin/lessons/${lessonId}/content`)
  await page.getByRole('button', { name: 'Chọn và sắp xếp từ', exact: true }).click()
  await expect(page.getByRole('dialog')).toBeVisible()
  await page.getByLabel('Nhóm từ: 私').fill('Đại từ nhân xưng')
  await page.getByRole('dialog').getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  expect(payload).toMatchObject({ version, items: [{ vocabularyId: id, category: 'Đại từ nhân xưng' }] })
  await page.getByRole('button', { name: 'Thêm ngữ pháp', exact: true }).click()
  await page.getByLabel('Tên ngữ pháp', { exact: true }).fill('N1 là N2')
  await page.getByLabel('Mẫu cấu trúc', { exact: true }).fill('N1 は N2 です。')
  await page.getByLabel('Giải thích tiếng Việt', { exact: true }).fill('Giới thiệu nghề nghiệp.')
  await page.getByRole('dialog').getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  expect(payload).toMatchObject({ version, pattern: 'N1 は N2 です。' })
})
test('server refusal to edit shared Published word blocks resubmission until reload', async ({ page }) => {
  await mockApi(page, { role: 'Moderator' })
  let writes = 0
  await page.route('**/api/admin/vocabulary**', async route => {
    if (route.request().method() !== 'GET') { writes++; return route.fulfill({ status: 403, json: { code: 'curriculum.forbidden' } }) }
    return route.fulfill({ json: { items: [entry], page: 1, pageSize: 20, total: 1 } })
  })
  await page.goto('/admin/vocabulary')
  await page.getByRole('button', { name: 'Sửa từ: 私', exact: true }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  await expect(page.getByRole('dialog').getByRole('alert')).toBeFocused()
  await expect(page.getByRole('dialog').getByRole('button', { name: 'Lưu nội dung', exact: true })).toBeDisabled()
  expect(writes).toBe(1)
})
test('learner cannot open vocabulary or lesson content editorial routes', async ({ page }) => {
  await mockApi(page, { role: 'Learner' })
  for (const route of ['/admin/vocabulary', `/admin/lessons/${lessonId}/content`]) {
    await page.goto(route)
    await expect(page.getByRole('heading', { name: 'Bạn không có quyền biên soạn nội dung' })).toBeVisible()
  }
})
