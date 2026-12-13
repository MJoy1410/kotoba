import { readSession, readUser, request, requestProtected } from './api'
import { AuthError } from './types'
import type { AuthResponse, AuthSnapshot, AuthUser } from './types'

const markerKey = 'kotoba.auth.state.v1'
const lockName = 'kotoba.auth.session.v1'
const uncertainMessage =
  'Không thể xác nhận phiên sau lần kết nối trước. Hãy đăng nhập lại hoặc thử đăng xuất để bắt đầu phiên mới.'

interface Marker {
  revision: string
  kind: 'active' | 'signed-out' | 'uncertain' | 'oauth'
  at: number
  returnTo: string
}

export function safeReturnTo(path: string | null | undefined) {
  if (path && /^\/learn\/(?:courses|lessons)\/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(path)) return path
  return path === '/account' ||
    path === '/admin/users' ||
    path === '/ai' ||
    path === '/ai/kaiwa' ||
    path === '/ai/keys'
    ? path
    : '/learn'
}

class AuthSession {
  private snapshot: AuthSnapshot = { status: 'checking', user: null }
  private listeners = new Set<() => void>()
  private credentials: AuthResponse | null = null
  private revision: string | null = null
  private restoring: Promise<AuthUser | null> | null = null
  private initialized: Promise<void> | null = null
  private lifetime = new AbortController()
  readonly callbackStatus =
    window.location.pathname === '/auth/callback'
      ? (new URLSearchParams(window.location.search).get('status') ?? 'unknown')
      : null
  callbackReturnTo = '/learn'

  constructor() {
    window.addEventListener(
      'storage',
      (event) => {
        if (event.key !== markerKey && event.key !== null) return
        try {
          const marker = this.readMarker()
          if (marker?.revision === this.revision) return
          this.credentials = null
          this.revision = marker?.revision ?? null
          if (marker?.kind === 'signed-out')
            this.set({
              status: 'anonymous',
              user: null,
              message: 'Bạn đã đăng xuất ở một tab khác.',
            })
          else if (marker?.kind === 'uncertain')
            this.set({
              status: 'unavailable',
              user: null,
              message: uncertainMessage,
            })
          else if (marker?.kind === 'oauth')
            this.set({ status: 'oauth', user: null })
          else {
            this.set({ status: 'checking', user: null })
            void this.restore()
          }
        } catch {
          this.set({
            status: 'unavailable',
            user: null,
            message: 'Trình duyệt không cho phép phối hợp phiên giữa các tab.',
          })
        }
      },
      { signal: this.lifetime.signal },
    )
    if (this.callbackStatus !== null)
      window.history.replaceState(null, '', '/auth/callback')
    window.addEventListener(
      'pageshow',
      (event) => {
        if (!event.persisted) return
        // A restored document may have missed another tab's login/logout while frozen.
        this.credentials = null
        this.set({ status: 'checking', user: null })
        void this.restore()
      },
      { signal: this.lifetime.signal },
    )
  }

  getSnapshot = () => this.snapshot
  dispose() {
    this.lifetime.abort()
    this.credentials = null
    this.listeners.clear()
  }
  subscribe = (listener: () => void) => {
    this.listeners.add(listener)
    return () => {
      this.listeners.delete(listener)
    }
  }

  initialize() {
    if (this.initialized) return this.initialized
    this.initialized = (async () => {
      if (this.callbackStatus !== null) {
        await this.serial(async () => {
          const marker = this.readMarker()
          // A status query is not evidence that a lost refresh response can be retried safely.
          if (marker?.kind === 'uncertain')
            throw new AuthError(uncertainMessage, 0, 'uncertain_session')
          this.callbackReturnTo = safeReturnTo(marker?.returnTo)
          if (
            this.callbackStatus !== 'signed_in' &&
            this.callbackStatus !== 'linked'
          ) {
            if (marker?.kind === 'oauth')
              this.writeMarker('active', this.callbackReturnTo)
            this.set({ status: 'anonymous', user: null })
            return
          }
          this.writeMarker('active', this.callbackReturnTo)
          await this.freshLocked(true)
          if (this.callbackStatus === 'linked')
            this.set({
              ...this.snapshot,
              message: 'Đã liên kết Google. Các phiên cũ đã được kết thúc.',
            })
        })
      } else await this.restore()
    })().catch((error) => this.showFailure(error))
    return this.initialized
  }

