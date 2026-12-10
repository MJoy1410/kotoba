import { test, expect } from '@playwright/test'
import AxeBuilder from '@axe-core/playwright'
import { mockApi } from './mock-api'

const courseId = '22000000-0000-0000-0000-000000000001'
const version = '22000000-0000-0000-0000-000000000002'
const word = { id: '22000000-0000-0000-0000-000000000003', version, surface: '会社員', reading: 'かいしゃいん', meaningVi: 'Nhân viên công ty', partOfSpeech: 'Danh từ', jlptLevel: 'N5', usageNote: null,
  examples: [{ sentenceJa: '会社員です。', reading: 'かいしゃいんです。', translationVi: 'Là nhân viên công ty.', sortOrder: 0, segments: [{ text: '会社員', reading: 'かいしゃいん', vocabularyId: null }, { text: 'です。', reading: null, vocabularyId: null }] }] }
for (const role of ['Admin', 'Moderator'] as const) for (const width of [375, 1920]) test(`${role} editorial workspace has correct navigation and usable long forms at ${width}px`, async ({ page }) => {
  await page.setViewportSize({ width, height: 1000 })
  await mockApi(page, { role })
  await page.route('**/api/admin/courses**', route => route.fulfill({ json: { items: [{ id: courseId, version, title: 'Tiếng Nhật N5', slug: 'jlpt-n5', jlptLevel: 'N5', sortOrder: 0, status: 'Draft', archivedAt: null }], page: 1, pageSize: 20, total: 1 } }))
  await page.route('**/api/admin/vocabulary**', route => route.fulfill({ json: { items: [word], page: 1, pageSize: 20, total: 1 } }))
  await page.goto('/admin/courses')
  await expect(page.locator('.workspace-role')).toHaveText(role)
  const nav = page.getByRole('navigation', { name: 'Điều hướng quản trị', exact: true })
  if (width < 801) await page.getByRole('button', { name: 'Mở menu', exact: true }).click()
  await expect(nav.getByRole('link', { name: 'Quản lý tài khoản', exact: true })).toHaveCount(role === 'Admin' ? 1 : 0)
  await expect(nav.getByRole('link', { name: 'Khóa học và bài học', exact: true })).toHaveAttribute('aria-current', 'page')
  await expect(page.getByRole('button', { name: 'Tạo khóa học', exact: true })).toHaveCount(role === 'Admin' ? 1 : 0)
  await nav.getByRole('link', { name: 'Thư viện từ vựng', exact: true }).click()
  await expect(page.getByRole('heading', { name: '会社員 かいしゃいん' })).toBeVisible()
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
  if (width > 800) expect((await page.locator('.member-layout').boundingBox())!.width).toBe(width)
  await page.screenshot({ path: `../output/editorial-ui/${role.toLowerCase()}-vocabulary-${width}.png`, fullPage: true })
  expect((await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa', 'wcag22aa']).analyze()).violations).toEqual([])
  await page.getByRole('button', { name: 'Sửa từ: 会社員', exact: true }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Từ để tra nhanh', { exact: true }).last().focus()
  const footer = dialog.locator('.editor-dialog-footer')
  const footerBox = (await footer.boundingBox())!
  const dialogBox = (await dialog.boundingBox())!
  expect(footerBox.y + footerBox.height).toBeLessThanOrEqual(dialogBox.y + dialogBox.height + 1)
  expect((await dialog.getByLabel('Từ để tra nhanh', { exact: true }).last().boundingBox())!.y).toBeLessThan(footerBox.y)
  expect((await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa', 'wcag22aa']).analyze()).violations).toEqual([])
  await page.screenshot({ path: `../output/editorial-ui/${role.toLowerCase()}-form-${width}.png`, fullPage: true })
  await page.keyboard.press('Escape')
  await expect(dialog).toHaveCount(0)
  await expect(page.getByRole('button', { name: 'Sửa từ: 会社員', exact: true })).toBeFocused()
})
