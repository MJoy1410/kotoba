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
  const admin = await login('Admin'), learner = await login('Learner')
  diagnosticPage = learner.page
  async function ok(session, url, method, body, status = 200) { const r = await request(session, url, method, body); assert.equal(r.status, status); return r.data }
  const c = await ok(admin, '/api/admin/courses', 'POST', { slug: `personal-${suffix}`, title: 'Khóa tiến độ', jlptLevel: 'N5', sortOrder: 0 }, 201)
  await ok(admin, `/api/admin/courses/${c.id}/publish`, 'POST', { version: c.version })
  const l = await ok(admin, `/api/admin/courses/${c.id}/lessons`, 'POST', { slug: 'personal', title: 'Bài tiến độ cá nhân', sortOrder: 0 }, 201)
  await ok(admin, `/api/admin/lessons/${l.id}/publish`, 'POST', { version: l.version })
  const url = `${origin}/learn/lessons/${l.id}`
  const a = learner.page, b = await a.context().newPage()
  await a.goto(url); await b.goto(url)
  await b.getByRole('button', { name: 'Mở ghi chú riêng', exact: true }).click()
  await expect(b.getByLabel('Ghi chú cho bài học', { exact: true })).toBeVisible()
  stage = 'start and save last section'
  await a.getByRole('button', { name: 'Bắt đầu học', exact: true }).click()
  await expect(a.getByText('Đang học', { exact: true })).toBeVisible()
  const sectionSave = a.waitForResponse(r => r.url().endsWith('/progress') && r.request().postDataJSON()?.lastSection === 'grammar')
  await a.getByRole('tab', { name: 'Ngữ pháp (0)', exact: true }).click()
  assert.equal((await sectionSave).status(), 200)
  await a.goto(url)
  await a.getByRole('button', { name: 'Tiếp tục học', exact: true }).click()
  await expect(a.getByRole('tab', { name: 'Ngữ pháp (0)', exact: true })).toHaveAttribute('aria-selected', 'true')
  stage = 'complete and reload'
  await a.getByRole('button', { name: 'Đánh dấu hoàn thành', exact: true }).click()
  await expect(a.getByText('Đã hoàn thành', { exact: true })).toBeVisible()
  await a.reload()
  await expect(a.getByText('Đã hoàn thành', { exact: true })).toBeVisible()
  await a.getByRole('button', { name: 'Bỏ đánh dấu hoàn thành', exact: true }).click()
  await expect(a.getByText('Đang học', { exact: true })).toBeVisible()
  stage = 'autosave note and competing initial create'
  await a.getByRole('button', { name: 'Mở ghi chú riêng', exact: true }).click()
  const note = a.getByLabel('Ghi chú cho bài học', { exact: true })
  await note.fill('Ghi chú 日本語 của learner')
  await expect(a.getByText('Đã lưu ghi chú', { exact: false })).toBeVisible()
  await b.getByLabel('Ghi chú cho bài học', { exact: true }).fill('Tab cũ không được ghi đè')
  await expect(b.getByRole('alert')).toContainText('tab khác')
  assert.equal((await ok(learner, `/api/lessons/${l.id}/personal`)).note.body, 'Ghi chú 日本語 của learner')
  b.once('dialog', d => d.accept())
  await b.getByRole('button', { name: 'Tải bản đã lưu', exact: true }).click()
  await expect(b.getByLabel('Ghi chú cho bài học', { exact: true })).toHaveValue('Ghi chú 日本語 của learner')
  stage = 'two tab update conflict'
  await note.fill('Bản mới từ tab A')
  await expect(a.getByText('Đã lưu ghi chú', { exact: false })).toBeVisible()
  await b.getByLabel('Ghi chú cho bài học', { exact: true }).fill('Tab B giữ bản đang gõ')
  await expect(b.getByRole('alert')).toContainText('tab khác')
  await expect(b.getByLabel('Ghi chú cho bài học', { exact: true })).toHaveValue('Tab B giữ bản đang gõ')
  stage = 'another account sees own empty state'
  await admin.page.goto(url)
  await admin.page.getByRole('button', { name: 'Mở ghi chú riêng', exact: true }).click()
  await expect(admin.page.getByLabel('Ghi chú cho bài học', { exact: true })).toHaveValue('')
  await expect(admin.page.getByText('Chưa bắt đầu', { exact: true })).toBeVisible()
  await admin.page.getByLabel('Ghi chú cho bài học', { exact: true }).fill('Riêng admin')
  await expect(admin.page.getByText('Đã lưu ghi chú', { exact: false })).toBeVisible()
  await a.reload()
  await expect(note).toHaveValue('Bản mới từ tab A')
  stage = 'course and section bars'
  await expect(a.getByRole('progressbar')).toHaveCount(1)
  await a.getByRole('checkbox', { name: 'Nội dung bài học', exact: true }).check()
  await expect(a.getByRole('progressbar', { name: 'Tiến độ bài học', exact: true })).toHaveAttribute('value', '100')
  await a.goto(`${origin}/learn/courses/${c.id}`)
  await expect(a.getByText('1/1 bài đã hoàn thành', { exact: true })).toBeVisible()
  await a.reload()
  await expect(a.getByRole('progressbar', { name: 'Tiến độ khóa học', exact: true })).toHaveAttribute('value', '100')
  stage = 'kanji independent progress'
  const kc = await ok(admin, '/api/admin/courses', 'POST', { slug: `personal-kanji-${suffix}`, title: 'Khóa kanji tiến độ', jlptLevel: 'N5', sortOrder: 0, kind: 'Kanji' }, 201)
  await ok(admin, `/api/admin/courses/${kc.id}/publish`, 'POST', { version: kc.version })
  const kl = await ok(admin, `/api/admin/courses/${kc.id}/kanji-lessons`, 'POST', { slug: 'personal-kanji', title: 'Kanji tiến độ', sortOrder: 0 }, 201)
  const k = await ok(admin, '/api/admin/kanji', 'POST', { character: '一', hanViet: 'NHẤT', meaningVi: 'Một', onReadings: ['イチ'], kunReadings: ['ひと'], strokeCount: 1, jlptLevel: 'N5', mnemonic: `BrowserKanji-${suffix}` }, 201)
  const ki = await ok(admin, `/api/admin/kanji-lessons/${kl.id}/items`, 'PUT', { version: kl.version, items: [{ kanjiId: k.id, sortOrder: 0 }] })
  await ok(admin, `/api/admin/kanji-lessons/${kl.id}/publish`, 'POST', { version: ki.lesson.version })
  await a.goto(`${origin}/learn/kanji/lessons/${kl.id}`)
  await a.getByRole('button', { name: 'Bắt đầu học', exact: true }).click()
  await a.getByRole('button', { name: 'Đánh dấu hoàn thành', exact: true }).click()
  await expect(a.getByText('Đã hoàn thành', { exact: true })).toBeVisible()
  await a.reload()
  await expect(a.getByText('Đã hoàn thành', { exact: true })).toBeVisible()
  await a.getByRole('button', { name: 'Mở ghi chú riêng', exact: true }).click()
  await a.getByLabel('Ghi chú cho bài học', { exact: true }).fill('Ghi chú kanji riêng')
  await expect(a.getByText('Đã lưu ghi chú', { exact: false })).toBeVisible()
  await a.reload()
  await a.getByRole('button', { name: 'Mở ghi chú riêng', exact: true }).click()
  await expect(a.getByLabel('Ghi chú cho bài học', { exact: true })).toHaveValue('Ghi chú kanji riêng')
  await a.getByRole('button', { name: 'Đóng bảng ghi chú', exact: true }).click()
  await expect(a.getByRole('progressbar')).toHaveCount(1)
  await a.getByRole('checkbox', { name: 'Chữ kanji', exact: true }).uncheck()
  await expect(a.getByRole('progressbar', { name: 'Tiến độ bài học', exact: true })).toHaveAttribute('value', '0')
  assert.equal((await ok(learner, `/api/courses/${kc.id}/personal`)).completedLessons, 0)
  for (const width of [1440, 375]) {
    await a.setViewportSize({ width, height: 900 })
    assert.ok(await a.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
    await a.screenshot({ path: path.join(artifacts, `kanji-${width}.png`), fullPage: true })
  }
  await fs.writeFile(path.join(artifacts, 'acceptance.json'), JSON.stringify({ postgresPersistence: true, coursePercentBar: true, lessonPercentBar: true, sectionToggles: true, resumeSection: true, completionReversible: true, notesAutosave: true, firstCreateConflict: true, updateConflict: true, twoAccountIsolation: true, kanjiProgress: true, responsive: true }, null, 2))
  console.log('Personal learning UI checks passed')
} catch (error) {
  if (diagnosticPage) await diagnosticPage.screenshot({ path: path.join(artifacts, 'failure.png'), fullPage: true }).catch(() => {})
  const line = error.stack?.split('\n').find(l => l.includes('personal-learning-ui-smoke.mjs:'))?.trim() ?? ''
  console.error(`Personal learning UI check failed at ${stage}; ${line}`); process.exitCode = 1
} finally { await browser.close() }