  private set(snapshot: AuthSnapshot) {
    this.snapshot = snapshot
    this.listeners.forEach((listener) => listener())
  }

  private readMarker(): Marker | null {
    const raw = localStorage.getItem(markerKey)
    if (!raw) return null
    try {
      const marker = JSON.parse(raw) as Marker
      return typeof marker.revision === 'string' &&
        ['active', 'signed-out', 'uncertain', 'oauth'].includes(marker.kind) &&
        Number.isFinite(marker.at)
        ? marker
        : null
    } catch {
      return null
    }
  }

  private writeMarker(kind: Marker['kind'], returnTo = '/learn') {
    // Coordination metadata only: never persist credentials, user identity, password or tokens.
    const marker: Marker = {
      revision: crypto.randomUUID(),
      kind,
      at: Date.now(),
      returnTo: safeReturnTo(returnTo),
    }
    localStorage.setItem(markerKey, JSON.stringify(marker))
    this.revision = marker.revision
    return marker
  }

  private serial<T>(action: () => Promise<T>): Promise<T> {
    if (!navigator.locks)
      return Promise.reject(
        new AuthError(
          'Trình duyệt này chưa hỗ trợ phối hợp phiên an toàn. Hãy dùng phiên bản Chrome, Edge, Firefox hoặc Safari mới hơn.',
          0,
          'unsupported_browser',
        ),
      )
    return navigator.locks.request(
      lockName,
      { mode: 'exclusive', signal: AbortSignal.timeout(20_000) },
      action,
    )
  }

  private showFailure(error: unknown) {
    this.credentials = null
    if (
      error instanceof AuthError &&
      (error.code === 'signed_out' || error.code === 'auth.invalid_session')
    ) {
      this.set({ status: 'anonymous', user: null, message: error.message })
    } else if (error instanceof AuthError && error.code === 'oauth_pending') {
      this.set({ status: 'oauth', user: null })
    } else
      this.set({
        status: 'unavailable',
        user: null,
        message:
          error instanceof AuthError
            ? error.message
            : 'Không thể kiểm tra phiên. Hãy đăng nhập lại.',
      })
  }

  private expire(
    message = 'Phiên đăng nhập đã kết thúc. Bạn hãy đăng nhập lại.',
  ): never {
    this.credentials = null
    this.writeMarker('signed-out')
    this.set({ status: 'anonymous', user: null, message })
    throw new AuthError(message, 401, 'signed_out')
  }

  private async freshLocked(force: boolean): Promise<AuthUser> {
    const marker = this.readMarker()
    if (marker?.kind === 'signed-out')
      throw new AuthError('Bạn hãy đăng nhập để tiếp tục.', 401, 'signed_out')
    if (marker?.kind === 'uncertain')
      throw new AuthError(uncertainMessage, 0, 'uncertain_session')
    if (marker?.kind === 'oauth')
      throw new AuthError(
        'Một lượt đăng nhập Google đang chờ hoàn tất.',
        0,
        'oauth_pending',
      )
    if (
      !force &&
      this.credentials &&
      this.revision === marker?.revision &&
      Date.parse(this.credentials.expiresAt) > Date.now() + 30_000
    )
      return this.credentials.user
    let auth: AuthResponse
    try {
      auth = readSession(await request('refresh'))
    } catch (error) {
      if (error instanceof AuthError && error.status === 401)
        return this.expire(marker ? undefined : '')
      // A lost refresh response may have committed rotation. Never blindly retry the old cookie.
      this.credentials = null
      this.writeMarker('uncertain')
      throw new AuthError(uncertainMessage, 0, 'uncertain_session')
    }
    const active = marker ?? this.writeMarker('active')
    this.revision = active.revision
    this.credentials = auth
    try {
      const user = readUser(
        await request('me', 'GET', undefined, auth.accessToken),
      )
      this.credentials = { ...auth, user }
      this.set({ status: 'authenticated', user })
      return user
    } catch (error) {
      if (error instanceof AuthError && error.status === 401)
        return this.expire()
      throw error
    }
  }

