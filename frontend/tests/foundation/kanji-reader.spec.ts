import { test, expect } from '@playwright/test'
import AxeBuilder from '@axe-core/playwright'
import { mockApi } from './mock-api'

const courseId = '18000000-0000-0000-0000-000000000001', lessonId = '18000000-0000-0000-0000-000000000002'
const first = '18000000-0000-0000-0000-000000000003', second = '18000000-0000-0000-0000-000000000004', version = '18000000-0000-0000-0000-000000000005'
const lesson = { id: lessonId, courseId, slug: 'bai-1', title: 'Bài 1: Số đếm', description: 'Học chữ 一 và 二', sortOrder: 1, status: 'Published', publishedAt: '2026-12-11T00:00:00Z', archivedAt: null, version }
for (const width of [375, 1440]) test(`Unified navigation, Kanji journey, character tabs and notes at ${width}px`, async ({ page }) => {
  await mockApi(page, { role: 'Learner' })
  await page.setViewportSize({ width, height: 1000 })
  await page.route(`**/api/courses/${courseId}/kanji-lessons?**`, r => r.fulfill({ json: { items: [lesson], page: 1, pageSize: 20, total: 1 } }))
  await page.route(`**/api/kanji-lessons/${lessonId}`, r => r.fulfill({ json: { lesson, items: [{ id: first, character: '一', hanViet: 'NHẤT', meaningVi: 'Một' }, { id: second, character: '二', hanViet: 'NHỊ', meaningVi: 'Hai' }].map((k, i) => ({ entry: { ...k, onReadings: [i ? 'ニ' : 'イチ'], kunReadings: [i ? 'ふた' : 'ひと'], strokeCount: i + 1, mnemonic: 'Hình gợi nhớ theo sách nguồn.', jlptLevel: 'N5', archivedAt: null, version }, sortOrder: i })), groups: [] } }))
  let note: { body: string; version: string; createdAt: string; updatedAt: string } | null = null
  await page.route(`**/api/kanji-lessons/${lessonId}/personal`, r => r.fulfill({ json: { progress: null, note } }))
  await page.route(`**/api/kanji-lessons/${lessonId}/note`, r => { const body = r.request().postDataJSON(); note = { body: body.body, version, createdAt: '2026-12-11T00:00:00Z', updatedAt: '2026-12-11T00:00:00Z' }; return r.fulfill({ json: note }) })
  await page.goto(`/learn/kanji/courses/${courseId}`)
  await expect(page.getByRole('heading', { name: 'Lộ trình kanji', exact: true })).toBeVisible()
  await expect(page.locator('.journey-map')).toBeVisible()
  await page.screenshot({ path: `../output/kot17-ui/kanji-journey-${width}.png`, fullPage: true })
  await page.getByRole('link', { name: 'Học Bài 1: Số đếm', exact: true }).click()
  await expect(page.locator('.kanji-display-letter')).toHaveText('一')
  expect(await page.locator('.kanji-display-letter').evaluate(el => parseFloat(getComputedStyle(el).fontSize))).toBeGreaterThanOrEqual(100)
  await page.getByRole('tab', { name: 'Chữ 一 · NHẤT', exact: true }).focus()
  await page.keyboard.press('ArrowRight')
  await expect(page.getByRole('tab', { name: 'Chữ 二 · NHỊ', exact: true })).toBeFocused()
  await expect(page.locator('.kanji-display-letter')).toHaveText('二')
  await expect(page.getByRole('tabpanel')).toHaveCount(1)
  await page.reload()
  await expect(page.locator('.kanji-display-letter')).toHaveText('二')
  await page.getByRole('button', { name: 'Mở ghi chú riêng', exact: true }).click()
  await page.getByLabel('Ghi chú cho bài học', { exact: true }).fill('Ghi chú cho bài Kanji')
  await expect(page.getByText('Đã lưu ghi chú', { exact: false })).toBeVisible()
  await page.getByRole('button', { name: 'Đóng bảng ghi chú', exact: true }).click()
  await page.reload()
  await page.getByRole('button', { name: 'Mở ghi chú riêng', exact: true }).click()
  await expect(page.getByLabel('Ghi chú cho bài học', { exact: true })).toHaveValue('Ghi chú cho bài Kanji')
  await page.keyboard.press('Escape')
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
  expect((await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa']).analyze()).violations).toEqual([])
  await page.screenshot({ path: `../output/kot17-ui/kanji-tabs-${width}.png`, fullPage: true })
})
