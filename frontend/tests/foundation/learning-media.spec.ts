import { test, expect } from '@playwright/test'
import type { Page } from '@playwright/test'
import AxeBuilder from '@axe-core/playwright'
import { learningApi, lessonId } from './learning-fixtures'
import { samplePdf, sampleWav } from '../media-fixtures.mjs'

const pdfId = '16000000-0000-0000-0000-000000000011', audioId = '16000000-0000-0000-0000-000000000012'
const version = '16000000-0000-0000-0000-000000000010'
const documentId = '16000000-0000-0000-0000-000000000013', trackId = '16000000-0000-0000-0000-000000000014'
const asset = (id: string, kind: string) => ({ id, kind, originalName: 'lesson', contentType: kind === 'Pdf' ? 'application/pdf' : 'audio/wav', byteSize: 1000 })
async function mediaApi(page: Page, options: { badRange?: boolean; denied?: boolean; empty?: boolean } = {}) {
  await learningApi(page)
  await page.route(`**/api/lessons/${lessonId}/media`, route => route.fulfill({ json: { version, documents: options.empty ? [] : [{ id: documentId, title: 'Tài liệu bài', asset: asset(pdfId, 'Pdf'), pageStart: 2, pageEnd: options.badRange ? 8 : 3, sortOrder: 0 }], audio: options.empty ? [] : [{ id: trackId, title: 'Track 1', asset: asset(audioId, 'Audio'), transcriptJa: 'こんにちは。', translationVi: 'Xin chào.', sortOrder: 0 }, { id: '16000000-0000-0000-0000-000000000015', title: 'Track chưa có transcript', asset: asset(audioId, 'Audio'), transcriptJa: null, translationVi: null, sortOrder: 1 }] } }))
  await page.route('**/api/media/**', route => {
    if (route.request().url().endsWith('/access')) return route.fulfill({ status: options.denied ? 404 : 200, json: options.denied ? { code: 'curriculum.not_found' } : { expiresAt: new Date(Date.now() + 300000).toISOString() } })
    expect(route.request().url()).not.toContain('token')
    const isPdf = route.request().url().includes(pdfId), bytes = isPdf ? samplePdf() : sampleWav()
    const range = route.request().headers().range?.match(/bytes=(\d+)-(\d*)/)
    const start = range ? Number(range[1]) : 0, end = range?.[2] ? Math.min(Number(range[2]), bytes.length - 1) : bytes.length - 1
    return route.fulfill({ status: range ? 206 : 200, headers: { 'Content-Type': isPdf ? 'application/pdf' : 'audio/wav', 'Accept-Ranges': 'bytes', 'Content-Length': String(end - start + 1), ...(range ? { 'Content-Range': `bytes ${start}-${end}/${bytes.length}` } : {}) }, body: bytes.subarray(start, end + 1) })
  })
}

for (const width of [375, 1440]) test(`Learner plays, seeks, repeats and reads exact physical PDF range at ${width}px`, async ({ page }) => {
  await mediaApi(page)
  await page.setViewportSize({ width, height: 1000 })
  await page.goto(`/learn/lessons/${lessonId}?tab=media`)
  await page.getByRole('button', { name: 'Track 1', exact: true }).click()
  const audio = page.locator('audio')
  await expect.poll(() => audio.evaluate((a: HTMLAudioElement) => a.duration)).toBe(6)
  await page.getByLabel('Tốc độ phát', { exact: true }).selectOption('1.5')
  await page.getByLabel('Lặp lại track', { exact: true }).check()
  expect(await audio.evaluate((a: HTMLAudioElement) => ({ rate: a.playbackRate, loop: a.loop }))).toEqual({ rate: 1.5, loop: true })
  await audio.evaluate(async (a: HTMLAudioElement) => { a.currentTime = 2; await a.play() })
  await expect.poll(() => audio.evaluate((a: HTMLAudioElement) => a.currentTime)).toBeGreaterThan(2)
  await audio.evaluate((a: HTMLAudioElement) => a.pause())
  await page.getByText('Xem transcript', { exact: true }).click()
  await expect(page.getByText('こんにちは。', { exact: true })).toBeVisible()
  await page.getByRole('button', { name: 'Mở PDF: Tài liệu bài', exact: true }).click()
  await expect(page.getByText('Trang PDF 2 / 4', { exact: true })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Trang PDF trước', exact: true })).toBeDisabled()
  await expect(page.getByRole('button', { name: 'Trang PDF sau', exact: true })).toBeEnabled()
  await page.getByText('Văn bản trang PDF 2', { exact: true }).click()
  await expect(page.getByText('Physical page 2', { exact: true })).toBeVisible()
  await page.getByRole('button', { name: 'Trang PDF sau', exact: true }).click()
  await expect(page.getByText('Trang PDF 3 / 4', { exact: true })).toBeVisible()
  await expect(page.getByText('Physical page 3', { exact: true })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Trang PDF sau', exact: true })).toBeDisabled()
  expect((await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa']).analyze()).violations).toEqual([])
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
  await page.screenshot({ path: `../output/kot16-ui/reader-${width}.png`, fullPage: true })
  await page.getByRole('button', { name: 'Track chưa có transcript', exact: true }).click()
  await expect(page.getByText('Xem transcript', { exact: true })).toHaveCount(0)
  const previous = (await page.locator('audio').elementHandle())!
  await previous.evaluate(async (a: HTMLAudioElement) => { await a.play() })
  await page.getByRole('tab', { name: 'Từ vựng (3)', exact: true }).click()
  await expect(page.locator('audio')).toHaveCount(0)
  expect(await previous.evaluate((a: HTMLAudioElement) => a.paused && !a.getAttribute('src'))).toBe(true)
})

test('Invalid PDF range and denied media have explicit errors; empty media has no transcript/player', async ({ page }) => {
  await mediaApi(page, { badRange: true })
  await page.goto(`/learn/lessons/${lessonId}?tab=media`)
  await page.getByRole('button', { name: 'Mở PDF: Tài liệu bài', exact: true }).click()
  await expect(page.getByRole('alert')).toContainText('vượt quá 4 trang PDF')
  await mediaApi(page, { denied: true })
  await page.goto(`/learn/lessons/${lessonId}?tab=media`)
  await page.getByRole('button', { name: 'Track 1', exact: true }).click()
  await expect(page.getByRole('alert')).toBeVisible()
  await expect(page.locator('audio')).toHaveCount(0)
  await mediaApi(page, { empty: true })
  await page.goto(`/learn/lessons/${lessonId}?tab=media`)
  await expect(page.getByRole('heading', { name: 'Bài chưa có học liệu đính kèm', exact: true })).toBeVisible()
  await expect(page.locator('audio')).toHaveCount(0)
})
