import { AuthError } from './types'
import type { AuthResponse, AuthUser, FieldErrors } from './types'

const configuredOrigin = import.meta.env.VITE_API_ORIGIN
export const apiOrigin =
  configuredOrigin ||
  (import.meta.env.DEV ? 'https://localhost:7041' : window.location.origin)
const parsedOrigin = new URL(apiOrigin)
if (parsedOrigin.origin !== apiOrigin || parsedOrigin.protocol !== 'https:') {
  throw new Error('VITE_API_ORIGIN must be an exact HTTPS origin.')
}

const messages: Record<string, string> = {
  'auth.invalid_credentials':
    'Email hoặc mật khẩu không đúng, hoặc tài khoản đang bị khóa. Hãy kiểm tra rồi thử lại.',
  'auth.invalid_session': 'Phiên đăng nhập đã hết hạn. Bạn hãy đăng nhập lại.',
  'auth.email_in_use':
    'Email này đã được sử dụng. Bạn có thể đăng nhập bằng tài khoản đã có.',
  validation_failed: 'Hãy kiểm tra lại các thông tin bên dưới.',
  google_unavailable:
    'Đăng nhập Google chưa sẵn sàng. Bạn có thể dùng email và mật khẩu.',
  oauth_busy: 'Có quá nhiều lượt đăng nhập Google đang chờ. Hãy thử lại sau.',
  origin_not_allowed:
    'Không thể xác thực từ địa chỉ web này. Hãy kiểm tra cấu hình frontend và API.',
  https_required:
    'Đăng nhập cần kết nối HTTPS. Hãy mở lại địa chỉ HTTPS của Kotoba.',
  'users.last_admin':
    'Cần giữ ít nhất một Admin đang hoạt động. Hãy cấp quyền cho một tài khoản khác trước.',
  'users.changed':
    'Tài khoản đã thay đổi ở nơi khác. Hãy tải lại danh sách trước khi chỉnh tiếp.',
  'users.not_found': 'Tài khoản này không còn tồn tại. Hãy tải lại danh sách.',
  'users.forbidden': 'Bạn không có quyền thực hiện thao tác quản trị này.',
  http_403: 'Bạn không có quyền thực hiện thao tác này.',
}

export async function request(
  endpoint: string,
  method = 'POST',
  body?: unknown,
  token?: string,
): Promise<unknown> {
  return requestAt(`/api/auth/${endpoint}`, method, body, token, true)
}

export function requestAdmin(
  endpoint: string,
  method: string,
  body: unknown,
  token: string,
) {
  return requestAt(`/api/admin/users${endpoint}`, method, body, token, false)
}

async function requestAt(
  path: string,
  method: string,
  body: unknown,
  token: string | undefined,
  cookies: boolean,
): Promise<unknown> {
  let response: Response
  try {
    response = await fetch(`${apiOrigin}${path}`, {
      method,
      credentials: cookies ? 'include' : 'omit',
      cache: 'no-store',
      redirect: 'error',
      signal: AbortSignal.timeout(10_000),
      headers: {
        ...(body ? { 'Content-Type': 'application/json' } : {}),
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
      },
      ...(body ? { body: JSON.stringify(body) } : {}),
    })
  } catch {
    throw new AuthError(
      !cookies && method !== 'GET'
        ? 'Chưa xác nhận được kết quả lưu. Hãy tải lại danh sách trước khi thực hiện lại.'
        : 'Không kết nối được API. Hãy kiểm tra kết nối rồi thử lại.',
    )
  }
  if (!response.ok) {
    const problem = (await response.json().catch(() => ({}))) as {
      code?: string
      errors?: Record<string, unknown>
    }
    const code =
      typeof problem.code === 'string'
        ? problem.code
        : `http_${response.status}`
    const fields: FieldErrors = {}
    if (problem.errors?.email)
      fields.email = 'Hãy nhập email hợp lệ, tối đa 256 ký tự.'
    if (problem.errors?.displayName)
      fields.displayName = 'Tên hiển thị cần từ 1 đến 100 ký tự.'
    if (problem.errors?.password)
      fields.password = 'Hãy kiểm tra độ dài mật khẩu theo hướng dẫn của form.'
    if (code === 'auth.email_in_use') fields.email = messages[code]
    throw new AuthError(
      messages[code] || 'Không hoàn tất được thao tác. Hãy thử lại sau.',
      response.status,
      code,
      fields,
    )
  }
  if (response.status === 204) return null
  try {
    return await response.json()
  } catch {
    throw new AuthError(
      'API trả phản hồi không hợp lệ. Hãy đăng nhập lại.',
      0,
      'invalid_response',
    )
  }
}

export function readUser(value: unknown): AuthUser {
  if (typeof value !== 'object' || value === null)
    throw new AuthError(
      'Thông tin tài khoản không hợp lệ.',
      0,
      'invalid_response',
    )
  const user = value as Partial<AuthUser>
  if (
    typeof user.id !== 'string' ||
    typeof user.email !== 'string' ||
    typeof user.displayName !== 'string' ||
    !Array.isArray(user.roles) ||
    !user.roles.every((role) => typeof role === 'string') ||
    !Array.isArray(user.permissions) ||
    !user.permissions.every((permission) => typeof permission === 'string')
  ) {
    throw new AuthError(
      'Thông tin tài khoản không hợp lệ.',
      0,
      'invalid_response',
    )
  }
  return user as AuthUser
}

export function readSession(value: unknown): AuthResponse {
  if (typeof value !== 'object' || value === null)
    throw new AuthError('Phiên không hợp lệ.', 0, 'invalid_response')
  const auth = value as Partial<AuthResponse>
  if (
    typeof auth.accessToken !== 'string' ||
    !auth.accessToken ||
    typeof auth.expiresAt !== 'string' ||
    !Number.isFinite(Date.parse(auth.expiresAt)) ||
    Date.parse(auth.expiresAt) <= Date.now()
  ) {
    throw new AuthError(
      'Phiên không hợp lệ. Hãy đăng nhập lại.',
      0,
      'invalid_response',
    )
  }
  return {
    accessToken: auth.accessToken,
    expiresAt: auth.expiresAt,
    user: readUser(auth.user),
  }
}
