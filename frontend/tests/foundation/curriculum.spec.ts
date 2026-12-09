import { test, expect } from '@playwright/test'
import AxeBuilder from '@axe-core/playwright'
import { mockApi } from './mock-api'

const id = '10000000-0000-0000-0000-000000000010'
const lessonId = '10000000-0000-0000-0000-000000000011'
const version = '10000000-0000-0000-0000-000000000012'
const row = { id, title: 'Tiếng Nhật N5 日本語', slug: 'tieng-nhat-n5', description: 'Khóa học đầu tiên', jlptLevel: 'N5', sortOrder: 0, status: 'Draft', archivedAt: null, publishedAt: null, version }
const pageOf = (items: unknown[]) => ({ items, page: 1, pageSize: 20, total: items.length })

for (const width of [375, 1440]) test(`curriculum forms and publication confirmation are accessible at ${width}px`, async ({ page }) => {
  await page.setViewportSize({ width, height: 1000 })
  await mockApi(page, { role: 'Admin' })
  let saved = { ...row }
  let writes = 0
  await page.route('**/api/admin/courses**', async route => {
    if (route.request().method() === 'GET') return route.fulfill({ json: pageOf([saved]) })
    writes++
    if (route.request().url().endsWith('/publish')) saved = { ...saved, status: 'Published' }
    else saved = { ...saved, ...route.request().postDataJSON() }
    return route.fulfill({ json: saved })
  })
  await page.goto('/admin/courses')
  await expect(page.getByRole('heading', { name: row.title })).toBeVisible()
  await page.getByRole('button', { name: 'Chỉnh sửa', exact: true }).click()
  const dialog = page.getByRole('dialog')
  await expect(dialog).toBeVisible()
  await page.getByLabel('Tiêu đề', { exact: true }).fill('日本語 cơ bản')
  await page.getByRole('button', { name: 'Lưu thay đổi', exact: true }).click()
  await expect(dialog).toHaveCount(0)
  await expect(page.getByRole('heading', { name: '日本語 cơ bản' })).toBeVisible()
  await page.getByRole('button', { name: 'Xuất bản', exact: true }).click()
  await expect(dialog).toBeVisible()
  await expect(dialog.getByRole('button', { name: 'Xuất bản', exact: true })).toBeEnabled()
  await dialog.getByRole('button', { name: 'Xuất bản', exact: true }).click()
  await expect(page.getByText('Đã xuất bản', { exact: true })).toBeVisible()
  expect(writes).toBe(2)
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
  expect((await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa', 'wcag22aa']).analyze()).violations).toEqual([])
  await page.screenshot({ path: `../output/kot10-ui/courses-${width}.png`, fullPage: true })
  await page.getByRole('button', { name: 'Tạo khóa học', exact: true }).click()
  expect((await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa', 'wcag22aa']).analyze()).violations).toEqual([])
  await page.keyboard.press('Escape')
  await expect(dialog).toHaveCount(0)
  await expect(page.getByRole('button', { name: 'Tạo khóa học', exact: true })).toBeFocused()
})

test('learner cannot open editorial UI and moderator cannot manage courses', async ({ page }) => {
  await mockApi(page, { role: 'Learner' })
  await page.goto('/admin/courses')
  await expect(page.getByRole('heading', { name: 'Bạn không có quyền biên soạn nội dung' })).toBeVisible()
})

test('moderator publishes draft but cannot edit published metadata or administer courses', async ({ page }) => {
  await mockApi(page, { role: 'Moderator' })
  const parent = { ...row, status: 'Published' }
  await page.route('**/api/admin/courses**', async route => {
    const path = new URL(route.request().url()).pathname
    return route.fulfill({ json: path.endsWith('/lessons') ? pageOf([{ ...row, id: lessonId, courseId: id, jlptLevel: undefined, summary: 'Bài nháp' }]) : path.endsWith(id) ? parent : pageOf([parent]) })
  })
  await page.goto('/admin/courses')
  await expect(page.getByRole('heading', { name: row.title })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Tạo khóa học' })).toHaveCount(0)
  await expect(page.getByRole('button', { name: 'Chỉnh sửa' })).toHaveCount(0)
  await page.getByRole('link', { name: 'Biên soạn bài', exact: true }).click()
  await expect(page.getByRole('button', { name: 'Tạo bài học' })).toBeEnabled()
  await expect(page.getByRole('button', { name: 'Xuất bản', exact: true })).toBeEnabled()
  await expect(page.getByRole('button', { name: 'Lưu trữ' })).toHaveCount(0)
})

test('stale write requires reload and is never retried automatically', async ({ page }) => {
  await mockApi(page, { role: 'Admin' })
  let writes = 0
  await page.route('**/api/admin/courses**', async route => {
    if (route.request().method() === 'GET') return route.fulfill({ json: pageOf([row]) })
    writes++
    return route.fulfill({ status: 409, json: { code: 'curriculum.changed' } })
  })
  await page.goto('/admin/courses')
  await page.getByRole('button', { name: 'Chỉnh sửa', exact: true }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByRole('button', { name: 'Lưu thay đổi', exact: true }).click()
  await expect(dialog.getByRole('alert')).toBeFocused()
  await expect(dialog.getByRole('button', { name: 'Lưu thay đổi', exact: true })).toBeDisabled()
  expect(writes).toBe(1)
  await dialog.getByRole('button', { name: 'Đóng', exact: true }).click()
  await expect(page.getByRole('button', { name: 'Chỉnh sửa', exact: true })).toBeDisabled()
  await page.getByRole('button', { name: 'Tải lại danh sách' }).click()
  await expect(page.getByRole('button', { name: 'Chỉnh sửa', exact: true })).toBeEnabled()
})
