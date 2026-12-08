import assert from 'node:assert/strict'
import { chromium } from '@playwright/test'

// Invoked by BrowserSessionTests with credentials on stdin, never command-line arguments.
let input = ''
for await (const chunk of process.stdin) input += chunk
const { api, origin, email, password } = JSON.parse(input)
const browser = await chromium.launch({ channel: 'chrome', headless: true })
try {
  const context = await browser.newContext()
  const page = await context.newPage()
  await page.goto(origin + '/__oauth-check')
  const result = await page.evaluate(
    async ({ api, email, password }) => {
      const post = (endpoint, body) =>
        fetch(`${api}/api/auth/${endpoint}`, {
          method: 'POST',
          credentials: 'include',
          ...(body
            ? {
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify(body),
              }
            : {}),
        })
      const registered = await post('register', {
        email,
        password,
        displayName: 'Browser learner',
      })
      const login = await post('login', { email, password })
      const auth = await login.json()
      const me = await fetch(`${api}/api/auth/me`, {
        headers: { Authorization: `Bearer ${auth.accessToken}` },
      })
      return {
        registered: registered.status,
        login: login.status,
        me: me.status,
        cookieHeaderHidden: login.headers.get('set-cookie') === null,
        scriptCannotReadCookie: !document.cookie.includes(
          '__Host-kotoba-refresh',
        ),
        noRefreshInJson:
          Object.keys(auth).sort().join(',') === 'accessToken,expiresAt,user',
      }
    },
    { api, email, password },
  )
  assert.deepEqual(result, {
    registered: 201,
    login: 200,
    me: 200,
    cookieHeaderHidden: true,
    scriptCannotReadCookie: true,
    noRefreshInJson: true,
  })
  const before = (await context.cookies(api)).find(
    (cookie) => cookie.name === '__Host-kotoba-refresh',
  )
  assert.ok(before)
  assert.ok(
    before.httpOnly &&
      before.secure &&
      before.sameSite === 'Strict' &&
      before.path === '/',
  )
  // Reload loses all page memory, while the browser retains the HttpOnly cookie.
  await page.reload()
  const refreshed = await page.evaluate(async (api) => {
    const response = await fetch(`${api}/api/auth/refresh`, {
      method: 'POST',
      credentials: 'include',
    })
    const auth = await response.json()
    window.__smokeAccessToken = auth.accessToken
    return response.status
  }, api)
  assert.equal(refreshed, 200)
  const after = (await context.cookies(api)).find(
    (cookie) => cookie.name === '__Host-kotoba-refresh',
  )
  assert.ok(after && after.value !== before.value)
  // Chrome adjusts Expires against the HTTP Date header (second precision).
  // PostgreSQL assertions verify exact family expiry; allow browser clock adjustment here.
  assert.ok(Math.abs(after.expires - before.expires) < 2)
  const loggedOut = await page.evaluate(async (api) => {
    const logout = await fetch(`${api}/api/auth/logout`, {
      method: 'POST',
      credentials: 'include',
    })
    const me = await fetch(`${api}/api/auth/me`, {
      headers: { Authorization: `Bearer ${window.__smokeAccessToken}` },
    })
    const rejected = await fetch(`${api}/api/auth/refresh`, {
      method: 'POST',
      credentials: 'include',
    })
    delete window.__smokeAccessToken
    return { logout: logout.status, me: me.status, rejected: rejected.status }
  }, api)
  assert.deepEqual(loggedOut, { logout: 204, me: 401, rejected: 401 })
  assert.equal(
    (await context.cookies(api)).some(
      (cookie) => cookie.name === '__Host-kotoba-refresh',
    ),
    false,
  )
  assert.equal(
    await page.evaluate(() => localStorage.length + sessionStorage.length),
    0,
  )
  console.log(
    'Browser HTTPS cookie smoke passed: login, reload/refresh, HttpOnly, CORS, logout, revocation.',
  )
} finally {
  await browser.close()
}
