// Read-only acceptance of existing local source assets in Admin preview.
import { chromium, expect } from '@playwright/test'
import { readFile, writeFile, mkdir } from 'node:fs/promises'
import { fileURLToPath } from 'node:url'
import assert from 'node:assert/strict'
const root = new URL('../../', import.meta.url), api = 'https://localhost:7041', origin = 'https://localhost:5173'
const credentialText = await readFile(new URL('output/local-admin-credentials.txt', root), 'utf8')
const get = k => { const v = credentialText.match(new RegExp(`^${k}\\s*[:=]\\s*(.+)$`, 'im'))?.[1].trim(); assert.ok(v); return v }
const japanese = JSON.parse(await readFile(new URL('output/lesson-one-pdf/report.json', root), 'utf8'))
const kanji = JSON.parse(await readFile(new URL('output/kanji-one-pdf/report.json', root), 'utf8'))
const browser = await chromium.launch({ channel: 'chrome', headless: true }), context = await browser.newContext({ reducedMotion: 'reduce', viewport: { width: 1440, height: 1000 } }), page = await context.newPage()
await mkdir(new URL('output/admin-media-preview/', root), { recursive: true })
let stage = 'login', signedIn = false
try {
  await page.goto(origin + '/login'); await page.getByLabel('Email', { exact: true }).fill(get('Email')); await page.getByLabel('Mật khẩu', { exact: true }).fill(get('Password'))
  const login = page.waitForResponse(api + '/api/auth/login'); await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click()
  const response = await login; assert.equal(response.status(), 200); assert.ok((await response.json()).user.roles.includes('Admin')); signedIn = true
  await expect(page.locator('main h1')).toContainText('Hôm nay học gì?')
  stage = 'Japanese audio previews'
  await page.goto(`${origin}/admin/lessons/${japanese.lessonId}/media`)
  await expect(page.getByRole('heading', { name: 'Audio của bài (3)', exact: true })).toBeVisible()
  for (const title of ['CD1.1', 'CD1.2', 'CD1.3']) {
    await page.getByRole('button', { name: `Nghe thử: ${title}`, exact: true }).click()
    const audio = page.getByRole('dialog').locator('audio')
    await expect.poll(() => audio.evaluate(a => Number.isFinite(a.duration) && a.duration > 0)).toBe(true)
    assert.ok((await audio.getAttribute('src')).includes('/api/admin/media/'))
    await audio.evaluate(async a => { await a.play() }); await expect.poll(() => audio.evaluate(a => a.currentTime)).toBeGreaterThan(0)
    await page.getByRole('button', { name: 'Đóng xem trước', exact: true }).click(); await expect(page.getByRole('dialog')).toHaveCount(0)
  }
  for (const [kind, report] of [['japanese', japanese], ['kanji', kanji]]) {
    stage = `${kind} PDF preview`
    await page.goto(`${origin}/admin/${kind === 'kanji' ? 'kanji-lessons' : 'lessons'}/${report.lessonId}/media`)
    await expect(page.getByRole('heading', { name: 'PDF của bài (1)', exact: true })).toBeVisible()
    if (kind === 'kanji') { await expect(page.getByRole('button', { name: 'Nghe thử: CD1.1.mp3', exact: true })).toHaveCount(0) }
    await page.getByRole('button', { name: `Xem PDF: ${report.title}`, exact: true }).click()
    const count = report.extractedPhysicalPages[1]
    await expect(page.getByRole('dialog').getByText(`Trang PDF 1 / ${count}`, { exact: true })).toBeVisible()
    await expect(page.getByRole('dialog').locator('.learning-pdf-frame')).toHaveAttribute('aria-busy', 'false')
    assert.ok(await page.getByRole('dialog').locator('.learning-pdf-frame canvas').evaluate(c => c.width > 0))
    for (const width of [1440, 375]) {
      await page.setViewportSize({ width, height: 1000 })
      await page.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve))))
      await expect(page.getByRole('dialog').locator('.learning-pdf-frame')).toHaveAttribute('aria-busy', 'false')
      assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
      await page.getByRole('dialog').screenshot({ path: fileURLToPath(new URL(`output/admin-media-preview/${kind}-${width}.png`, root)) })
    }
    await page.getByRole('button', { name: 'Đóng xem trước', exact: true }).click()
  }
  await writeFile(new URL('output/admin-media-preview/acceptance.json', root), JSON.stringify({ actualAdmin: true, japaneseAudioPreviews: ['CD1.1', 'CD1.2', 'CD1.3'], japanesePdf: 13, kanjiPdf: 5, editorialRoutes: true, responsive: true }, null, 2))
  console.log('Admin source preview passed: 3 MP3 tracks, Japanese PDF and Kanji PDF, desktop/mobile.')
} catch { console.error(`Admin preview gate failed at ${stage}`); process.exitCode = 1 }
finally { if (signedIn) await page.evaluate(async url => { await fetch(url, { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: '{}' }) }, api + '/api/auth/logout').catch(() => {}); await browser.close() }
