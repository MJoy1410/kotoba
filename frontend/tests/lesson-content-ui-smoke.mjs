import assert from 'node:assert/strict'
import { mkdir } from 'node:fs/promises'
import path from 'node:path'
import { chromium, expect } from '@playwright/test'
let input = ''
for await (const chunk of process.stdin) input += chunk
const { api, origin, suffix, password, artifacts } = JSON.parse(input)
const browser = await chromium.launch({ channel: 'chrome', headless: true })
await mkdir(artifacts, { recursive: true })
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
async function request(page, token, endpoint, method = 'GET', body) {
  return page.evaluate(async ({ url, token, method, body }) => {
    const response = await fetch(url, { method, headers: { Authorization: `Bearer ${token}`, ...(body ? { 'Content-Type': 'application/json' } : {}) }, ...(body ? { body: JSON.stringify(body) } : {}) })
    const text = await response.text()
    return { status: response.status, data: text ? JSON.parse(text) : null }
  }, { url: api + endpoint, token, method, body })
}
async function addExample(page) {
  await page.getByRole('button', { name: 'Thêm ví dụ', exact: true }).click()
  await page.getByLabel('Câu Nhật 1', { exact: true }).fill('私は会社員です。')
  await page.getByLabel('Cách đọc câu 1', { exact: true }).fill('わたしはかいしゃいんです。')
  await page.getByLabel('Bản dịch ví dụ 1', { exact: true }).fill('Tôi là nhân viên công ty.')
  await page.getByRole('button', { name: 'Thêm đoạn', exact: true }).click()
  await page.getByLabel('Chữ gốc', { exact: true }).nth(0).fill('私')
  await page.getByLabel('Furigana (tùy chọn)', { exact: true }).nth(0).fill('わたし')
  await page.getByRole('button', { name: 'Thêm đoạn', exact: true }).click()
  await page.getByLabel('Chữ gốc', { exact: true }).nth(1).fill('は会社員です。')
}
try {
  const { page, token } = await login('Admin')
  stage = 'vocabulary UI creation'
  await page.goto(origin + '/admin/vocabulary')
  await page.getByRole('button', { name: 'Thêm từ vựng', exact: true }).click()
  await page.getByLabel('Cách viết', { exact: true }).fill('私')
  await page.getByLabel('Kana', { exact: true }).fill('わたし')
  await page.getByLabel('Nghĩa tiếng Việt', { exact: true }).fill('Tôi, ngôi thứ nhất')
  await page.getByLabel('Loại từ', { exact: true }).fill('Đại từ')
  await page.getByLabel('Ghi chú cách dùng và nguồn (tùy chọn)').fill(`BrowserContent-${suffix}`)
  await addExample(page)
  const created = page.waitForResponse(r => r.url() === api + '/api/admin/vocabulary' && r.request().method() === 'POST')
  await page.getByRole('dialog').getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  const response = await created
  assert.equal(response.status(), 201)
  const word = await response.json()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  await page.getByLabel('Tìm cách viết, kana hoặc nghĩa').fill('わたし')
  await page.getByRole('button', { name: 'Tìm kiếm', exact: true }).click()
  await page.getByRole('button', { name: 'Sửa từ: 私', exact: true }).click()
  await page.getByLabel('Từ để tra nhanh', { exact: true }).nth(0).selectOption(word.id)
  const edited = page.waitForResponse(r => r.url() === `${api}/api/admin/vocabulary/${word.id}` && r.request().method() === 'PUT')
  await page.getByRole('dialog').getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  assert.equal((await edited).status(), 200)
  await expect(page.getByRole('dialog')).toHaveCount(0)

  stage = 'link and grammar UI'
  const courseResult = await request(page, token, '/api/admin/courses', 'POST', { slug: `content-${suffix}`, title: 'N5 — nguồn bài 1', jlptLevel: 'N5', sortOrder: 0 })
  assert.equal(courseResult.status, 201)
  const course = courseResult.data
  assert.equal((await request(page, token, `/api/admin/courses/${course.id}/publish`, 'POST', { version: course.version })).status, 200)
  const lessonResult = await request(page, token, `/api/admin/courses/${course.id}/lessons`, 'POST', { slug: 'bai-1', title: 'Tên của bạn là gì?', sortOrder: 1 })
  assert.equal(lessonResult.status, 201)
  const lesson = lessonResult.data
  await page.goto(`${origin}/admin/lessons/${lesson.id}/content`)
  await page.getByRole('button', { name: 'Chọn và sắp xếp từ', exact: true }).click()
  await page.getByLabel('Tìm từ trong thư viện', { exact: true }).fill('わたし')
  await page.getByRole('button', { name: 'Tìm từ', exact: true }).click()
  await page.getByRole('button', { name: 'Chọn từ: 私', exact: true }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  await page.getByRole('button', { name: 'Ngữ pháp 0', exact: true }).click()
  await page.getByRole('button', { name: 'Thêm ngữ pháp', exact: true }).click()
  await page.getByLabel('Tên ngữ pháp', { exact: true }).fill('N1 là N2')
  await page.getByLabel('Mẫu cấu trúc', { exact: true }).fill('N1 は N2 です。')
  await page.getByLabel('Giải thích tiếng Việt', { exact: true }).fill('Giới thiệu nghề nghiệp. Trợ từ は đọc là わ.')
  await addExample(page)
  await page.getByLabel('Từ để tra nhanh', { exact: true }).nth(0).selectOption(word.id)
  await page.getByRole('dialog').getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  await expect(page.getByRole('heading', { name: 'N1 là N2', exact: true })).toBeVisible()
  await page.setViewportSize({ width: 1440, height: 1000 })
  await page.screenshot({ path: path.join(artifacts, 'content-live-desktop.png'), fullPage: true })
  await page.setViewportSize({ width: 375, height: 900 })
  assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true)
  await page.screenshot({ path: path.join(artifacts, 'content-live-mobile.png'), fullPage: true })

  stage = 'learner visibility and shared-entry enforcement'
  const learner = await login('Learner')
  assert.equal((await request(learner.page, learner.token, `/api/lessons/${lesson.id}/content`)).status, 404)
  const snapshot = (await request(page, token, `/api/admin/lessons/${lesson.id}/content`)).data
  assert.equal((await request(page, token, `/api/admin/lessons/${lesson.id}/publish`, 'POST', { version: snapshot.lesson.version })).status, 200)
  const content = await request(learner.page, learner.token, `/api/lessons/${lesson.id}/content`)
  assert.equal(content.status, 200)
  assert.equal(content.data.grammar[0].examples[0].segments[0].vocabularyId, word.id)
  assert.equal(content.data.grammar[0].examples[0].sentenceJa, '私は会社員です。')
  const moderator = await login('Moderator')
  await moderator.page.goto(origin + '/admin/vocabulary?query=わたし')
  await moderator.page.getByRole('button', { name: 'Sửa từ: 私', exact: true }).click()
  const forbidden = moderator.page.waitForResponse(r => r.url() === `${api}/api/admin/vocabulary/${word.id}` && r.request().method() === 'PUT')
  await moderator.page.getByRole('dialog').getByRole('button', { name: 'Lưu nội dung', exact: true }).click()
  assert.equal((await forbidden).status(), 403)
  await expect(moderator.page.getByRole('dialog').getByRole('alert')).toBeFocused()
  await expect(moderator.page.getByRole('dialog').getByRole('button', { name: 'Lưu nội dung', exact: true })).toBeDisabled()
  console.log('Lesson content UI checks passed')
} catch (error) { console.error(`Lesson content UI failed at ${stage}: ${error.message}`); process.exitCode = 1 }
finally { await browser.close() }
