import { test, expect } from '@playwright/test'
import AxeBuilder from '@axe-core/playwright'
import { mockApi } from './mock-api'
import { samplePdf, sampleWav } from '../media-fixtures.mjs'

const id = '15000000-0000-0000-0000-000000000001'
const version = '15000000-0000-0000-0000-000000000002'
const asset = { id: '15000000-0000-0000-0000-000000000003', kind: 'Pdf', originalName: 'lesson.pdf', byteSize: 100 }
const parent = { lesson: { title: 'Bài 1', status: 'Draft', archivedAt: null } }

for (const width of [375, 1440]) test(`Admin previews attached PDF/audio in a modal at ${width}px`, async ({ page }) => {
  await mockApi(page, { role: 'Admin' })
  await page.setViewportSize({ width, height: 1000 })
  const audioAsset = { ...asset, id: '15000000-0000-0000-0000-000000000004', kind: 'Audio', originalName: 'track.wav', contentType: 'audio/wav' }
  await page.route(`**/api/admin/lessons/${id}/content`, route => route.fulfill({ json: parent }))
  await page.route(`**/api/admin/lessons/${id}/media`, route => route.fulfill({ json: { version, documents: [{ asset, title: 'PDF đã gắn', pageStart: 2, pageEnd: 3, sortOrder: 0 }], audio: [{ asset: audioAsset, title: 'CD1.1', transcriptJa: null, translationVi: null, sortOrder: 0 }] } }))
  await page.route('**/api/admin/media?**', route => route.fulfill({ json: { items: [asset, audioAsset], page: 1, pageSize: 20, total: 2 } }))
  await page.route('**/api/admin/media/**', route => {
    if (route.request().url().endsWith('/access')) { expect(route.request().headers().authorization).toContain('Bearer '); return route.fulfill({ json: { expiresAt: new Date(Date.now() + 300000).toISOString() } }) }
    const pdf = route.request().url().includes(asset.id)
    return route.fulfill({ contentType: pdf ? 'application/pdf' : 'audio/wav', body: pdf ? samplePdf() : sampleWav() })
  })
  await page.goto(`/admin/lessons/${id}/media`)
  const opener = page.getByRole('button', { name: 'Nghe thử: CD1.1', exact: true })
  await opener.click()
  await expect.poll(() => page.getByRole('dialog').locator('audio').evaluate((a: HTMLAudioElement) => a.duration)).toBe(6)
  await expect(page.getByRole('dialog').locator('audio')).toHaveAttribute('src', /\/api\/admin\/media\//)
  await page.keyboard.press('Escape')
  await expect(page.getByRole('dialog')).toHaveCount(0)
  await expect(opener).toBeFocused()
  await page.getByRole('button', { name: 'Xem PDF: PDF đã gắn', exact: true }).click()
  await expect(page.getByRole('dialog').getByText('Trang PDF 2 / 4', { exact: true })).toBeVisible()
  await expect(page.getByRole('dialog').locator('.learning-pdf-frame')).toHaveAttribute('aria-busy', 'false')
  expect((await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa']).analyze()).violations).toEqual([])
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
  await page.getByRole('dialog').screenshot({ path: `../output/kot15-ui/admin-preview-${width}.png` })
  await page.getByRole('button', { name: 'Đóng xem trước', exact: true }).click()
})
for (const width of [375, 1440]) test(`Moderator uploads multipart and attaches PDF with physical pages at ${width}px`, async ({ page }) => {
  await mockApi(page, { role: 'Moderator' })
  await page.setViewportSize({ width, height: 1000 })
  let uploaded = false, payload: unknown, content = { version, documents: [] as unknown[], audio: [] }
  await page.route('**/api/admin/media**', route => {
    if (route.request().method() === 'POST') {
      expect(route.request().headers()['content-type']).toContain('multipart/form-data; boundary=')
      expect(route.request().headers()['authorization']).toContain('Bearer ')
      expect(route.request().postData()).toContain('lesson.pdf')
      uploaded = true
      return route.fulfill({ status: 201, json: asset })
    }
    return route.fulfill({ json: { items: uploaded ? [asset] : [], page: 1, pageSize: 20, total: uploaded ? 1 : 0 } })
  })
  await page.route(`**/api/admin/lessons/${id}/content`, route => route.fulfill({ json: parent }))
  await page.route(`**/api/admin/lessons/${id}/media`, route => {
    if (route.request().method() === 'PUT') { payload = route.request().postDataJSON(); content = { ...content, documents: [{ asset, title: 'Nguồn bài 1', pageStart: 2, pageEnd: 4, sortOrder: 0 }] } }
    return route.fulfill({ json: content })
  })
  await page.goto(`/admin/lessons/${id}/media`)
  await page.getByRole('button', { name: 'Tải file lên', exact: true }).click()
  await page.getByLabel('Chọn file', { exact: true }).setInputFiles({ name: 'lesson.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.4\n%%EOF') })
  await expect(page.getByRole('status').filter({ hasText: 'lesson.pdf' })).toBeVisible()
  expect((await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa']).analyze()).violations).toEqual([])
  await page.getByRole('dialog').screenshot({ path: `../output/kot15-ui/upload-picker-${width}.png` })
  await page.getByRole('button', { name: 'Tải file', exact: true }).click()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  await expect(page.getByText('lesson.pdf · Pdf · 0.00 MB', { exact: true })).toBeVisible()
  await page.getByRole('button', { name: 'Gắn và sắp học liệu', exact: true }).click()
  await page.getByRole('button', { name: 'Thêm lesson.pdf', exact: true }).click()
  await page.getByLabel('Tên PDF 1', { exact: true }).fill('Nguồn bài 1')
  await page.getByLabel('Trang bắt đầu PDF 1', { exact: true }).fill('2')
  await page.getByLabel('Trang kết thúc PDF 1', { exact: true }).fill('4')
  expect((await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa']).analyze()).violations).toEqual([])
  await page.getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  expect(payload).toMatchObject({ version, documents: [{ assetId: asset.id, title: 'Nguồn bài 1', pageStart: 2, pageEnd: 4, sortOrder: 0 }], audio: [] })
  await expect(page.getByText('lesson.pdf · Trang PDF 2–4', { exact: true })).toBeVisible()
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
  await page.screenshot({ path: `../output/kot15-ui/media-${width}.png`, fullPage: true })
})

test('Learner cannot manage files and Moderator cannot change Published attachments', async ({ page }) => {
  await mockApi(page, { role: 'Learner' })
  await page.goto(`/admin/lessons/${id}/media`)
  await expect(page.getByRole('heading', { name: 'Bạn không có quyền quản lý học liệu' })).toBeVisible()
  await mockApi(page, { role: 'Moderator' })
  await page.route('**/api/admin/media**', route => route.fulfill({ json: { items: [], page: 1, pageSize: 20, total: 0 } }))
  await page.route(`**/api/admin/kanji-lessons/${id}`, route => route.fulfill({ json: { lesson: { ...parent.lesson, status: 'Published' } } }))
  await page.route(`**/api/admin/kanji-lessons/${id}/media`, route => route.fulfill({ json: { version, documents: [], audio: [] } }))
  await page.goto(`/admin/kanji-lessons/${id}/media`)
  await expect(page.getByRole('button', { name: 'Gắn và sắp học liệu', exact: true })).toBeDisabled()
})
