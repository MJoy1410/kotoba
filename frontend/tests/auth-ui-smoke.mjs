async function openAccountMenu(page) {
  const dropdown = page.locator('.account-dropdown')
  if (await dropdown.count() && !await dropdown.evaluate(el => el.open)) await dropdown.locator('summary').click()
}
import assert from 'node:assert/strict'
import { mkdir } from 'node:fs/promises'
import path from 'node:path'
import { chromium, expect } from '@playwright/test'

let input = ''
for await (const chunk of process.stdin) input += chunk
const { api, origin, email, googleEmail, password, artifacts } =
  JSON.parse(input)
const markerKey = 'kotoba.auth.state.v1'
const browser = await chromium.launch({ channel: 'chrome', headless: true })
await mkdir(artifacts, { recursive: true })
const errors = []
const attach = (page) =>
  page.on('pageerror', (error) => errors.push(error.message))
const loginHeading = (page) =>
  page.getByRole('heading', { name: 'Chào bạn, lại gặp rồi!', exact: true })
const accountHeading = (page) =>
  page.getByRole('heading', { name: 'Tài khoản của bạn', exact: true })
const memberHeading = (page) =>
  page.getByRole('heading', { name: /Hôm nay học gì?/ })
const refreshPattern = '**/api/auth/refresh'
const mePattern = '**/api/auth/me'

async function login(page) {
  await expect(loginHeading(page)).toBeVisible()
  await page.getByLabel('Email', { exact: true }).fill(email)
  await page.getByLabel('Mật khẩu', { exact: true }).fill(password)
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click()
  await expect(page.locator('main h1')).toContainText(
    /Hôm nay học gì?|Tài khoản của bạn/,
  )
}

async function noSecrets(page) {
  const values = await page.evaluate(() => ({
    local: { ...localStorage },
    session: { ...sessionStorage },
    cookies: document.cookie,
  }))
  assert.deepEqual(Object.keys(values.local), [markerKey])
  assert.deepEqual(Object.keys(values.session), [])
  const marker = JSON.parse(values.local[markerKey])
  assert.deepEqual(Object.keys(marker).sort(), [
    'at',
    'kind',
    'returnTo',
    'revision',
  ])
  const text = JSON.stringify(values)
  assert.ok(
    !text.includes(password) &&
      !text.includes(email) &&
      !text.includes('accessToken') &&
      !text.includes('__Host-kotoba-refresh'),
  )
  assert.ok(!/eyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\./.test(text))
  assert.ok(
    !page.url().includes('accessToken') && !page.url().includes('refresh'),
  )
}

