import type { Page } from '@playwright/test'

export type Role = 'Learner' | 'Moderator' | 'Admin'
export function testUser(role: Role) {
  return {
    id: '00000000-0000-0000-0000-000000000009',
    email: 'ui-check@example.test',
    displayName: 'Bạn học Kotoba',
    roles: [role],
    permissions: [
      'learning.use',
      'ai.use',
      ...(role !== 'Learner' ? ['content.draft.write', 'content.publish', 'media.upload'] : []),
      ...(role === 'Admin' ? ['users.manage', 'roles.manage'] : []),
    ],
  }
}

export async function mockApi(
  page: Page,
  options: {
    role?: Role
    list?: 'success' | 'empty' | 'error' | 'loading'
  } = {},
) {
  let user = options.role ? testUser(options.role) : null
  const list = options.list ?? 'success'
  const calls: string[] = []
  let finishLoading = () => {}
  const loading = new Promise<void>((resolve) => {
    finishLoading = resolve
  })
  await page.route('https://localhost:7041/**', async (route) => {
    const path = new URL(route.request().url()).pathname
    calls.push(`${route.request().method()} ${path}`)
    const respond = (json: unknown, status = 200) =>
      route.fulfill({ status, json })
    const session = () => ({
      accessToken: 'ui-fixture-not-a-real-jwt',
      expiresAt: new Date(Date.now() + 900_000).toISOString(),
      user,
    })
    if (path === '/api/auth/refresh')
      return user
        ? respond(session())
        : respond({ code: 'auth.invalid_session' }, 401)
    if (path === '/api/auth/me')
      return user
        ? respond(user)
        : respond({ code: 'auth.invalid_session' }, 401)
    if (path === '/api/auth/login') {
      user = testUser(options.role ?? 'Learner')
      return respond(session())
    }
    if (path === '/api/auth/logout') {
      user = null
      return route.fulfill({ status: 204 })
    }
    if (/^\/api\/courses\/[^/]+\/personal$/.test(path)) return respond({ courseId: path.split('/')[3], totalLessons: 0, completedLessons: 0, percent: 0 })
    if (path.endsWith('/personal')) return respond({ progress: null, note: null })
    if (path === '/api/courses') return respond({ items: [], page: 1, pageSize: 12, total: 0 })
    if (path === '/api/admin/users') {
      if (list === 'loading') {
        await loading
        return route.abort()
      }
      if (list === 'error') return respond({ code: 'server_error' }, 500)
      const account = {
        id: '00000000-0000-0000-0000-000000000010',
        email: 'a-very-long-learning-account-address@example.test',
        displayName: 'Bạn học với tên dài để kiểm tra bố cục',
        roles: ['Learner'],
        isActive: true,
        lockoutEnd: null,
        createdAt: '2026-12-09T00:00:00Z',
        updatedAt: '2026-12-09T00:00:00Z',
        version: 'ui-version-1',
      }
      return respond({
        items: list === 'empty' ? [] : [account],
        page: 1,
        pageSize: 20,
        total: list === 'empty' ? 0 : 1,
      })
    }
    return respond({ code: 'unexpected_ui_fixture_request' }, 500)
  })
  return { calls, finishLoading }
}
