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
  await expect(page.locator('main h1')).toContainText('mừng bạn đến với Kotoba')
  return { page, token: auth.accessToken }
}
async function read(page, token, endpoint) {
  return page.evaluate(async ({ url, token }) => {
    const response = await fetch(url, { headers: { Authorization: `Bearer ${token}` } })
    const text = await response.text()
    return { status: response.status, data: text ? JSON.parse(text) : null }
  }, { url: api + endpoint, token })
}
try {
  const { page: admin } = await login('Admin')
  await admin.goto(origin + '/admin/courses')
  await admin.getByRole('button', { name: 'Tạo khóa học', exact: true }).click()
  let dialog = admin.getByRole('dialog')
  const courseTitle = `N5 日本語 ${suffix}`
  await dialog.getByLabel('Tiêu đề', { exact: true }).fill(courseTitle)
  await dialog.getByLabel('Đường dẫn', { exact: true }).fill(`n5-${suffix}`)
  const create = admin.waitForResponse(r => r.url() === api + '/api/admin/courses' && r.request().method() === 'POST')
  await dialog.getByRole('button', { name: 'Tạo khóa học', exact: true }).click()
  const created = await create
  assert.equal(created.status(), 201)
  const course = await created.json()
  await expect(dialog).toHaveCount(0)
  await admin.getByLabel('Tìm theo tiêu đề hoặc đường dẫn').fill(suffix)
  await admin.getByRole('button', { name: 'Tìm kiếm', exact: true }).click()
  await expect(admin.locator('.content-list > li')).toHaveCount(1)
  await admin.getByRole('button', { name: 'Xuất bản', exact: true }).click()
  await admin.getByRole('dialog').getByRole('button', { name: 'Xuất bản', exact: true }).click()
  await expect(admin.getByText('Đã xuất bản', { exact: true })).toBeVisible()

  stage = 'moderator lesson creation and publication'
  const { page: moderator } = await login('Moderator')
  await moderator.goto(`${origin}/admin/courses/${course.id}/lessons`)
  await expect(moderator.getByRole('heading', { name: courseTitle })).toBeVisible()
  await moderator.getByRole('button', { name: 'Tạo bài học', exact: true }).click()
  dialog = moderator.getByRole('dialog')
  await dialog.getByLabel('Tiêu đề', { exact: true }).fill('Bài 25 自由に学ぶ')
  await dialog.getByLabel('Đường dẫn', { exact: true }).fill('bai-25')
  await dialog.getByLabel('Thứ tự hiển thị').fill('25')
  await dialog.getByLabel('Tóm tắt', { exact: true }).fill('Kiểm chứng metadata học tự do, chưa phải học liệu mẫu KOT-13.')
  const createLesson = moderator.waitForResponse(r => r.url() === `${api}/api/admin/courses/${course.id}/lessons` && r.request().method() === 'POST')
  await dialog.getByRole('button', { name: 'Tạo bài học', exact: true }).click()
  const lessonResponse = await createLesson
  assert.equal(lessonResponse.status(), 201)
  const lesson = await lessonResponse.json()
  const { page: learner, token } = await login('Learner')
  assert.equal((await read(learner, token, `/api/lessons/${lesson.id}`)).status, 404)
  assert.equal((await read(learner, token, '/api/admin/courses')).status, 403)
  await learner.goto(origin + '/admin/courses')
  await expect(learner.getByRole('heading', { name: 'Bạn không có quyền biên soạn nội dung' })).toBeVisible()
  await moderator.getByRole('button', { name: 'Xuất bản', exact: true }).click()
  await moderator.getByRole('dialog').getByRole('button', { name: 'Xuất bản', exact: true }).click()
  await expect(moderator.getByText('Đã xuất bản', { exact: true })).toBeVisible()
  await expect(moderator.getByRole('button', { name: 'Chỉnh sửa', exact: true })).toHaveCount(0)
  const readable = await read(learner, token, `/api/lessons/${lesson.id}`)
  assert.equal(readable.status, 200)
  assert.equal(readable.data.sortOrder, 25)
  assert.equal((await read(learner, token, `/api/courses/${course.id}/lessons`)).data.items.length, 1)
  await moderator.setViewportSize({ width: 1440, height: 1000 })
  await moderator.screenshot({ path: path.join(artifacts, 'lesson-live-desktop.png'), fullPage: true })
  await moderator.setViewportSize({ width: 375, height: 900 })
  await moderator.screenshot({ path: path.join(artifacts, 'lesson-live-mobile.png'), fullPage: true })
  assert.equal(await moderator.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true, 'Mobile lesson page must not overflow')

  stage = 'course unpublication hides lesson'
  await admin.getByRole('button', { name: 'Gỡ xuất bản', exact: true }).click()
  await admin.getByRole('dialog').getByRole('button', { name: 'Gỡ xuất bản', exact: true }).click()
  await expect(admin.getByText('Bản nháp', { exact: true })).toBeVisible()
  assert.equal((await read(learner, token, `/api/lessons/${lesson.id}`)).status, 404)
  console.log('Curriculum UI checks passed')
} catch (error) {
  console.error(`Curriculum UI failed at ${stage}: ${error.message}`)
  process.exitCode = 1
} finally { await browser.close() }
