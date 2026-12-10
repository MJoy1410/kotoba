import { chromium, expect } from '@playwright/test'
import assert from 'node:assert/strict'
import fs from 'node:fs/promises'
import path from 'node:path'

let raw = ''; for await (const chunk of process.stdin) raw += chunk
const { api, origin, suffix, password, artifacts } = JSON.parse(raw)
await fs.mkdir(artifacts, { recursive: true })
const browser = await chromium.launch({ channel: 'chrome', headless: true })
let stage = 'login'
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
  const c = await request(admin, '/api/admin/courses', 'POST', { slug: `media-${suffix}`, title: `Media ${suffix}`, jlptLevel: 'N5', sortOrder: 0 })
  assert.equal(c.status, 201)
  const course = (await request(admin, `/api/admin/courses/${c.data.id}/publish`, 'POST', { version: c.data.version })).data
  const l = await request(mod, `/api/admin/courses/${course.id}/lessons`, 'POST', { slug: 'media-1', title: 'Bài thử học liệu', sortOrder: 0 })
  assert.equal(l.status, 201)
  const page = mod.page
  await page.goto(`${origin}/admin/lessons/${l.data.id}/media`)
  stage = 'upload from UI'
  const pdf = Buffer.from('%PDF-1.4\n1 0 obj <</Type /Catalog>> endobj\ntrailer <</Root 1 0 R>>\n%%EOF\n')
  const wav = Buffer.alloc(204)
  wav.write('RIFF', 0); wav.writeUInt32LE(196, 4); wav.write('WAVEfmt ', 8); wav.writeUInt32LE(16, 16); wav.writeUInt16LE(1, 20); wav.writeUInt16LE(1, 22); wav.writeUInt32LE(8000, 24); wav.writeUInt32LE(16000, 28); wav.writeUInt16LE(2, 32); wav.writeUInt16LE(16, 34); wav.write('data', 36); wav.writeUInt32LE(160, 40)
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
  await page.getByLabel('Trang bắt đầu PDF 1', { exact: true }).fill('1')
  await page.getByLabel('Trang kết thúc PDF 1', { exact: true }).fill('2')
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
  stage = 'learner publication and range'
  assert.equal((await request(learner, `/api/media/${uploaded[1].id}/content`)).status, 404)
  assert.equal((await request(mod, `/api/admin/lessons/${l.data.id}/publish`, 'POST', { version: media.version })).status, 200)
  const result = await request(learner, `/api/media/${uploaded[1].id}/content`, 'GET', undefined, 'bytes=10-29')
  assert.equal(result.status, 206); assert.deepEqual(result.data, [...wav.subarray(10, 30)])
  assert.equal(result.contentRange, 'bytes 10-29/204'); assert.equal(result.cache, 'no-store')
  const document = await request(learner, `/api/media/${uploaded[0].id}/content`); assert.equal(document.status, 200); assert.deepEqual(document.data, [...pdf])
  assert.equal((await request(admin, `/api/admin/courses/${course.id}/unpublish`, 'POST', { version: course.version })).status, 200)
  assert.equal((await request(learner, `/api/media/${uploaded[1].id}/content`, 'GET', undefined, 'bytes=10-29')).status, 404)
  await fs.writeFile(path.join(artifacts, 'acceptance.json'), JSON.stringify({ realMultipartUpload: true, persistedAttachments: true, learnerDraftHidden: true, audioRange206: true, corsContentRangeExposed: true, unpublishRevokesNextRequest: true, responsive: true }, null, 2))
  console.log('Media UI checks passed')
} catch { console.error(`Media UI check failed at ${stage}`); process.exitCode = 1 }
finally { await browser.close() }
