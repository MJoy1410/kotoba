import assert from 'node:assert/strict'
import { mkdir } from 'node:fs/promises'
import path from 'node:path'
import { chromium, expect } from '@playwright/test'

let input = ''
for await (const chunk of process.stdin) input += chunk
const { api, origin, suffix, password, ids, artifacts } = JSON.parse(input)
const email = (role) => `AdminUi-${role}-${suffix}@example.test`
const browser = await chromium.launch({ channel: 'chrome', headless: true })
await mkdir(artifacts, { recursive: true })
let stage = 'admin login'
const errors = []
const loginHeading = (page) =>
  page.getByRole('heading', { name: 'Chào bạn, lại gặp rồi!', exact: true })
const adminHeading = (page) =>
  page.getByRole('heading', { name: 'Quản lý tài khoản', exact: true })
async function login(page, role) {
  await page.goto(origin + '/login')
  await expect(loginHeading(page)).toBeVisible()
  await page.getByLabel('Email', { exact: true }).fill(email(role))
  await page.getByLabel('Mật khẩu', { exact: true }).fill(password)
  const response = page.waitForResponse(api + '/api/auth/login')
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click()
  const auth = await (await response).json()
  await expect(page.locator('main h1')).toContainText(
    /mừng bạn đến với Kotoba|Quản lý tài khoản/,
  )
  return auth.accessToken
}
async function find(page, role) {
  await page.getByLabel('Tìm theo email hoặc tên').fill(email(role))
  await page.getByRole('button', { name: 'Tìm kiếm', exact: true }).click()
  await expect(page.getByRole('table')).toBeVisible()
  await expect(page.locator('tbody tr')).toHaveCount(1)
  await expect(page.locator('tbody tr')).toContainText(email(role))
  return page.locator('tbody tr')
}
try {
  const adminContext = await browser.newContext({
    viewport: { width: 1440, height: 1000 },
    reducedMotion: 'reduce',
  })
  const page = await adminContext.newPage()
  page.on('pageerror', (error) => errors.push(error.message))
  const adminToken = await login(page, 'Admin')
  await page
    .getByRole('link', { name: 'Quản lý tài khoản', exact: true })
    .click()
  await expect(adminHeading(page)).toBeVisible()
  await page.getByLabel('Tìm theo email hoặc tên').fill(suffix)
  await page.getByRole('button', { name: 'Tìm kiếm', exact: true }).click()
  await expect(page.locator('tbody tr')).toHaveCount(3)
  await page.screenshot({
    path: path.join(artifacts, 'accounts-desktop.png'),
    fullPage: true,
  })
  await page.setViewportSize({ width: 375, height: 812 })
  assert.equal(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
    true,
  )
  await page.screenshot({
    path: path.join(artifacts, 'accounts-mobile.png'),
    fullPage: true,
  })
  await page.setViewportSize({ width: 1440, height: 1000 })

  stage = 'learner and moderator route protection'
  const learnerContext = await browser.newContext()
  const learner = await learnerContext.newPage()
  await login(learner, 'Learner')
  await expect(
    learner.getByRole('link', { name: 'Quản lý tài khoản', exact: true }),
  ).toHaveCount(0)
  await learner.goto(origin + '/admin/users')
  await expect(
    learner.getByRole('heading', {
      name: 'Bạn không có quyền quản lý tài khoản',
    }),
  ).toBeVisible()
  const moderatorContext = await browser.newContext()
  const moderator = await moderatorContext.newPage()
  await login(moderator, 'Moderator')
  await moderator.goto(origin + '/admin/users')
  await expect(
    moderator.getByRole('heading', {
      name: 'Bạn không có quyền quản lý tài khoản',
    }),
  ).toBeVisible()

  stage = 'role edit and revoked learner session'
  const row = await find(page, 'Learner')
  await row.getByRole('button', { name: /^Đổi vai trò:/ }).click()
  const dialog = page.getByRole('dialog')
  await expect(dialog).toBeVisible()
  await dialog
    .getByRole('checkbox', { name: 'Learner Học viên', exact: true })
    .uncheck()
  await dialog
    .getByRole('checkbox', {
      name: 'Moderator Biên soạn và xuất bản',
      exact: true,
    })
    .check()
  await page.screenshot({
    path: path.join(artifacts, 'change-roles-dialog.png'),
    fullPage: true,
  })
  await dialog.getByRole('button', { name: 'Xác nhận lưu' }).click()
  await expect(dialog).toHaveCount(0)
  await expect(page.locator('tbody tr')).toContainText('Moderator')
  await learner.goto(origin + '/account')
  await expect(loginHeading(learner)).toBeVisible()
  await login(learner, 'Learner')
  await learner.goto(origin + '/account')
  await expect(learner.locator('.role-badge')).toContainText('Moderator')

  stage = 'lock unlock and login protection'
  await page
    .locator('tbody tr')
    .getByRole('button', { name: /^Khóa:/ })
    .click()
  await dialog.getByRole('button', { name: 'Xác nhận lưu' }).click()
  await expect(page.locator('tbody tr')).toContainText('Đã khóa')
  await learner
    .getByRole('button', { name: 'Kiểm tra phiên', exact: true })
    .click()
  await expect(loginHeading(learner)).toBeVisible()
  await learner.getByLabel('Email', { exact: true }).fill(email('Learner'))
  await learner.getByLabel('Mật khẩu', { exact: true }).fill(password)
  await learner.getByRole('button', { name: 'Đăng nhập', exact: true }).click()
  await expect(learner.getByRole('alert')).toContainText('không đúng')
  await page
    .locator('tbody tr')
    .getByRole('button', { name: /^Mở khóa:/ })
    .click()
  await dialog.getByRole('button', { name: 'Xác nhận lưu' }).click()
  await expect(page.locator('tbody tr')).toContainText('Đang hoạt động')
  await login(learner, 'Learner')

  stage = 'stale edit conflict does not overwrite newer state'
  await page
    .locator('tbody tr')
    .getByRole('button', { name: /^Đổi vai trò:/ })
    .click()
  const read = await adminContext.request.get(
    api + '/api/admin/users?query=' + encodeURIComponent(email('Learner')),
    { headers: { Authorization: `Bearer ${adminToken}` } },
  )
  const target = (await read.json()).items[0]
  const modified = await adminContext.request.post(
    api + `/api/admin/users/${ids[1]}/roles`,
    {
      headers: { Authorization: `Bearer ${adminToken}`, Origin: origin },
      data: { roles: ['Learner'], version: target.version },
    },
  )
  assert.equal(modified.status(), 200)
  await dialog.getByRole('button', { name: 'Xác nhận lưu' }).click()
  await expect(dialog.getByRole('alert')).toContainText('đã thay đổi')
  await expect(
    dialog.getByRole('button', { name: 'Xác nhận lưu' }),
  ).toBeDisabled()
  await dialog.getByRole('button', { name: 'Đóng để tải lại' }).click()
  await page.getByRole('button', { name: 'Tải lại danh sách' }).click()
  await expect(page.locator('tbody tr')).toContainText('Learner')

  stage = 'lost mutation response requires reload and does not replay'
  let mutations = 0
  await page.route(api + `/api/admin/users/${ids[1]}/roles`, async (route) => {
    mutations++
    const committed = await route.fetch()
    assert.equal(committed.status(), 200)
    await route.abort('failed')
  })
  await page
    .locator('tbody tr')
    .getByRole('button', { name: /^Đổi vai trò:/ })
    .click()
  await dialog
    .getByRole('checkbox', {
      name: 'Moderator Biên soạn và xuất bản',
      exact: true,
    })
    .check()
  await dialog.getByRole('button', { name: 'Xác nhận lưu' }).click()
  await expect(dialog.getByRole('alert')).toContainText(
    'Chưa xác nhận được kết quả lưu',
  )
  await expect(
    dialog.getByRole('button', { name: 'Xác nhận lưu' }),
  ).toBeDisabled()
  assert.equal(mutations, 1)
  await page.unroute(api + `/api/admin/users/${ids[1]}/roles`)
  await dialog.getByRole('button', { name: 'Đóng để tải lại' }).click()
  await page.getByRole('button', { name: 'Tải lại danh sách' }).click()
  await expect(page.locator('tbody tr')).toContainText('Moderator')

  stage = 'last admin guard and explicit self role change'
  await find(page, 'Admin')
  await page
    .locator('tbody tr')
    .getByRole('button', { name: /^Đổi vai trò:/ })
    .click()
  await dialog
    .getByRole('checkbox', { name: 'Admin Quản trị viên', exact: true })
    .uncheck()
  await dialog
    .getByRole('checkbox', { name: 'Learner Học viên', exact: true })
    .check()
  await dialog.getByRole('button', { name: 'Xác nhận lưu' }).click()
  await expect(dialog.getByRole('alert')).toContainText('ít nhất một Admin')
  await dialog.getByRole('button', { name: 'Hủy', exact: true }).click()
  await find(page, 'Learner')
  await page
    .locator('tbody tr')
    .getByRole('button', { name: /^Đổi vai trò:/ })
    .click()
  await dialog
    .getByRole('checkbox', { name: 'Admin Quản trị viên', exact: true })
    .check()
  await dialog.getByRole('button', { name: 'Xác nhận lưu' }).click()
  await expect(dialog).toHaveCount(0)
  await find(page, 'Admin')
  await page
    .locator('tbody tr')
    .getByRole('button', { name: /^Đổi vai trò:/ })
    .click()
  await dialog
    .getByRole('checkbox', { name: 'Admin Quản trị viên', exact: true })
    .uncheck()
  await dialog
    .getByRole('checkbox', { name: 'Learner Học viên', exact: true })
    .check()
  await dialog.getByRole('button', { name: 'Xác nhận lưu' }).click()
  await expect(loginHeading(page)).toBeVisible()
  stage = 'persistent admin read 401 ends the session without a refresh loop'
  await login(page, 'Learner')
  let deniedReads = 0
  let refreshes = 0
  page.on('request', (request) => {
    if (request.url() === api + '/api/auth/refresh') refreshes++
  })
  await page.route(/\/api\/admin\/users(?:\?|$)/, async (route) => {
    deniedReads++
    await route.fulfill({
      status: 401,
      contentType: 'application/problem+json',
      body: '{"code":"auth.invalid_session"}',
    })
  })
  await page
    .getByRole('link', { name: 'Quản lý tài khoản', exact: true })
    .click()
  await expect(loginHeading(page)).toBeVisible()
  assert.ok(deniedReads >= 2 && deniedReads <= 4)
  assert.equal(refreshes, 1)
  assert.deepEqual(errors, [])
  console.log('Admin UI checks passed')
  await moderatorContext.close()
  await learnerContext.close()
  await adminContext.close()
} catch (error) {
  console.error(`Admin UI stage failed: ${stage}\n${error.stack}`)
  process.exitCode = 1
} finally {
  await browser.close()
}
