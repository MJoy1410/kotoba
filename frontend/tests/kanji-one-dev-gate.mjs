// Explicit read-only acceptance check for local source content; not part of CI.
import { chromium, expect } from '@playwright/test'
import assert from 'node:assert/strict'
import { readFile, writeFile, mkdir } from 'node:fs/promises'
import { createHash } from 'node:crypto'
import { fileURLToPath } from 'node:url'

const root = new URL('../../', import.meta.url)
const prepared = JSON.parse(await readFile(new URL('resource/knowledge/JLPT-N5/kanji/lesson-01.kanji-draft.json', root), 'utf8'))
assert.equal(createHash('sha256').update(await readFile(new URL(prepared.source.path, root))).digest('hex'), prepared.source.sha256)
const report = JSON.parse(await readFile(new URL('output/kot14-kanji-source/report.json', root), 'utf8'))
const credentialText = await readFile(new URL('output/local-admin-credentials.txt', root), 'utf8')
const get = key => { const value = credentialText.match(new RegExp(`^${key}\\s*[:=]\\s*(.+)$`, 'im'))?.[1].trim(); assert.ok(value); return value }
const browser = await chromium.launch({ channel: 'chrome', headless: true })
const context = await browser.newContext({ reducedMotion: 'reduce' })
const page = await context.newPage()
const api = 'https://localhost:7041', origin = 'https://localhost:5173'
const artifacts = new URL('output/kot14-kanji-source/', root)
await mkdir(artifacts, { recursive: true })
let stage = 'login', signedIn = false
try {
  await page.goto(origin + '/login')
  await page.getByLabel('Email', { exact: true }).fill(get('Email'))
  await page.getByLabel('Mật khẩu', { exact: true }).fill(get('Password'))
  const response = page.waitForResponse(api + '/api/auth/login')
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click()
  const r = await response; assert.equal(r.status(), 200)
  const auth = await r.json(); signedIn = true
  await expect(page.locator('main h1')).toContainText('Hôm nay học gì?')
  stage = 'editorial lesson and order'
  await page.goto(`${origin}/admin/courses/${report.courseId}/kanji-lessons`)
  await expect(page.getByRole('heading', { name: prepared.lesson.title, exact: true })).toBeVisible()
  await expect(page.getByText('Bản nháp', { exact: true })).toBeVisible()
  await page.getByRole('link', { name: 'Nội dung bài', exact: true }).click()
  await page.getByRole('button', { name: 'Chọn và sắp chữ', exact: true }).click()
  await expect(page.getByRole('dialog').locator('.kanji-selected > li')).toHaveCount(5)
  assert.deepEqual(await page.getByRole('dialog').locator('.kanji-selected > li > span:first-child').allTextContents(), ['一', '二', '三', '四', '五'])
  await page.getByRole('dialog').screenshot({ path: fileURLToPath(new URL('ordered-characters.png', artifacts)) })
  await page.keyboard.press('Escape')
  stage = 'all compounds and lesson examples'
  await page.goto(`${origin}/admin/kanji-lessons/${report.lessonId}/content`)
  await expect(page.getByText('Bản nháp · 24 từ ghép · 5 ví dụ', { exact: true })).toBeVisible()
  for (const k of prepared.characters) {
    await page.getByRole('button', { name: `${k.input.character} ${k.input.hanViet}`, exact: true }).click()
    const section = page.getByRole('region', { name: `Nội dung chữ ${k.input.character}`, exact: true })
    await expect(section.locator('.content-list > li')).toHaveCount(k.compounds.length)
    for (const word of k.compounds) await expect(section.getByText(`${word.surface} · ${word.reading}`, { exact: true })).toBeVisible()
    assert.equal(await section.locator('.kanji-source-sentence').textContent(), k.example.sentenceJa)
    await expect(section.getByText(k.example.reading, { exact: true })).toBeVisible()
    await expect(section.getByText(k.example.translationVi, { exact: true })).toBeVisible()
  }
  for (const width of [1440, 375]) {
    await page.setViewportSize({ width, height: 1000 })
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
    await page.screenshot({ path: fileURLToPath(new URL(`content-${width}.png`, artifacts)), fullPage: true })
  }
  stage = 'authored readings and mnemonic'
  await page.goto(origin + '/admin/kanji?query=' + encodeURIComponent('四'))
  await page.getByRole('button', { name: 'Sửa 四', exact: true }).click()
  await expect(page.getByLabel('Âm Hán Việt', { exact: true })).toHaveValue('TỨ')
  await expect(page.getByLabel('Âm On', { exact: true })).toHaveValue('シ')
  await expect(page.getByLabel('Âm Kun', { exact: true })).toHaveValue('よ, よん, よっ')
  await expect(page.getByLabel('Số nét (1–64)', { exact: true })).toHaveValue('5')
  await expect(page.getByLabel('Gợi nhớ', { exact: true })).toHaveValue(prepared.characters[3].input.mnemonic)
  await page.getByRole('dialog').screenshot({ path: fileURLToPath(new URL('character-four.png', artifacts)) })
  await page.keyboard.press('Escape')
  stage = 'draft protection'
  const status = await page.evaluate(async ({ url, token }) => (await fetch(url, { headers: { Authorization: `Bearer ${token}` } })).status,
    { url: `${api}/api/kanji-lessons/${report.lessonId}`, token: auth.accessToken })
  assert.equal(status, 404)
  await writeFile(new URL('acceptance.json', artifacts), JSON.stringify({ lessonId: report.lessonId, courseId: report.courseId, sourceSha256: prepared.source.sha256,
    status: 'Draft', characters: 5, ordered: true, sourceReadingsAndStrokes: true, chromeHttpsVerified: true, learnerDraftHidden: true,
    compoundsImported: 24, examplesImported: 5, originalSentencesPreserved: true, quizzesImported: false, mediaUploaded: false }, null, 2) + '\n')
  console.log('Kanji lesson 1 dev gate passed: 5 kanji, 24 compounds, 5 exact-source examples; Draft protected, Chrome HTTPS verified.')
} catch {
  // Never print credential values from browser call logs.
  console.error(`Kanji lesson 1 dev gate failed at ${stage}; inspect the local draft.`)
  process.exitCode = 1
} finally {
  if (signedIn) await page.evaluate(async url => { await fetch(url, { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: '{}' }) }, api + '/api/auth/logout').catch(() => {})
  await browser.close()
}
