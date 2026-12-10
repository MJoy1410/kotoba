import { test, expect } from '@playwright/test'
import AxeBuilder from '@axe-core/playwright'
import { mockApi, testUser } from './mock-api'

async function accessible(page: Parameters<typeof mockApi>[0]) {
  const result = await new AxeBuilder({ page })
    .withTags(['wcag2a', 'wcag2aa', 'wcag21aa', 'wcag22aa'])
    .analyze()
  expect(
    result.violations.map((violation) => ({
      id: violation.id,
      targets: violation.nodes.map((node) => node.target),
    })),
  ).toEqual([])
}
async function noOverflow(page: Parameters<typeof mockApi>[0]) {
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  ).toBe(true)
}
for (const width of [320, 375, 768, 1440]) {
  test(`login preserves the approved Shiba scene and accessible forms at ${width}px`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 900 })
    await mockApi(page)
    await page.goto('/login')
    await expect(
      page.getByRole('heading', { name: 'Chào bạn, lại gặp rồi!' }),
    ).toBeVisible()
    await page
      .locator('.study-shiba')
      .evaluate((image: HTMLImageElement) => image.decode())
    await page.evaluate(() => document.fonts.ready)
    await noOverflow(page)
    await expect(
      page.getByRole('button', {
        name: 'Hiệu ứng đã tắt theo cài đặt giảm chuyển động',
      }),
    ).toBeDisabled()
    await accessible(page)
    await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click()
    await expect(page.getByRole('alert')).toBeFocused()
    await expect(page.locator('input[aria-invalid="true"]')).toHaveCount(2)
    await page.getByRole('alert').getByRole('link').first().click()
    await expect(page.getByLabel('Email', { exact: true })).toBeFocused()
    await accessible(page)
  })
}

test('register fields preserve values on reveal and validation, and prevent duplicate submission while busy', async ({
  page,
}) => {
  await page.setViewportSize({ width: 375, height: 900 })
  const api = await mockApi(page)
  let release = () => {}
  const pending = new Promise<void>((resolve) => {
    release = resolve
  })
  let submissions = 0
  await page.route(
    'https://localhost:7041/api/auth/register',
    async (route) => {
      submissions++
      await pending
      await route.fulfill({ status: 201, json: testUser('Learner') })
    },
  )
  await page.goto('/register')
  const password = page.getByLabel('Mật khẩu', { exact: true })
  const email = page.getByLabel('Email', { exact: true })
  await expect(password).toHaveAttribute('autocomplete', 'new-password')
  await page.getByLabel('Tên hiển thị').fill('Bạn học Shiba')
  await email.fill('invalid')
  await password.fill('a memorable test phrase')
  await page.getByRole('button', { name: 'Hiện mật khẩu', exact: true }).click()
  await expect(password).toHaveAttribute('type', 'text')
  await expect(password).toHaveValue('a memorable test phrase')
  await expect(
    page.getByRole('button', { name: 'Ẩn mật khẩu', exact: true }),
  ).toHaveAttribute('aria-pressed', 'true')
  expect(api.calls.some((call) => call.includes('/register'))).toBe(false)
  await page.getByRole('button', { name: 'Tạo tài khoản', exact: true }).click()
  await expect(page.getByRole('alert')).toBeFocused()
  await expect(email).toHaveAttribute('aria-describedby', 'email-error')
  await expect(password).toHaveValue('a memorable test phrase')
  await noOverflow(page)
  await accessible(page)
  await email.fill('shiba@example.test')
  await page.getByRole('button', { name: 'Ẩn mật khẩu', exact: true }).click()
  await expect(password).toHaveAttribute('type', 'password')
  await page.getByRole('button', { name: 'Tạo tài khoản', exact: true }).click()
  try {
    const submit = page.getByRole('button', {
      name: 'Đang tạo tài khoản…',
      exact: true,
    })
    await expect(submit).toHaveAttribute('aria-busy', 'true')
    await expect(submit).toBeDisabled()
    await expect(
      page.getByRole('button', { name: 'Tiếp tục với Google' }),
    ).toBeDisabled()
    await expect(password).toBeDisabled()
    await expect(
      page.getByRole('button', { name: 'Hiện mật khẩu', exact: true }),
    ).toBeDisabled()
    expect(submissions).toBe(1)
  } finally {
    release()
  }
  await expect(page).toHaveURL(/\/login\?returnTo=/)
  await expect(page.getByRole('status')).toContainText('Tài khoản đã được tạo')
  await expect(page.getByLabel('Mật khẩu', { exact: true })).toHaveAttribute(
    'autocomplete',
    'current-password',
  )
})

