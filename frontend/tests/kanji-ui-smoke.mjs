import { chromium, expect } from '@playwright/test'
import assert from 'node:assert/strict'
import fs from 'node:fs/promises'

let raw = ''
for await (const chunk of process.stdin) raw += chunk
const { api, origin, suffix, password, artifacts } = JSON.parse(raw)
await fs.mkdir(artifacts, { recursive: true })
const browser = await chromium.launch({ channel: 'chrome', headless: true })
let stage = 'login'
async function login(role) {
  const context = await browser.newContext({ reducedMotion: 'reduce' })
  const page = await context.newPage()
  await page.goto(origin + '/login')
  await page.getByLabel('Email', { exact: true }).fill(`AdminUi-${role}-${suffix}@example.test`)
  await page.getByLabel('Mật khẩu', { exact: true }).fill(password)
  const response = page.waitForResponse(api + '/api/auth/login')
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click()
  const auth = await (await response).json()
  await expect(page.locator('main h1')).toContainText('Hôm nay học gì?')
  return { page, token: auth.accessToken }
}
async function request(page, token, path, method = 'GET', body) {
  return page.evaluate(async ({ url, token, method, body }) => {
    const r = await fetch(url, { method, headers: { Authorization: `Bearer ${token}`, ...(body ? { 'Content-Type': 'application/json' } : {}) }, ...(body ? { body: JSON.stringify(body) } : {}) })
    return { status: r.status, data: await r.json() }
  }, { url: api + path, token, method, body })
}
async function save(page, path, method) {
  const response = page.waitForResponse(r => r.url() === api + path && r.request().method() === method)
  await page.getByRole('dialog').getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  const r = await response
  assert.ok(r.ok(), `save returned ${r.status()}`)
  const data = await r.json()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  return data
}
try {
  const admin = await login('Admin')
  const mod = await login('Moderator')
  const learner = await login('Learner')
  const courseResult = await request(admin.page, admin.token, '/api/admin/courses', 'POST', { slug: `kanji-${suffix}`, title: `N5 Kanji ${suffix}`, jlptLevel: 'N5', sortOrder: 0 })
  assert.equal(courseResult.status, 201)
  const course = courseResult.data
  assert.equal((await request(admin.page, admin.token, `/api/admin/courses/${course.id}/publish`, 'POST', { version: course.version })).status, 200)
  stage = 'admin creates independent Kanji course through UI'
  await admin.page.goto(origin + '/admin/courses')
  await admin.page.getByRole('button', { name: 'Tạo khóa học', exact: true }).click()
  await admin.page.getByLabel('Tiêu đề', { exact: true }).fill(`Kanji N5 ${suffix}`)
  await admin.page.getByLabel('Đường dẫn', { exact: true }).fill(`kanji-only-${suffix}`)
  await admin.page.getByLabel('Loại khóa học', { exact: true }).selectOption('Kanji')
  await admin.page.getByLabel('Thứ tự hiển thị', { exact: true }).fill('1')
  const createCourseResponse = admin.page.waitForResponse(r => r.url() === api + '/api/admin/courses' && r.request().method() === 'POST')
  await admin.page.getByRole('dialog').getByRole('button', { name: 'Tạo khóa học', exact: true }).click()
  const createdCourse = await createCourseResponse
  assert.equal(createdCourse.status(), 201)
  const kanjiCourse = await createdCourse.json()
  assert.equal(kanjiCourse.kind, 'Kanji')
  await expect(admin.page.getByRole('dialog')).toHaveCount(0)
  await admin.page.goto(`${origin}/admin/courses?query=${suffix}`)
  const kanjiCard = admin.page.locator('.content-list > li').filter({ has: admin.page.getByRole('heading', { name: kanjiCourse.title, exact: true }) })
  await expect(kanjiCard.getByRole('link', { name: 'Biên soạn kanji', exact: true })).toHaveAttribute('href', `/admin/courses/${kanjiCourse.id}/kanji-lessons`)
  await expect(kanjiCard.getByRole('link', { name: 'Biên soạn bài', exact: true })).toHaveCount(0)
  await admin.page.screenshot({ path: `${artifacts}/separate-courses.png`, fullPage: true })
  await kanjiCard.getByRole('button', { name: 'Xuất bản', exact: true }).click()
  const publishCourseResponse = admin.page.waitForResponse(api + `/api/admin/courses/${kanjiCourse.id}/publish`)
  await admin.page.getByRole('dialog').getByRole('button', { name: 'Xuất bản', exact: true }).click()
  assert.equal((await publishCourseResponse).status(), 200)
  await expect(admin.page.getByRole('dialog')).toHaveCount(0)
  // Pick an unused Extension-B ideograph, isolated to this fixture; test content is never seeded into dev.
  const character = String.fromCodePoint(0x21000 + parseInt(suffix.slice(0, 3), 16))
  stage = 'moderator character authoring'
  await mod.page.goto(origin + '/admin/kanji')
  await mod.page.getByRole('button', { name: 'Thêm kanji', exact: true }).click()
  await mod.page.getByLabel('Chữ kanji', { exact: true }).fill(character)
  await mod.page.getByLabel('Âm Hán Việt', { exact: true }).fill('Chữ kiểm thử')
  await mod.page.getByLabel('Nghĩa tiếng Việt', { exact: true }).fill('Nội dung fixture KOT-14')
  await mod.page.getByLabel('Âm On', { exact: true }).fill('オン')
  await mod.page.getByLabel('Âm Kun', { exact: true }).fill('くん')
  await mod.page.getByLabel('Gợi nhớ', { exact: true }).fill(`BrowserKanji-${suffix}`)
  const kanji = await save(mod.page, '/api/admin/kanji', 'POST')
  stage = 'link vocabulary using UI'
  const word = (await request(mod.page, mod.token, '/api/admin/vocabulary', 'POST', { surface: character, reading: 'かな', meaningVi: 'Từ fixture', partOfSpeech: 'Danh từ', jlptLevel: 'N5', usageNote: `BrowserContent-${suffix}`, examples: [] })).data
  await mod.page.goto(origin + '/admin/vocabulary')
  await mod.page.getByLabel('Tìm cách viết, kana hoặc nghĩa').fill(character)
  await mod.page.getByRole('button', { name: 'Tìm kiếm', exact: true }).click()
  await mod.page.getByRole('button', { name: `Liên kết kanji: ${character}`, exact: true }).click()
  await mod.page.getByLabel('Tìm chữ để thêm', { exact: true }).fill(character)
  await mod.page.getByRole('button', { name: `Thêm ${character} — Chữ kiểm thử`, exact: true }).click()
  await save(mod.page, `/api/admin/vocabulary/${word.id}/kanji`, 'PUT')
  stage = 'create and publish independent lesson through UI'
  await mod.page.goto(`${origin}/admin/courses/${kanjiCourse.id}/kanji-lessons`)
  await mod.page.getByRole('button', { name: 'Tạo bài kanji', exact: true }).click()
  await mod.page.getByLabel('Tiêu đề', { exact: true }).fill('Kanji độc lập')
  await mod.page.getByLabel('Đường dẫn', { exact: true }).fill('kanji-25')
  await mod.page.getByLabel('Thứ tự', { exact: true }).fill('25')
  const lesson = await save(mod.page, `/api/admin/courses/${kanjiCourse.id}/kanji-lessons`, 'POST')
  await mod.page.getByRole('link', { name: 'Nội dung bài', exact: true }).click()
  await mod.page.getByRole('button', { name: 'Chọn và sắp chữ', exact: true }).click()
  await mod.page.getByLabel('Tìm chữ để thêm', { exact: true }).fill(character)
  await mod.page.getByRole('button', { name: `Thêm ${character} — Chữ kiểm thử`, exact: true }).click()
  await save(mod.page, `/api/admin/kanji-lessons/${lesson.id}/items`, 'PUT')
  stage = 'author compounds and examples through UI'
  await mod.page.goto(`${origin}/admin/kanji-lessons/${lesson.id}/content`)
  await mod.page.getByRole('button', { name: 'Sửa từ ghép và ví dụ', exact: true }).click()
  await mod.page.getByRole('button', { name: `Thêm từ ${character} · かな`, exact: true }).click()
  await mod.page.getByRole('button', { name: 'Thêm ví dụ', exact: true }).click()
  await mod.page.getByLabel('Câu Nhật 1', { exact: true }).fill(`${character}です。`)
  await mod.page.getByLabel('Cách đọc câu 1', { exact: true }).fill('かなです。')
  await mod.page.getByLabel('Bản dịch ví dụ 1', { exact: true }).fill('Đây là chữ kiểm thử.')
  await save(mod.page, `/api/admin/kanji-lessons/${lesson.id}/content`, 'PUT')
  assert.equal((await request(learner.page, learner.token, `/api/vocabulary/${word.id}`)).status, 404)
  await mod.page.goto(`${origin}/admin/courses/${kanjiCourse.id}/kanji-lessons`)
  assert.equal((await request(learner.page, learner.token, `/api/kanji/${kanji.id}`)).status, 404)
  await mod.page.getByRole('button', { name: 'Xuất bản', exact: true }).click()
  await save(mod.page, `/api/admin/kanji-lessons/${lesson.id}/publish`, 'POST')
  stage = 'learner reverse lookup and browser navigation'
  await learner.page.setViewportSize({ width: 375, height: 900 })
  await learner.page.goto(`${origin}/learn/kanji/courses/${kanjiCourse.id}`)
  await learner.page.getByRole('link', { name: 'Kanji độc lập', exact: true }).click()
  await expect(learner.page.getByText(`${character}です。`, { exact: true })).toBeVisible()
  await learner.page.getByText('Xem cách đọc cả câu', { exact: true }).click()
  await expect(learner.page.getByText('かなです。', { exact: true })).toBeVisible()
  await learner.page.getByRole('button', { name: `Tra từ ${character}`, exact: true }).click()
  await expect(learner.page.getByRole('dialog').locator('.lookup-reading')).toHaveText('かな')
  await learner.page.keyboard.press('Escape')
  await learner.page.getByRole('link', { name: `${character} Chữ kiểm thử`, exact: true }).click()
  await expect(learner.page.getByRole('heading', { name: `Kanji ${character} · Chữ kiểm thử` })).toBeVisible()
  await learner.page.getByRole('button', { name: `${character} · かな`, exact: true }).click()
  await learner.page.getByRole('button', { name: 'Xem chi tiết', exact: true }).click()
  await expect(learner.page.getByRole('link', { name: `${character} Chữ kiểm thử`, exact: true })).toBeVisible()
  await learner.page.keyboard.press('Escape')
  await learner.page.screenshot({ path: `${artifacts}/learner-kanji-375.png`, fullPage: true })
  assert.equal(await learner.page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true)
  stage = 'published shared permissions'
  assert.equal((await request(mod.page, mod.token, `/api/admin/kanji/${kanji.id}`, 'PUT', { ...kanji, meaningVi: 'blocked' })).status, 403)
  console.log('Kanji UI checks passed')
} catch (e) {
  console.error(`Kanji stage: ${stage}; ${e.message}`)
  process.exitCode = 1
} finally { await browser.close() }