  restore(force = false): Promise<AuthUser | null> {
    if (this.restoring) return this.restoring
    this.restoring = this.serial(() => this.freshLocked(force))
      .catch((error) => {
        this.showFailure(error)
        return null
      })
      .finally(() => {
        this.restoring = null
      })
    return this.restoring
  }

  async login(email: string, password: string) {
    await this.serial(async () => {
      this.assertNoPendingGoogle()
      let auth: AuthResponse
      try {
        auth = readSession(
          await request('login', 'POST', { email: email.trim(), password }),
        )
      } catch (error) {
        if (
          error instanceof AuthError &&
          (error.status === 0 || error.status >= 500)
        ) {
          this.credentials = null
          this.writeMarker('uncertain')
          this.showFailure(
            new AuthError(uncertainMessage, 0, 'uncertain_session'),
          )
        }
        throw error
      }
      const marker = this.writeMarker('active')
      this.credentials = auth
      this.revision = marker.revision
      try {
        const user = readUser(
          await request('me', 'GET', undefined, auth.accessToken),
        )
        this.credentials = { ...auth, user }
        this.set({ status: 'authenticated', user })
      } catch (error) {
        if (error instanceof AuthError && error.status === 401) this.expire()
        this.showFailure(error)
        throw error
      }
    })
  }

  async register(email: string, password: string, displayName: string) {
    return readUser(
      await request('register', 'POST', {
        email: email.trim(),
        password,
        displayName: displayName.trim(),
      }),
    )
  }

  async logout() {
    try {
      await this.serial(async () => {
        this.assertNoPendingGoogle()
        this.credentials = null
        this.writeMarker('signed-out')
        this.set({ status: 'checking', user: null })
        try {
          await request('logout')
          this.set({
            status: 'anonymous',
            user: null,
            message: 'Bạn đã đăng xuất.',
          })
        } catch {
          this.writeMarker('uncertain')
          throw new AuthError(
            'Đã xóa phiên trong bộ nhớ nhưng chưa xác nhận được đăng xuất từ API. Hãy thử đăng xuất lại.',
            0,
            'uncertain_session',
          )
        }
      })
    } catch (error) {
      this.showFailure(error)
      throw error
    }
  }

  async startGoogle(returnTo = '/learn', password?: string) {
    await this.serial(async () => {
      this.assertNoPendingGoogle()
      const previous = this.readMarker()
      if (password !== undefined) await this.freshLocked(false)
      const token =
        password !== undefined ? this.credentials?.accessToken : undefined
      this.writeMarker('oauth', returnTo)
      try {
        const result = (await request(
          password === undefined ? 'google/start' : 'google/link/start',
          'POST',
          password === undefined ? undefined : { password },
          token,
        )) as { authorizationUrl?: string }
        const url = new URL(result.authorizationUrl ?? '')
        if (
          url.origin !== 'https://accounts.google.com' ||
          url.pathname !== '/o/oauth2/v2/auth'
        )
          throw new AuthError('Địa chỉ đăng nhập Google không hợp lệ.')
        this.credentials = null
        this.set({ status: 'oauth', user: null })
        window.location.assign(url.href)
      } catch (error) {
        this.credentials = null
        this.writeMarker(previous?.kind ?? 'active', previous?.returnTo)
        if (this.snapshot.status === 'oauth') this.showFailure(error)
        throw error
      }
    })
  }

  async cancelPendingGoogle() {
    // Explicit recovery after the user cancels Google; no automatic timer or mutation retry.
    await this.serial(async () => {
      const marker = this.readMarker()
      if (marker?.kind === 'uncertain')
        throw new AuthError(uncertainMessage, 0, 'uncertain_session')
      if (marker?.kind === 'oauth') {
        this.assertNoPendingGoogle()
        this.writeMarker('active')
      }
    })
    return this.restore()
  }

