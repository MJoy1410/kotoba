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
  await page.getByRole('button', { name: 'Ngữ pháp 0', exact: true }).click()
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

for (const width of [375, 1440]) test(`lesson grid, authored type filters and separate panels at ${width}px`, async ({ page }) => {
  await mockApi(page, { role: 'Moderator' })
  await page.setViewportSize({ width, height: 1000 })
  const entries = [
    ['学校', 'Danh từ'], ['先生', 'Danh từ'], ['行く', 'Động từ nhóm 1'], ['食べる', 'Động từ loại II'],
    ['する', 'Động từ nhóm 3'], ['高い', 'Tính từ đuôi い'], ['静か', 'Tính từ đuôi な'],
    ['私', 'Đại từ'], ['きれい', 'Tính từ'],
  ].map(([surface, partOfSpeech], i) => ({ ...entry, id: String(i), surface, partOfSpeech }))
  const grammar = { id: 'grammar-1', lessonId, title: 'Mẫu ngữ pháp riêng', pattern: 'N は N です。', explanationVi: 'Giới thiệu.', sortOrder: 0, examples: [] }
  await page.route('**/api/admin/lessons/**', route => route.fulfill({ json: { lesson, vocabulary: entries.map(entry => ({ entry, sortOrder: 0, category: null })), grammar: [grammar] } }))
  await page.goto(`/admin/lessons/${lessonId}/content`)
  const cards = page.locator('.lesson-vocabulary-grid > li')
  await expect(cards).toHaveCount(9)
  const boxes = await Promise.all([0, 1, 2].map(i => cards.nth(i).boundingBox()))
  expect(width > 1100 ? boxes.every(b => Math.abs(b!.y - boxes[0]!.y) < 2) : boxes[1]!.y > boxes[0]!.y).toBe(true)
  await page.getByLabel('Lọc từ loại', { exact: true }).selectOption('noun')
  await expect(cards).toHaveCount(2)
  await page.getByLabel('Lọc từ loại', { exact: true }).selectOption('verb')
  await expect(cards).toHaveCount(3)
  for (const [group, surface] of [['1', '行く'], ['2', '食べる'], ['3', 'する']]) {
    await page.getByLabel('Nhóm động từ', { exact: true }).selectOption(group)
    await expect(cards).toHaveCount(1)
    await expect(cards.first()).toContainText(surface)
  }
  await page.getByLabel('Lọc từ loại', { exact: true }).selectOption('adjective')
  await expect(cards).toHaveCount(3)
  for (const [ending, surface] of [['i', '高い'], ['na', '静か'], ['unspecified', 'きれい']]) {
    await page.getByLabel('Đuôi tính từ', { exact: true }).selectOption(ending)
    await expect(cards).toHaveCount(1)
    await expect(cards.first()).toContainText(surface)
  }
  expect((await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa']).analyze()).violations).toEqual([])
  await page.getByRole('button', { name: 'Xóa bộ lọc', exact: true }).click()
  await expect(cards).toHaveCount(9)
  await page.screenshot({ path: `../output/lesson-panel-ui/vocabulary-${width}.png`, fullPage: true })
  await page.evaluate(() => scrollTo(0, 0))
  const scroll = await page.evaluate(() => scrollY)
  await page.getByRole('button', { name: 'Ngữ pháp 1', exact: true }).click()
  await expect(page.locator('#lesson-vocabulary-panel')).toBeHidden()
  await expect(page.getByRole('heading', { name: grammar.title, exact: true })).toBeVisible()
  expect(await page.evaluate(() => scrollY)).toBe(scroll)
  await expect(page).toHaveURL(/section=grammar/)
  await page.reload()
  await expect(page.getByRole('heading', { name: grammar.title, exact: true })).toBeVisible()
  expect((await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa']).analyze()).violations).toEqual([])
  await page.screenshot({ path: `../output/lesson-panel-ui/grammar-${width}.png`, fullPage: true })
  await page.getByRole('button', { name: 'Từ vựng trong bài 9', exact: true }).click()
  await expect(cards).toHaveCount(9)
  await expect(page.locator('#lesson-grammar-panel')).toBeHidden()
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
})