test('ink dust follows typing and editing in the middle of an email', async ({
  page,
}) => {
  await page.emulateMedia({ reducedMotion: 'no-preference' })
  await page.addInitScript(() => {
    const original = CanvasRenderingContext2D.prototype.translate
    const state = window as Window & { dustPoints: number[] }
    state.dustPoints = []
    CanvasRenderingContext2D.prototype.translate = function (x, y) {
      if (this.canvas.classList.contains('sakura-fx')) state.dustPoints.push(x)
      original.call(this, x, y)
    }
  })
  await mockApi(page)
  await page.goto('/login')
  const email = page.getByLabel('Email', { exact: true })
  await email.focus()
  // Wait for the focus spring to settle before comparing screen coordinates.
  await expect
    .poll(() =>
      email
        .locator('..')
        .evaluate((el) =>
          Math.abs(
            new DOMMatrixReadOnly(getComputedStyle(el).transform).a - 1.015,
          ),
        ),
    )
    .toBeLessThan(0.0001)
  const left = (await email.boundingBox())!.x
  const points = () =>
    page.evaluate(
      () => (window as Window & { dustPoints: number[] }).dustPoints,
    )
  const reset = () =>
    page.evaluate(() => {
      ;(window as Window & { dustPoints: number[] }).dustPoints = []
    })
  await email.pressSequentially('abc')
  await expect
    .poll(async () => (await points()).length)
    .toBeGreaterThanOrEqual(9)
  expect(Math.max(...(await points()))).toBeLessThan(left + 110)
  await email.pressSequentially('defghijklmnop')
  await expect
    .poll(async () => Math.max(...(await points())))
    .toBeGreaterThan(left + 150)
  // Wait for old particles to expire, so these points belong to the middle edit.
  await expect
    .poll(() =>
      page.locator('.sakura-fx').evaluate((canvas: HTMLCanvasElement) =>
        canvas
          .getContext('2d')!
          .getImageData(0, 0, canvas.width, canvas.height)
          .data.some((v, i) => i % 4 === 3 && v > 0),
      ),
    )
    .toBe(false)
  await email.press('Home')
  await email.press('ArrowRight')
  await email.press('ArrowRight')
  await reset()
  await email.pressSequentially('Z')
  await expect(email).toHaveValue('abZcdefghijklmnop')
  await expect.poll(async () => (await points()).length).toBeGreaterThan(0)
  expect(Math.max(...(await points()))).toBeLessThan(left + 110)
  await page.emulateMedia({ reducedMotion: 'reduce' })
})

for (const reduced of [false, true]) {
  test(`Sakura input and button motion respects reduced-motion=${reduced}`, async ({
    page,
  }) => {
    await page.emulateMedia({
      reducedMotion: reduced ? 'reduce' : 'no-preference',
    })
    await mockApi(page)
    await page.goto('/login')
    const email = page.getByLabel('Email', { exact: true })
    const control = email.locator('..')
    const scale = () =>
      control.evaluate(
        (el) => new DOMMatrixReadOnly(getComputedStyle(el).transform).a,
      )
    await email.focus()
    if (reduced) await expect.poll(scale).toBe(1)
    else await expect.poll(scale).toBeGreaterThan(1.005)
    await email.pressSequentially('shiba')
    const canvas = page.locator('.sakura-fx')
    const painted = () =>
      canvas.evaluate((el: HTMLCanvasElement) => {
        const pixels = el
          .getContext('2d')!
          .getImageData(0, 0, el.width, el.height).data
        return pixels.some((alpha, i) => i % 4 === 3 && alpha > 0)
      })
    if (reduced) expect(await painted()).toBe(false)
    else await expect.poll(painted).toBe(true)
    await email.clear()
    const submit = page.getByRole('button', { name: 'Đăng nhập', exact: true })
    await submit.scrollIntoViewIfNeeded()
    const box = (await submit.boundingBox())!
    await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2)
    await page.mouse.down()
    const pressScale = () =>
      submit.evaluate(
        (el) => new DOMMatrixReadOnly(getComputedStyle(el).transform).a,
      )
    if (reduced) await expect.poll(pressScale).toBe(1)
    else await expect.poll(pressScale).toBeGreaterThan(1.02)
    await page.mouse.up()
    await expect(page.getByRole('alert')).toBeFocused()
    await expect(page.locator('input[aria-invalid="true"]')).toHaveCount(2)
    await noOverflow(page)
    if (reduced) {
      expect(await painted()).toBe(false)
      await expect.poll(scale).toBe(1)
    } else {
      await expect.poll(painted).toBe(true)
      await page.screenshot({
        path: '../output/kot09-ui/sakura-motion.png',
        fullPage: true,
      })
      await page.emulateMedia({ reducedMotion: 'reduce' })
      await expect.poll(painted).toBe(false)
      await expect.poll(scale).toBe(1)
    }
  })
}

