import { test, expect } from '@playwright/test'
import AxeBuilder from '@axe-core/playwright'
import { mockApi } from './mock-api'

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
