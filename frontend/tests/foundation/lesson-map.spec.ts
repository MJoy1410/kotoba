import { test, expect } from '@playwright/test'
import AxeBuilder from '@axe-core/playwright'
import { learningApi, courseId, sourceContent } from './learning-fixtures'

for (const width of [375, 1440]) for (const count of [1, 8]) test(`Journey fills available width with ${count} lessons at ${width}px`, async ({ page }) => {
  await learningApi(page)
  await page.setViewportSize({ width, height: 1000 })
  const items = Array.from({ length: count }, (_, i) => ({ ...sourceContent().lesson, id: `12000000-0000-0000-0000-${String(i + 1).padStart(12, '0')}`, title: `Bài ${i + 1}: Tên của bạn là gì?`, sortOrder: i }))
  await page.route(`**/api/courses/${courseId}/lessons?**`, route => route.fulfill({ json: { items, page: 1, pageSize: 20, total: items.length } }))
  await page.goto(`/learn/courses/${courseId}`)
  const map = page.locator('.journey-map')
  await expect(map.locator('.lesson-station')).toHaveCount(count)
  const mapBox = (await map.boundingBox())!, container = (await page.locator('.learning-course').boundingBox())!
  expect(mapBox.width / container.width).toBeGreaterThan(.95)
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
  expect((await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa']).analyze()).violations).toEqual([])
  await map.screenshot({ path: `../output/kot17-ui/journey-${count}-${width}.png` })
})

test('Journey motion respects system preference and the existing effects toggle', async ({ page }) => {
  await learningApi(page)
  await page.emulateMedia({ reducedMotion: 'no-preference' })
  await page.goto(`/learn/courses/${courseId}`)
  const guide = page.locator('.journey-guide')
  await expect(guide).toBeVisible()
  expect(await guide.evaluate(el => getComputedStyle(el).animationName)).toBe('journey-guide-hello')
  await page.getByRole('button', { name: 'Hiệu ứng: bật', exact: true }).click()
  await expect.poll(() => guide.evaluate(el => getComputedStyle(el).animationName)).toBe('none')
  await page.getByRole('button', { name: 'Hiệu ứng: tắt', exact: true }).click()
  await page.emulateMedia({ reducedMotion: 'reduce' })
  await expect.poll(() => guide.evaluate(el => getComputedStyle(el).animationName)).toBe('none')
})
