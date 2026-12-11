import { samplePdf, sampleWav } from './media-fixtures.mjs'
import { chromium, expect } from '@playwright/test'
import assert from 'node:assert/strict'
import fs from 'node:fs/promises'
import path from 'node:path'

let raw = ''; for await (const chunk of process.stdin) raw += chunk
const { api, origin, suffix, password, artifacts } = JSON.parse(raw)
await fs.mkdir(artifacts, { recursive: true })
const browser = await chromium.launch({ channel: 'chrome', headless: true })
let stage = 'login', diagnosticPage
async function login(role) {
  const context = await browser.newContext({ reducedMotion: 'reduce' }), page = await context.newPage()
  await page.goto(origin + '/login')
  await page.getByLabel('Email', { exact: true }).fill(`AdminUi-${role}-${suffix}@example.test`)
  await page.getByLabel('Mật khẩu', { exact: true }).fill(password)
  const response = page.waitForResponse(api + '/api/auth/login')
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click()
  const auth = await (await response).json()
  await expect(page.locator('main h1')).toContainText('Hôm nay học gì?')
  return { page, token: auth.accessToken }
}
async function request(session, url, method = 'GET', body, range) {
  return session.page.evaluate(async ({ url, token, method, body, range }) => {
    const r = await fetch(url, { method, headers: { Authorization: `Bearer ${token}`, ...(body ? { 'Content-Type': 'application/json' } : {}), ...(range ? { Range: range } : {}) }, ...(body ? { body: JSON.stringify(body) } : {}) })
    const data = r.headers.get('content-type')?.includes('json') ? await r.json() : Array.from(new Uint8Array(await r.arrayBuffer()))
    return { status: r.status, data, contentRange: r.headers.get('content-range'), cache: r.headers.get('cache-control') }
  }, { url: api + url, token: session.token, method, body, range })
}
try {
  const admin = await login('Admin'), mod = await login('Moderator'), learner = await login('Learner')
  diagnosticPage = learner.page
  const c = await request(admin, '/api/admin/courses', 'POST', { slug: `media-${suffix}`, title: `Media ${suffix}`, jlptLevel: 'N5', sortOrder: 0 })
  assert.equal(c.status, 201)
  const course = (await request(admin, `/api/admin/courses/${c.data.id}/publish`, 'POST', { version: c.data.version })).data
  const l = await request(mod, `/api/admin/courses/${course.id}/lessons`, 'POST', { slug: 'media-1', title: 'Bài thử học liệu', sortOrder: 0 })
  assert.equal(l.status, 201)
  const page = mod.page
  await page.goto(`${origin}/admin/lessons/${l.data.id}/media`)
  stage = 'upload from UI'
  const pdf = samplePdf(), wav = sampleWav()
  const uploaded = []
  for (const [name, kind, mimeType, buffer] of [['source.pdf', 'Pdf', 'application/pdf', pdf], ['track.wav', 'Audio', 'audio/wav', wav]]) {
    await page.getByRole('button', { name: 'Tải file lên', exact: true }).click()
    await page.getByLabel('Loại file', { exact: true }).selectOption(kind)
    await page.getByLabel('Chọn file', { exact: true }).setInputFiles({ name, mimeType, buffer })
    const response = page.waitForResponse(r => r.url() === api + '/api/admin/media' && r.request().method() === 'POST')
    await page.getByRole('button', { name: 'Tải file', exact: true }).click()
    const r = await response; assert.equal(r.status(), 201); uploaded.push(await r.json())
    await expect(page.getByRole('dialog')).toHaveCount(0)
  }
  stage = 'attach metadata from UI'
  await page.getByRole('button', { name: 'Gắn và sắp học liệu', exact: true }).click()
  await page.getByRole('button', { name: 'Thêm source.pdf', exact: true }).click()
  await page.getByRole('button', { name: 'Thêm track.wav', exact: true }).click()
  await page.getByLabel('Trang bắt đầu PDF 1', { exact: true }).fill('2')
  await page.getByLabel('Trang kết thúc PDF 1', { exact: true }).fill('3')
  const save = page.waitForResponse(r => r.url().endsWith(`/lessons/${l.data.id}/media`) && r.request().method() === 'PUT')
  await page.getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  const saved = await save; assert.equal(saved.status(), 200); const media = await saved.json()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  await expect(page.getByRole('heading', { name: 'PDF của bài (1)', exact: true })).toBeVisible()
  for (const width of [1440, 375]) {
    await page.setViewportSize({ width, height: 1000 })
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
    await page.screenshot({ path: path.join(artifacts, `media-live-${width}.png`), fullPage: true })
  }
  stage = 'editorial audio preview on Draft'
  await page.getByRole('button', { name: 'Nghe thử: track.wav', exact: true }).first().click()
  const previewAudio = page.getByRole('dialog').locator('audio')
  await expect.poll(() => previewAudio.evaluate(a => a.duration)).toBe(6)
  assert.ok((await previewAudio.getAttribute('src')).includes('/api/admin/media/'))
  await previewAudio.evaluate(async a => { await a.play() })
  await expect.poll(() => previewAudio.evaluate(a => a.currentTime)).toBeGreaterThan(0)
  await page.getByRole('button', { name: 'Đóng xem trước', exact: true }).click()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  stage = 'editorial PDF preview on Draft'
  await page.getByRole('button', { name: 'Xem PDF: source.pdf', exact: true }).first().click()
  await expect(page.getByRole('dialog').getByText('Trang PDF 2 / 4', { exact: true })).toBeVisible()
  await expect(page.getByRole('dialog').locator('.learning-pdf-frame')).toHaveAttribute('aria-busy', 'false')
  await page.getByRole('dialog').screenshot({ path: path.join(artifacts, 'editorial-pdf.png') })
  await page.getByRole('button', { name: 'Đóng xem trước', exact: true }).click()
  stage = 'learner publication and range'
  assert.equal((await request(learner, `/api/media/${uploaded[1].id}/content`)).status, 404)
  assert.equal((await request(mod, `/api/admin/lessons/${l.data.id}/publish`, 'POST', { version: media.version })).status, 200)
  const result = await request(learner, `/api/media/${uploaded[1].id}/content`, 'GET', undefined, 'bytes=10-29')
  assert.equal(result.status, 206); assert.deepEqual(result.data, [...wav.subarray(10, 30)])
  assert.equal(result.contentRange, `bytes 10-29/${wav.length}`); assert.equal(result.cache, 'no-store')
  const document = await request(learner, `/api/media/${uploaded[0].id}/content`); assert.equal(document.status, 200); assert.deepEqual(document.data, [...pdf])
  stage = 'native player and PDF in learner UI'
  let nativeRange = false
  learner.page.on('response', r => { if (r.url().includes('/api/media/') && r.url().endsWith('/content') && r.status() === 206) nativeRange = true })
  await learner.page.goto(`${origin}/learn/lessons/${l.data.id}?tab=media`)
  await learner.page.getByRole('button', { name: 'track.wav', exact: true }).click()
  const element = learner.page.locator('audio')
  await expect.poll(() => element.evaluate(a => a.duration)).toBe(6)
  stage = 'native speed and loop controls'
  await learner.page.getByLabel('Tốc độ phát', { exact: true }).selectOption('1.5')
  await learner.page.getByLabel('Lặp lại track', { exact: true }).check()
  await element.evaluate(async a => { a.currentTime = 2; await a.play() })
  await expect.poll(() => element.evaluate(a => a.currentTime)).toBeGreaterThan(2)
  assert.equal(await element.evaluate(a => a.playbackRate), 1.5)
  assert.equal(await element.evaluate(a => a.loop), true)
  await element.evaluate(a => a.pause())
  assert.ok(nativeRange)
  assert.equal(new URL(await element.getAttribute('src')).search, '')
  const cookie = (await learner.page.context().cookies(api + `/api/media/${uploaded[1].id}/content`)).find(c => c.name.startsWith('kotoba.media.'))
  assert.ok(cookie?.httpOnly && cookie.secure && cookie.sameSite === 'Strict')
  await expect(learner.page.getByText('Xem transcript', { exact: true })).toHaveCount(0)
  stage = 'physical PDF rendering'
  await learner.page.getByRole('button', { name: 'Mở PDF: source.pdf', exact: true }).click()
  await expect(learner.page.getByText('Trang PDF 2 / 4', { exact: true })).toBeVisible()
  await learner.page.getByText('Văn bản trang PDF 2', { exact: true }).click()
  await expect(learner.page.getByText('Physical page 2', { exact: true })).toBeVisible()
  await learner.page.getByRole('button', { name: 'Trang PDF sau', exact: true }).click()
  await expect(learner.page.getByText('Physical page 3', { exact: true })).toBeVisible()
  await expect(learner.page.getByRole('button', { name: 'Trang PDF sau', exact: true })).toBeDisabled()
  for (const width of [1440, 375]) {
    await learner.page.setViewportSize({ width, height: 1000 })
    await learner.page.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve))))
    await expect(learner.page.locator('.learning-pdf-frame')).toHaveAttribute('aria-busy', 'false')
    assert.ok(await learner.page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
    await learner.page.screenshot({ path: path.join(artifacts, `learner-media-${width}.png`), fullPage: true })
  }
  stage = 'kanji PDF reader'
  const kc = await request(admin, '/api/admin/courses', 'POST', { kind: 'Kanji', slug: `kanji-media-${suffix}`, title: 'Kanji PDF', jlptLevel: 'N5', sortOrder: 0 })
  assert.equal(kc.status, 201)
  assert.equal((await request(admin, `/api/admin/courses/${kc.data.id}/publish`, 'POST', { version: kc.data.version })).status, 200)
  const kl = await request(mod, `/api/admin/courses/${kc.data.id}/kanji-lessons`, 'POST', { slug: 'kanji-pdf', title: 'Kanji có PDF', sortOrder: 0 })
  assert.equal(kl.status, 201)
  const k = await request(mod, '/api/admin/kanji', 'POST', { character: String.fromCodePoint(0x26000 + parseInt(suffix.slice(0, 3), 16)), hanViet: 'Chữ kiểm thử', meaningVi: 'Dữ liệu thử PDF', onReadings: [], kunReadings: [], strokeCount: 1, mnemonic: `BrowserKanji-${suffix}`, jlptLevel: 'N5' })
  assert.equal(k.status, 201)
  const ki = await request(mod, `/api/admin/kanji-lessons/${kl.data.id}/items`, 'PUT', { version: kl.data.version, items: [{ kanjiId: k.data.id, sortOrder: 0 }] })
  assert.equal(ki.status, 200)
  const km = await request(mod, `/api/admin/kanji-lessons/${kl.data.id}/media`, 'PUT', { version: ki.data.lesson.version, documents: [{ assetId: uploaded[0].id, title: 'PDF Kanji', pageStart: 2, pageEnd: 3, sortOrder: 0 }], audio: [] })
  assert.equal(km.status, 200)
  assert.equal((await request(mod, `/api/admin/kanji-lessons/${kl.data.id}/publish`, 'POST', { version: km.data.version })).status, 200)
  await learner.page.goto(`${origin}/learn/kanji/lessons/${kl.data.id}?tab=media`)
  await learner.page.getByRole('button', { name: 'Mở PDF: PDF Kanji', exact: true }).click()
  await expect(learner.page.getByText('Trang PDF 2 / 4', { exact: true })).toBeVisible()
  await expect(learner.page.locator('.learning-pdf-frame')).toHaveAttribute('aria-busy', 'false')
  await learner.page.screenshot({ path: path.join(artifacts, 'kanji-pdf-375.png'), fullPage: true })
  assert.equal((await request(admin, `/api/admin/courses/${course.id}/unpublish`, 'POST', { version: course.version })).status, 200)
  assert.equal((await request(learner, `/api/media/${uploaded[1].id}/content`, 'GET', undefined, 'bytes=10-29')).status, 404)
  assert.equal(await learner.page.evaluate(async url => (await fetch(url, { credentials: 'include', headers: { Range: 'bytes=10-29' } })).status, api + `/api/media/${uploaded[1].id}/content`), 404)
  await fs.writeFile(path.join(artifacts, 'acceptance.json'), JSON.stringify({ realMultipartUpload: true, persistedAttachments: true, learnerDraftHidden: true, audioRange206: true, corsContentRangeExposed: true, unpublishRevokesNextRequest: true, responsive: true, nativeAudioPlayback: true, nativeAudioRange: true, speedAndLoop: true, physicalPdfRange: [2, 3], kanjiPdf: true, httpOnlyFileCookie: true }, null, 2))
  console.log('Media UI checks passed')
} catch (error) { if (diagnosticPage) await diagnosticPage.screenshot({ path: path.join(artifacts, 'failure.png'), fullPage: true }).catch(() => {}); const line = error.stack?.split('\n').find(l => l.includes('media-ui-smoke.mjs:'))?.trim() ?? ''; console.error(`Media UI check failed at ${stage}; ${line}`); process.exitCode = 1 }
finally { await browser.close() }