for (const role of ['Learner', 'Moderator'] as const) {
  test(`${role} navigation works with keyboard on mobile and denies account administration`, async ({
    page,
  }) => {
    await page.setViewportSize({ width: 320, height: 812 })
    await mockApi(page, { role })
    await page.goto('/learn')
    await expect(
      page.getByRole('heading', { name: 'Bài học đang được chuẩn bị' }),
    ).toBeVisible()
    const toggle = page.getByRole('button', { name: 'Mở menu', exact: true })
    await toggle.focus()
    await page.keyboard.press('Enter')
    await expect(
      page.getByRole('button', { name: 'Đóng menu' }),
    ).toHaveAttribute('aria-expanded', 'true')
    await page.keyboard.press('Escape')
    await expect(toggle).toBeFocused()
    await expect(toggle).toHaveAttribute('aria-expanded', 'false')
    await toggle.click()
    await expect(
      page.getByRole('link', { name: 'Quản lý tài khoản', exact: true }),
    ).toHaveCount(0)
    await page.locator('.account-dropdown > summary').click()
    await page.getByRole('link', { name: 'Tài khoản', exact: true }).click()
    await expect(
      page.getByRole('heading', { name: 'Tài khoản của bạn', exact: true }),
    ).toBeVisible()
    await expect(page.locator('main')).toBeFocused()
    await noOverflow(page)
    await accessible(page)
    await page.goto('/admin/users')
    await expect(
      page.getByRole('heading', {
        name: 'Bạn không có quyền quản lý tài khoản',
      }),
    ).toBeVisible()
    await noOverflow(page)
    await accessible(page)
    await page.getByRole('button', { name: 'Mở menu', exact: true }).click()
    await page.locator('.account-dropdown > summary').click()
    await page.getByRole('button', { name: 'Đăng xuất', exact: true }).click()
    await expect(
      page.getByRole('heading', { name: 'Chào bạn, lại gặp rồi!' }),
    ).toBeVisible()
  })
}

test('Admin layout keeps horizontal table scrolling inside its region and traps dialog focus', async ({
  page,
}) => {
  await mockApi(page, { role: 'Admin' })
  await page.goto('/admin/users')
  await expect(page.getByRole('table')).toBeVisible()
  await expect(
    page.getByRole('navigation', { name: 'Điều hướng quản trị' }),
  ).toBeVisible()
  await accessible(page)
  for (const width of [320, 375, 768, 1440]) {
    await page.setViewportSize({ width, height: 900 })
    await noOverflow(page)
  }
  await page.setViewportSize({ width: 375, height: 812 })
  const scroll = page.getByRole('region', {
    name: 'Danh sách tài khoản, có thể cuộn ngang',
  })
  await scroll.focus()
  await scroll.press('ArrowRight')
  await expect
    .poll(() => scroll.evaluate((el) => el.scrollLeft))
    .toBeGreaterThan(0)
  await page.getByRole('button', { name: /^Đổi vai trò:/ }).click()
  const dialog = page.getByRole('dialog')
  await expect(dialog).toBeVisible()
  for (let step = 0; step < 8; step++) {
    await page.keyboard.press('Tab')
    expect(
      await dialog.evaluate((el) => el.contains(document.activeElement)),
    ).toBe(true)
  }
  await accessible(page)
  await page.keyboard.press('Escape')
  await expect(dialog).toHaveCount(0)
  await expect(
    page.getByRole('button', { name: /^Đổi vai trò:/ }),
  ).toBeFocused()
})

for (const state of ['empty', 'error', 'loading'] as const) {
  test(`Admin ${state} state has readable feedback and no mock account row`, async ({
    page,
  }) => {
    const api = await mockApi(page, { role: 'Admin', list: state })
    await page.goto('/admin/users')
    if (state === 'empty')
      await expect(
        page.getByRole('heading', { name: 'Chưa tìm thấy tài khoản' }),
      ).toBeVisible()
    if (state === 'error') await expect(page.getByRole('alert')).toBeVisible()
    if (state === 'loading')
      await expect(
        page.getByRole('status').filter({ hasText: 'Đang tải tài khoản' }),
      ).toBeVisible()
    await expect(page.locator('tbody tr')).toHaveCount(0)
    await accessible(page)
    api.finishLoading()
  })
}

test('unknown route has a main landmark and a real navigation link', async ({
  page,
}) => {
  await mockApi(page)
  await page.goto('/missing-page')
  await expect(
    page.getByRole('heading', { name: 'Chưa tìm thấy trang này' }),
  ).toBeVisible()
  await page.getByRole('link', { name: 'Về Kotoba' }).click()
  await expect(page).toHaveURL(/\/login$/)
  await accessible(page)
})
