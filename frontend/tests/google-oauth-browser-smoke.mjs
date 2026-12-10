async function openAccountMenu(page) {
  const dropdown = page.locator('.account-dropdown')
  if (await dropdown.count() && !await dropdown.evaluate(el => el.open)) await dropdown.locator('summary').click()
}
import assert from 'node:assert/strict'
import { chromium } from '@playwright/test'

let input = ''
for await (const chunk of process.stdin) input += chunk
const { api, origin, email } = JSON.parse(input)
const browser = await chromium.launch({ channel: 'chrome', headless: true })
try {
  const context = await browser.newContext()
  await context.route(
    'https://accounts.google.com/o/oauth2/v2/auth?**',
    async (route) => {
      const url = new URL(route.request().url())
      const redirectUri = url.searchParams.get('redirect_uri')
      assert.equal(redirectUri, api + '/signin-google')
      assert.equal(url.searchParams.get('code_challenge_method'), 'S256')
      const code = Buffer.from(
        JSON.stringify({
          subject: email,
          email,
          name: 'Google browser learner',
          verified: true,
          challenge: url.searchParams.get('code_challenge'),
          redirectUri,
        }),
      ).toString('base64url')
      const callback = new URL(redirectUri)
      callback.searchParams.set('state', url.searchParams.get('state'))
      callback.searchParams.set('code', code)
      await route.fulfill({ status: 302, headers: { location: callback.href } })
    },
  )
  const page = await context.newPage()
  await page.goto(origin + '/__oauth-check')
  await page
    .getByRole('button', { name: 'Đăng nhập bằng Google', exact: true })
    .click()
  await page
    .getByRole('heading', { name: /Chào Google browser learner/ })
    .waitFor()
  assert.equal(page.url(), origin + '/learn')
  await openAccountMenu(page)
  await page.getByRole('link', { name: 'Tài khoản', exact: true }).click()
  await page
    .getByRole('heading', { name: 'Tài khoản của bạn', exact: true })
    .waitFor()
  assert.match(await page.locator('.profile-details').innerText(), /Learner/)
  const cookies = await context.cookies(api)
  const refresh = cookies.find(
    (cookie) => cookie.name === '__Host-kotoba-refresh',
  )
  assert.ok(
    refresh?.httpOnly && refresh.secure && refresh.sameSite === 'Strict',
  )
  assert.ok(!cookies.some((cookie) => cookie.name === '__Host-kotoba-external'))
  assert.equal(
    await page.evaluate(() =>
      document.cookie.includes('__Host-kotoba-refresh'),
    ),
    false,
  )
  assert.equal(await page.evaluate(() => sessionStorage.length), 0)
  assert.equal(
    await page.evaluate(
      () => JSON.parse(localStorage.getItem('kotoba.auth.state.v1')).kind,
    ),
    'active',
  )
  await page.reload()
  await page
    .getByRole('heading', { name: 'Tài khoản của bạn', exact: true })
    .waitFor()
  await openAccountMenu(page)
  await page.getByRole('button', { name: 'Đăng xuất', exact: true }).click()
  await page
    .getByRole('heading', { name: 'Chào bạn, lại gặp rồi!', exact: true })
    .waitFor()
  assert.ok(
    !(await context.cookies(api)).some(
      (cookie) => cookie.name === '__Host-kotoba-refresh',
    ),
  )
  await page.setViewportSize({ width: 375, height: 812 })
  assert.equal(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= window.innerWidth,
    ),
    true,
  )
  console.log(
    'Google OAuth browser smoke passed: protocol redirect, HTTPS, correlation, callback, refresh, reload, logout, mobile layout.',
  )
} finally {
  await browser.close()
}
