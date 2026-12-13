// Read-only local acceptance for the explicitly attached source PDF.
import { chromium, expect } from '@playwright/test'
import { readFile, writeFile } from 'node:fs/promises'
import { fileURLToPath } from 'node:url'
import assert from 'node:assert/strict'
const root = new URL('../../', import.meta.url)
const kanji = process.argv.includes('--kanji'), folder = kanji ? 'kanji-one-pdf' : 'lesson-one-pdf', prefix = kanji ? 'kanji-lessons' : 'lessons'
const report = JSON.parse(await readFile(new URL(`output/${folder}/report.json`, root), 'utf8'))
const pageCount = report.extractedPhysicalPages[1]
const text = await readFile(new URL('output/local-lesson-one-learner-credentials.txt', root), 'utf8')
const get = key => { const value = text.match(new RegExp(`^${key}\\s*[:=]\\s*(.+)$`, 'im'))?.[1].trim(); assert.ok(value); return value }
const api = 'https://localhost:7041', origin = 'https://localhost:5173'
const browser = await chromium.launch({ channel: 'chrome', headless: true })
const context = await browser.newContext({ reducedMotion: 'reduce', viewport: { width: 1440, height: 1000 } }), page = await context.newPage()
let stage = 'login', signedIn = false
try {
  await page.goto(origin + '/login')
  await page.getByLabel('Email', { exact: true }).fill(get('Email'))
  await page.getByLabel('Mật khẩu', { exact: true }).fill(get('Password'))
  const login = page.waitForResponse(api + '/api/auth/login')
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click()
  const authResponse = await login; assert.equal(authResponse.status(), 200)
  const auth = await authResponse.json(); signedIn = true; assert.ok(auth.user.roles.includes('Learner'))
  await expect(page.locator('main h1')).toContainText('Hôm nay học gì?')
  stage = 'source metadata'
  const metadata = page.waitForResponse(api + `/api/${prefix}/${report.lessonId}/media`)
  await page.goto(`${origin}/learn/${kanji ? 'kanji/lessons' : 'lessons'}/${report.lessonId}?tab=media`)
  const media = await (await metadata).json()
  assert.deepEqual(media.audio.map(a => a.title), kanji ? [] : ['CD1.1', 'CD1.2', 'CD1.3'])
  const doc = media.documents.find(d => d.id === report.documentId)
  assert.equal(doc.asset.sha256, report.sha256); assert.equal(doc.pageStart, 1); assert.equal(doc.pageEnd, pageCount)
  await page.getByRole('button', { name: `Mở PDF: ${report.title}`, exact: true }).click()
  await expect(page.getByText(`Trang PDF 1 / ${pageCount}`, { exact: true })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Trang PDF trước', exact: true })).toBeDisabled()
  for (let n = 1; n <= pageCount; n++) {
    stage = `render page ${n}`
    await expect(page.getByText(`Trang PDF ${n} / ${pageCount}`, { exact: true })).toBeVisible()
    await expect(page.locator('.learning-pdf-frame')).toHaveAttribute('aria-busy', 'false')
    assert.ok(await page.locator('.learning-pdf-frame canvas').evaluate(c => c.width > 0 && c.height > 0))
    await page.locator('.learning-pdf-frame canvas').screenshot({ path: fileURLToPath(new URL(`output/${folder}/page-${String(n).padStart(2, '0')}.png`, root)) })
    if (n < pageCount) await page.getByRole('button', { name: 'Trang PDF sau', exact: true }).click()
  }
  await expect(page.getByRole('button', { name: 'Trang PDF sau', exact: true })).toBeDisabled()
  await page.setViewportSize({ width: 375, height: 1000 })
  await page.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve))))
  await expect(page.locator('.learning-pdf-frame')).toHaveAttribute('aria-busy', 'false')
  assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
  await page.screenshot({ path: fileURLToPath(new URL(`output/${folder}/learner-375.png`, root)), fullPage: true })
  await writeFile(new URL(`output/${folder}/acceptance.json`, root), JSON.stringify({ lessonId: report.lessonId, actualLearner: true, renderedPages: pageCount, physicalRange: [1, pageCount], sourceBookRange: report.sourceBookPages, sourceHashMatched: true, audioPreserved: kanji ? [] : ['CD1.1', 'CD1.2', 'CD1.3'], responsive: true }, null, 2) + '\n')
  console.log(JSON.stringify({ learnerPdfVerified: true, kanji, pages: pageCount, audioCount: media.audio.length }))
} catch (error) { await page.screenshot({ path: fileURLToPath(new URL(`output/${folder}/failure.png`, root)), fullPage: true }).catch(() => {}); console.error(JSON.stringify({ stage, location: error.stack?.split('\n').find(l => l.includes('lesson-one-pdf-dev-gate.mjs:'))?.trim(), alerts: await page.getByRole('alert').allTextContents(), canvases: await page.locator('.learning-pdf-frame canvas').count() })); process.exitCode = 1 }
finally {
  if (signedIn) await page.evaluate(async url => { await fetch(url, { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: '{}' }) }, api + '/api/auth/logout').catch(() => {})
  await browser.close()
}