  private assertNoPendingGoogle() {
    const marker = this.readMarker()
    if (marker?.kind === 'oauth' && Date.now() - marker.at < 5 * 60_000)
      throw new AuthError(
        'Hãy hoàn tất lượt Google đang mở. Nếu đã hủy, bạn có thể khôi phục phiên sau khi lượt này hết hạn trong tối đa 5 phút.',
        0,
        'oauth_pending',
      )
  }

  async checkUser(): Promise<AuthUser | null> {
    // All protected reads use at most one refresh and one retry, and reject stale cross-tab results.
    const user = await this.restore()
    if (!user || !this.credentials) return null
    const sent = this.credentials.accessToken
    const revision = this.revision
    try {
      const current = readUser(await request('me', 'GET', undefined, sent))
      if (this.readMarker()?.revision !== revision) return null
      this.set({ status: 'authenticated', user: current })
      return current
    } catch (error) {
      if (!(error instanceof AuthError) || error.status !== 401) throw error
      if (this.readMarker()?.revision !== revision) return null
      if (this.credentials && this.credentials.accessToken !== sent)
        return this.credentials.user
      // freshLocked already validates /me with the newly issued JWT; it never refreshes again on 401.
      return this.restore(true)
    }
  }

  async adminRequest(
    endpoint = '',
    method = 'GET',
    body?: unknown,
  ): Promise<unknown> {
    return this.protectedRequest(`/api/admin/users${endpoint}`, method, body)
  }

  async curriculumRequest(path: string, method = 'GET', body?: unknown, timeoutMs?: number): Promise<unknown> {
    return this.protectedRequest(`/api/${path}`, method, body, timeoutMs)
  }

  private async protectedRequest(endpoint: string, method: string, body?: unknown, timeoutMs?: number): Promise<unknown> {
    const user = await this.restore()
    if (!user || !this.credentials)
      throw new AuthError('Bạn hãy đăng nhập lại.', 401, 'signed_out')
    const revision = this.revision
    try {
      const result = await requestProtected(
        endpoint,
        method,
        body,
        this.credentials.accessToken,
        timeoutMs,
      )
      if (this.readMarker()?.revision !== revision)
        throw new AuthError('Phiên đã thay đổi. Hãy tải lại trang.')
      return result
    } catch (error) {
      if (!(error instanceof AuthError) || error.status !== 401) throw error
      const refreshed = await this.restore(true)
      if (!refreshed || !this.credentials) throw error
      // Only a read is retried. A mutation always needs another user confirmation.
      if (method !== 'GET')
        throw new AuthError(
          'Phiên đã được kiểm tra lại. Hãy tải lại danh sách trước khi lưu tiếp.',
          401,
          'admin.retry_required',
        )
      const retryRevision = this.revision
      let result: unknown
      try {
        result = await requestProtected(
          endpoint,
          'GET',
          undefined,
          this.credentials.accessToken,
          timeoutMs,
        )
      } catch (retryError) {
        if (
          retryError instanceof AuthError &&
          retryError.status === 401 &&
          this.readMarker()?.revision === retryRevision
        )
          this.expire()
        throw retryError
      }
      if (this.readMarker()?.revision !== retryRevision)
        throw new AuthError('Phiên đã thay đổi. Hãy tải lại trang.')
      return result
    }
  }

  endAfterAccountChange() {
    this.credentials = null
    this.writeMarker('signed-out')
    this.set({
      status: 'anonymous',
      user: null,
      message:
        'Quyền hoặc trạng thái tài khoản của bạn đã thay đổi. Hãy đăng nhập lại.',
    })
  }
}

// One instance per page, independent of StrictMode mounts. React only receives the user snapshot.
export const authSession = new AuthSession()
if (import.meta.hot) import.meta.hot.dispose(() => authSession.dispose())