let stage = 'initial route guard'
try {
  const context = await browser.newContext({
    viewport: { width: 1440, height: 1000 },
    reducedMotion: 'reduce',
  })
  const page = await context.newPage()
  attach(page)
  let coldRefreshes = 0
  context.on('request', (request) => {
    if (request.url() === api + '/api/auth/refresh') coldRefreshes++
  })
  // Install before navigation so timers created by React use the controlled clock.
  await page.clock.install({ time: new Date(2026, 11, 9, 4, 59, 50) })
  await page.goto(origin + '/learn')
  await expect(loginHeading(page)).toBeVisible()
  assert.equal(new URL(page.url()).pathname, '/login')
  assert.equal(new URL(page.url()).searchParams.get('returnTo'), '/learn')
  assert.equal(
    coldRefreshes,
    1,
    'StrictMode must not duplicate the initial refresh.',
  )
  stage = 'Japanese greetings and accessible study ambience'
  const greetings = [
    [4, 59, 'night', '夜更かししすぎないでね'],
    [5, 0, 'morning', 'おはようございます'],
    [10, 59, 'morning', 'おはようございます'],
    [11, 0, 'noon', 'こんにちは'],
    [13, 59, 'noon', 'こんにちは'],
    [14, 0, 'afternoon', 'こんにちは'],
    [17, 59, 'afternoon', 'こんにちは'],
    [18, 0, 'evening', 'こんばんは'],
    [21, 59, 'evening', 'こんばんは'],
    [22, 0, 'night', '夜更かししすぎないでね'],
  ]
  for (const [hour, minute, period, text] of greetings) {
    await page.clock.setSystemTime(new Date(2026, 11, 9, hour, minute))
    await page.evaluate(() => window.dispatchEvent(new Event('focus')))
    await expect(page.locator('.time-greeting')).toHaveAttribute(
      'data-period',
      period,
    )
    await expect(page.locator('.time-greeting span')).toHaveText(text)
  }
  await page.clock.setSystemTime(new Date(2026, 11, 9, 10, 59, 50))
  await page.evaluate(() => window.dispatchEvent(new Event('focus')))
  await page.clock.runFor(31_000)
  await expect(page.locator('.time-greeting')).toHaveAttribute(
    'data-period',
    'noon',
  )
  await expect(
    page.getByRole('button', {
      name: 'Hiệu ứng đã tắt theo cài đặt giảm chuyển động',
    }),
  ).toBeDisabled()
  assert.equal(
    await page
      .locator('.bell-swing')
      .evaluate((el) => getComputedStyle(el).animationName),
    'none',
  )
  await page.emulateMedia({ reducedMotion: 'no-preference' })
  await page
    .getByRole('button', { name: 'Tắt hiệu ứng gió', exact: true })
    .click()
  assert.equal(
    await page
      .locator('.bell-swing')
      .evaluate((el) => getComputedStyle(el).animationPlayState),
    'paused',
  )
  await page
    .getByRole('button', { name: 'Bật hiệu ứng gió', exact: true })
    .click()
  assert.equal(
    await page
      .locator('.bell-swing')
      .evaluate((el) => getComputedStyle(el).animationPlayState),
    'running',
  )
  await page.emulateMedia({ reducedMotion: 'reduce' })
  await page.clock.setSystemTime(new Date())
  await page.evaluate(() => window.dispatchEvent(new Event('focus')))
  await page.clock.resume()
  await expect(page.locator('.study-shiba')).toBeVisible()
  await page.locator('.study-shiba').evaluate((image) => image.decode())
  await page.evaluate(() => document.fonts.ready)
  await page.screenshot({
    path: path.join(artifacts, 'login-desktop.png'),
    fullPage: true,
  })
  for (const width of [375, 768, 1024, 1440]) {
    await page.setViewportSize({ width, height: 900 })
    assert.equal(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
      true,
      `Overflow at ${width}px`,
    )
  }
  await page.setViewportSize({ width: 375, height: 812 })
  await page.screenshot({
    path: path.join(artifacts, 'login-mobile.png'),
    fullPage: true,
  })
  await page.setViewportSize({ width: 1440, height: 1000 })

  stage = 'registration validation and success'
  await page.getByRole('link', { name: 'Tạo tài khoản', exact: true }).click()
  await page.getByRole('button', { name: 'Tạo tài khoản', exact: true }).click()
  await expect(page.getByRole('alert')).toBeFocused()
  assert.equal(await page.locator('input[aria-invalid="true"]').count(), 3)
  await page.getByLabel('Tên hiển thị', { exact: true }).fill('Bạn học Kotoba')
  await page.getByLabel('Email', { exact: true }).fill(email)
  await page.getByLabel('Mật khẩu', { exact: true }).fill('short')
  await page.getByRole('button', { name: 'Tạo tài khoản', exact: true }).click()
  await expect(page.locator('#password-error')).toHaveText(
    'Mật khẩu cần từ 15 đến 128 ký tự.',
  )
  await page.getByLabel('Mật khẩu', { exact: true }).fill(password)
  await page.getByRole('button', { name: 'Hiện mật khẩu', exact: true }).click()
  await expect(page.locator('#password')).toHaveAttribute('type', 'text')
  await page.getByRole('button', { name: 'Ẩn mật khẩu', exact: true }).click()
  await expect(page.locator('#password')).toHaveAttribute('type', 'password')
  await page.screenshot({
    path: path.join(artifacts, 'register-desktop.png'),
    fullPage: true,
  })
  await page.getByRole('button', { name: 'Tạo tài khoản', exact: true }).click()
  await expect(loginHeading(page)).toBeVisible()
  await expect(page.getByRole('status')).toContainText('Tài khoản đã được tạo')
  await page.getByRole('link', { name: 'Tạo tài khoản', exact: true }).click()
  await page.getByLabel('Tên hiển thị', { exact: true }).fill('Duplicate')
  await page.getByLabel('Email', { exact: true }).fill(email)
  await page.getByLabel('Mật khẩu', { exact: true }).fill(password)
  await page.getByRole('button', { name: 'Tạo tài khoản', exact: true }).click()
  await expect(page.locator('#email-error')).toContainText('đã được sử dụng')
  await expect(page.getByLabel('Tên hiển thị')).toHaveValue('Duplicate')
  await page.getByRole('link', { name: 'Đăng nhập', exact: true }).click()

  stage = 'login and route return'
  await page.getByLabel('Email', { exact: true }).fill(email)
  await page.getByLabel('Mật khẩu', { exact: true }).fill('wrong password')
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click()
  await expect(page.getByRole('alert')).toContainText('không đúng')
  await expect(page.getByLabel('Email')).toHaveValue(email)
  await login(page)
  await page.screenshot({
    path: path.join(artifacts, 'learning-empty.png'),
    fullPage: true,
  })
  await openAccountMenu(page)
  await page.getByRole('link', { name: 'Tài khoản', exact: true }).click()
  await expect(accountHeading(page)).toBeVisible()
  await expect(page.locator('.profile-details')).toContainText('Learner')
  await noSecrets(page)

  const redirectPage = await context.newPage()
  attach(redirectPage)
  await redirectPage.goto(origin + '/login?returnTo=https://evil.test/steal')
  await expect(memberHeading(redirectPage)).toBeVisible()
  assert.equal(redirectPage.url(), origin + '/learn')
  await redirectPage.close()

  stage = 'simultaneous tab refresh and reload'
  let active = 0
  let maxActive = 0
  let refreshCount = 0
  const tracked = new Set()
  const refreshStatuses = []
  const finish = (request) => {
    if (tracked.delete(request)) active--
  }
  context.on('requestfinished', finish)
  context.on('requestfailed', finish)
  context.on('response', (response) => {
    if (response.url() === api + '/api/auth/refresh')
      refreshStatuses.push(response.status())
  })
  await context.route(refreshPattern, async (route) => {
    refreshCount++
    active++
    tracked.add(route.request())
    maxActive = Math.max(maxActive, active)
    await new Promise((resolve) => setTimeout(resolve, 100))
    await route.continue()
  })
  const second = await context.newPage()
  attach(second)
  const third = await context.newPage()
  attach(third)
  await Promise.all([
    second.goto(origin + '/account'),
    third.goto(origin + '/learn'),
  ])
  await expect(accountHeading(second)).toBeVisible()
  await expect(memberHeading(third)).toBeVisible()
  await Promise.all([page.reload(), second.reload(), third.reload()])
  await expect(accountHeading(page)).toBeVisible()
  await expect(accountHeading(second)).toBeVisible()
  await expect(memberHeading(third)).toBeVisible()
  assert.equal(maxActive, 1)
  assert.ok(
    refreshStatuses.length >= 5 &&
      refreshStatuses.every((status) => status === 200),
  )

  stage = 'parallel 401 produces one refresh'
  let meHits = 0
  await page.route(mePattern, async (route) => {
    if (++meHits <= 5) await route.fulfill({ status: 401 })
    else await route.continue()
  })
  const beforeParallel = refreshCount
  await page.evaluate(async () => {
    const { authSession } = await import('/src/features/auth/auth-session.ts')
    await Promise.all(Array.from({ length: 5 }, () => authSession.checkUser()))
  })
  assert.equal(refreshCount - beforeParallel, 1)
  await page.unroute(mePattern)

  stage = '403 does not refresh or clear the session'
  const before403 = refreshCount
  await page.route(mePattern, (route) => route.fulfill({ status: 403 }))
  await page
    .getByRole('button', { name: 'Kiểm tra phiên', exact: true })
    .click()
  await expect(page.getByRole('alert')).toBeVisible()
  await expect(accountHeading(page)).toBeVisible()
  assert.equal(refreshCount, before403)
  await page.unroute(mePattern)

  stage = 'persistent 401 stops after one refresh and clears all tabs'
  await page.route(mePattern, (route) => route.fulfill({ status: 401 }))
  const beforePersistent = refreshCount
  await page
    .getByRole('button', { name: 'Kiểm tra phiên', exact: true })
    .click()
  await expect(loginHeading(page)).toBeVisible()
  await expect(loginHeading(second)).toBeVisible()
  await expect(loginHeading(third)).toBeVisible()
  assert.equal(refreshCount - beforePersistent, 1)
  await page.unroute(mePattern)

  stage = 'login propagates to other tabs'
  await login(page)
  await expect(accountHeading(second)).toBeVisible()
  await expect(memberHeading(third)).toBeVisible()
  await openAccountMenu(page)
  await page.getByRole('link', { name: 'Tài khoản', exact: true }).click()
  await expect(accountHeading(page)).toBeVisible()

  stage = 'refresh and logout race'
  let resolveStarted
  const started = new Promise((resolve) => {
    resolveStarted = resolve
  })
  await context.unroute(refreshPattern)
  await context.route(refreshPattern, async (route) => {
    resolveStarted()
    await new Promise((resolve) => setTimeout(resolve, 400))
    await route.continue()
  })
  let once = false
  await page.route(mePattern, async (route) => {
    if (!once) {
      once = true
      await route.fulfill({ status: 401 })
    } else await route.continue()
  })
  await page
    .getByRole('button', { name: 'Kiểm tra phiên', exact: true })
    .click()
  await started
  await openAccountMenu(second)
  await second.getByRole('button', { name: 'Đăng xuất', exact: true }).click()
  await expect(loginHeading(page)).toBeVisible()
  await expect(loginHeading(second)).toBeVisible()
  await expect(loginHeading(third)).toBeVisible()
  await noSecrets(page)
  await page.goBack()
  await expect(loginHeading(page)).toBeVisible()
  await context.close()

  stage = 'lost refresh response survives reload without replay'
  const lost = await browser.newContext()
  const lostPage = await lost.newPage()
  attach(lostPage)
  await lostPage.goto(origin + '/login')
  await login(lostPage)
  let lostCount = 0
  let lostTransportFailed = false
  await lost.route(refreshPattern, async (route) => {
    lostCount++
    try {
      await route.fetch()
    } catch {
      lostTransportFailed = true
    }
    await route.abort('failed')
  })
  await lostPage.reload()
  await expect(
    lostPage.getByRole('heading', {
      name: 'Cần kiểm tra lại phiên',
      exact: true,
    }),
  ).toBeVisible()
  await lostPage.reload()
  await expect(
    lostPage.getByRole('heading', {
      name: 'Cần kiểm tra lại phiên',
      exact: true,
    }),
  ).toBeVisible()
  assert.equal(lostCount, 1)
  assert.equal(
    lostTransportFailed,
    false,
    'The test must reach the real refresh endpoint before dropping its response.',
  )
  await noSecrets(lostPage)
  await lost.unroute(refreshPattern)
  await lostPage
    .getByRole('link', { name: 'Đăng nhập lại', exact: true })
    .click()
  await login(lostPage)
  await openAccountMenu(lostPage)
  await lostPage.getByRole('button', { name: 'Đăng xuất', exact: true }).click()
  await expect(loginHeading(lostPage)).toBeVisible()
  await lost.close()

  stage = 'unsupported browser fails before cookie requests'
  const unsupported = await browser.newContext()
  await unsupported.addInitScript(() => {
    Object.defineProperty(navigator, 'locks', { value: undefined })
  })
  const unsupportedPage = await unsupported.newPage()
  attach(unsupportedPage)
  let unsupportedRequests = 0
  unsupported.on('request', (request) => {
    if (request.url().startsWith(api + '/api/auth/')) unsupportedRequests++
  })
  await unsupportedPage.goto(origin + '/learn')
  await expect(
    unsupportedPage.getByRole('heading', {
      name: 'Cần kiểm tra lại phiên',
      exact: true,
    }),
  ).toBeVisible()
  assert.equal(unsupportedRequests, 0)
  await unsupported.close()

  stage =
    'pending Google blocks refresh and cannot bypass uncertain-session recovery'
  const pending = await browser.newContext()
  await pending.route(
    'https://accounts.google.com/o/oauth2/v2/auth?**',
    (route) =>
      route.fulfill({
        contentType: 'text/html',
        body: '<h1>Waiting test provider</h1>',
      }),
  )
  const pendingPage = await pending.newPage()
  attach(pendingPage)
  await pendingPage.goto(origin + '/login')
  await expect(loginHeading(pendingPage)).toBeVisible()
  let pendingRefreshes = 0
  pending.on('request', (request) => {
    if (request.url() === api + '/api/auth/refresh') pendingRefreshes++
  })
  await pendingPage
    .getByRole('button', { name: 'Tiếp tục với Google', exact: true })
    .click()
  await expect(
    pendingPage.getByRole('heading', {
      name: 'Waiting test provider',
      exact: true,
    }),
  ).toBeVisible()
  await pendingPage.goBack()
  await expect(
    pendingPage.getByRole('heading', {
      name: 'Hoàn tất đăng nhập Google',
      exact: true,
    }),
  ).toBeVisible()
  // Exercise the persisted pageshow handler even when the test browser disables native BFCache.
  await pendingPage.evaluate(() =>
    window.dispatchEvent(
      new PageTransitionEvent('pageshow', { persisted: true }),
    ),
  )
  await expect(
    pendingPage.getByRole('heading', {
      name: 'Hoàn tất đăng nhập Google',
      exact: true,
    }),
  ).toBeVisible()
  assert.equal(pendingRefreshes, 0)
  const pendingPeer = await pending.newPage()
  attach(pendingPeer)
  await pendingPeer.goto(origin + '/learn')
  await expect(
    pendingPeer.getByRole('heading', {
      name: 'Hoàn tất đăng nhập Google',
      exact: true,
    }),
  ).toBeVisible()
  await pendingPeer
    .getByRole('button', { name: 'Kiểm tra lại phiên', exact: true })
    .click()
  await expect(pendingPeer.getByRole('alert')).toContainText('5 phút')
  assert.equal(pendingRefreshes, 0)
  const recoveredKind = await pendingPeer.evaluate(async () => {
    const key = 'kotoba.auth.state.v1'
    const marker = JSON.parse(localStorage.getItem(key))
    localStorage.setItem(
      key,
      JSON.stringify({
        ...marker,
        revision: crypto.randomUUID(),
        kind: 'uncertain',
      }),
    )
    const { authSession } = await import('/src/features/auth/auth-session.ts')
    await authSession.cancelPendingGoogle().catch(() => {})
    return JSON.parse(localStorage.getItem(key)).kind
  })
  assert.equal(recoveredKind, 'uncertain')
  await pendingPeer.goto(origin + '/auth/callback?status=signed_in')
  await expect(
    pendingPeer.getByRole('heading', {
      name: 'Cần kiểm tra lại phiên',
      exact: true,
    }),
  ).toBeVisible()
  assert.equal(
    pendingRefreshes,
    0,
    'A forged callback status must not retry an uncertain refresh cookie.',
  )
  await pending.close()

  stage = 'Google failure, sign-in, collision and explicit link'
  const google = await browser.newContext()
  const googlePage = await google.newPage()
  attach(googlePage)
  let identity = {
    subject: googleEmail,
    email: googleEmail,
    name: 'Bạn học Google',
    verified: true,
  }
  await google.route(
    'https://accounts.google.com/o/oauth2/v2/auth?**',
    async (route) => {
      const url = new URL(route.request().url())
      const callback = new URL(url.searchParams.get('redirect_uri'))
      const fixture = {
        ...identity,
        challenge: url.searchParams.get('code_challenge'),
        redirectUri: callback.href,
      }
      callback.searchParams.set(
        'code',
        Buffer.from(JSON.stringify(fixture)).toString('base64url'),
      )
      callback.searchParams.set('state', url.searchParams.get('state'))
      await route.fulfill({ status: 302, headers: { location: callback.href } })
    },
  )
  await googlePage.goto(origin + '/auth/callback?status=oauth_failed')
  await expect(googlePage.getByRole('status')).toContainText(
    'Chưa hoàn tất xác thực Google',
  )
  assert.equal(new URL(googlePage.url()).search, '')
  await googlePage
    .getByRole('button', { name: 'Tiếp tục với Google', exact: true })
    .click()
  await expect(memberHeading(googlePage)).toBeVisible()
  await openAccountMenu(googlePage)
  await googlePage.getByRole('link', { name: 'Tài khoản', exact: true }).click()
  await expect(googlePage.locator('.profile-details')).toContainText(
    'Bạn học Google',
  )
  await expect(googlePage.locator('.profile-details')).toContainText('Learner')
  await noSecrets(googlePage)
  await openAccountMenu(googlePage)
  await googlePage
    .getByRole('button', { name: 'Đăng xuất', exact: true })
    .click()
  await expect(loginHeading(googlePage)).toBeVisible()
  identity = {
    subject: 'collision-' + email,
    email,
    name: 'Không tự gộp',
    verified: true,
  }
  await googlePage
    .getByRole('button', { name: 'Tiếp tục với Google', exact: true })
    .click()
  await expect(googlePage.getByRole('status')).toContainText(
    'đã có tài khoản Kotoba',
  )
  await login(googlePage)
  await openAccountMenu(googlePage)
  await googlePage.getByRole('link', { name: 'Tài khoản', exact: true }).click()
  await googlePage
    .getByLabel('Xác nhận mật khẩu Kotoba', { exact: true })
    .fill(password)
  await googlePage
    .getByRole('button', { name: 'Liên kết với Google', exact: true })
    .click()
  await expect(accountHeading(googlePage)).toBeVisible()
  await expect(googlePage.getByRole('status')).toContainText(
    'Đã liên kết Google',
  )
  await expect(googlePage.locator('.profile-details')).toContainText(
    'Bạn học Kotoba',
  )
  await noSecrets(googlePage)
  await googlePage.screenshot({
    path: path.join(artifacts, 'account-desktop.png'),
    fullPage: true,
  })
  await openAccountMenu(googlePage)
  await googlePage
    .getByRole('button', { name: 'Đăng xuất', exact: true })
    .click()
  await expect(loginHeading(googlePage)).toBeVisible()
  await google.close()

  assert.deepEqual(errors, [])
  console.log(
    'Auth UI browser checks passed: register, validation, login, route guard, Google/link, reload, cross-tab serialization/invalidation, bounded 401, 403, lost response, unsupported browser, responsive UI, no persisted credentials.',
  )
} catch (error) {
  console.error(`Auth UI stage failed: ${stage}`)
  console.error(
    String(error.stack ?? error).replace(
      /^.*(?:cookie:|authorization:).*$/gim,
      '[credential header redacted]',
    ),
  )
  process.exitCode = 1
} finally {
  await browser.close()
}
