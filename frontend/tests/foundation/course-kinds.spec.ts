import { test, expect } from '@playwright/test'
import AxeBuilder from '@axe-core/playwright'
import { mockApi } from './mock-api'

const version = '15000000-0000-0000-0000-000000000001'
const japanese = { id: '15000000-0000-0000-0000-000000000002', slug: 'japanese-n5', title: 'Tiếng Nhật N5', kind: 'Japanese', description: 'Từ vựng và ngữ pháp', jlptLevel: 'N5', status: 'Published', sortOrder: 0, publishedAt: '2026-12-10T00:00:00Z', archivedAt: null, version }
const kanji = { ...japanese, id: '15000000-0000-0000-0000-000000000003', slug: 'kanji-n5', title: 'Kanji N5', kind: 'Kanji', description: 'Lộ trình chữ Hán riêng', sortOrder: 1 }

for (const width of [375, 1440]) test(`Admin manages two course types with distinct editors and persistent filters at ${width}px`, async ({ page }) => {
  await mockApi(page, { role: 'Admin' })
  await page.setViewportSize({ width, height: 1000 })
  let rows = [japanese, kanji]
  const writes: unknown[] = []
  await page.route('**/api/admin/courses**', async route => {
    const url = new URL(route.request().url())
    if (route.request().method() !== 'GET') {
      const data = route.request().postDataJSON(); writes.push(data)
      rows = [...rows, { ...kanji, ...data, id: '15000000-0000-0000-0000-000000000004', status: 'Draft' }]
      return route.fulfill({ status: 201, json: rows.at(-1) })
    }
    const items = rows.filter(r => !url.searchParams.get('kind') || r.kind === url.searchParams.get('kind'))
    return route.fulfill({ json: { items, total: items.length, page: 1, pageSize: 20 } })
  })
  await page.goto('/admin/courses')
  const japaneseCard = page.locator('.content-list > li').filter({ has: page.getByRole('heading', { name: 'Tiếng Nhật N5', exact: true }) })
  const kanjiCard = page.locator('.content-list > li').filter({ has: page.getByRole('heading', { name: 'Kanji N5', exact: true }) })
  await expect(japaneseCard.getByRole('link', { name: 'Biên soạn bài', exact: true })).toHaveAttribute('href', `/admin/courses/${japanese.id}/lessons`)
  await expect(japaneseCard.getByRole('link', { name: 'Biên soạn kanji' })).toHaveCount(0)
  await expect(kanjiCard.getByRole('link', { name: 'Biên soạn kanji', exact: true })).toHaveAttribute('href', `/admin/courses/${kanji.id}/kanji-lessons`)
  await expect(kanjiCard.getByRole('link', { name: 'Biên soạn bài', exact: true })).toHaveCount(0)
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
  expect((await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa']).analyze()).violations).toEqual([])
  await page.screenshot({ path: `../output/kot14-split/courses-${width}.png`, fullPage: true })
  await page.getByLabel('Lọc loại khóa học').selectOption('Kanji')
  await expect(page).toHaveURL(/kind=Kanji/)
  await page.reload()
  await expect(page.getByRole('heading', { name: 'Tiếng Nhật N5', exact: true })).toHaveCount(0)
  await page.getByRole('button', { name: 'Tạo khóa học', exact: true }).click()
  await expect(page.getByLabel('Loại khóa học', { exact: true })).toHaveValue('Kanji')
  await page.getByLabel('Tiêu đề', { exact: true }).fill('Kanji N4')
  await page.getByLabel('Đường dẫn', { exact: true }).fill('kanji-n4')
  await page.getByLabel('Trình độ', { exact: true }).selectOption('N4')
  await page.getByRole('dialog').getByRole('button', { name: 'Tạo khóa học', exact: true }).click()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  expect(writes[0]).toMatchObject({ kind: 'Kanji', jlptLevel: 'N4' })
  await kanjiCard.getByRole('button', { name: 'Chỉnh sửa', exact: true }).click()
  await expect(page.getByLabel('Loại khóa học', { exact: true })).toBeDisabled()
  await expect(page.getByLabel('Loại khóa học', { exact: true })).toHaveValue('Kanji')
})

test('Learner course cards route by kind and kanji browser requests only kanji courses', async ({ page }) => {
  await mockApi(page, { role: 'Learner' })
  const calls: string[] = []
  await page.route('**/api/courses**', route => {
    const url = new URL(route.request().url()); calls.push(url.pathname + url.search)
    if (url.pathname.endsWith('/lessons')) return route.fulfill({ json: { items: [], total: 0, page: 1, pageSize: 1 } })
    const items = url.searchParams.get('kind') === 'Kanji' ? [kanji] : [japanese, kanji]
    return route.fulfill({ json: { items, total: items.length, page: 1, pageSize: 20 } })
  })
  await page.goto('/learn')
  await expect(page.getByRole('link', { name: 'Kanji N5', exact: true })).toHaveAttribute('href', `/learn/kanji/courses/${kanji.id}`)
  await expect(page.getByRole('link', { name: 'Tiếng Nhật N5', exact: true })).toHaveAttribute('href', `/learn/courses/${japanese.id}`)
  await page.goto('/learn/kanji')
  await expect(page.getByRole('link', { name: 'Kanji N5', exact: true })).toBeVisible()
  await expect(page.getByRole('link', { name: 'Tiếng Nhật N5', exact: true })).toHaveCount(0)
  expect(calls.some(s => s.startsWith('/api/courses?kind=Kanji'))).toBe(true)
})
