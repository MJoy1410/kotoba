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
  'media.too_large': 'File vượt quá kích thước cho phép.',
  'media.unsupported_file': 'File không đúng định dạng PDF, MP3/WAV/M4A hoặc CSV UTF-8. Hãy kiểm tra file nguồn.',
  'curriculum.media_target': 'File không đúng loại hoặc bạn không được quản lý file này. Hãy tải lại học liệu.',
  http_403: 'Bạn không có quyền thực hiện thao tác này.',
  'curriculum.not_found': 'Không tìm thấy nội dung này hoặc nội dung chưa được xuất bản.',
  'curriculum.forbidden': 'Bạn không có quyền sửa nội dung này. Moderator chỉ sửa bài nháp.',
  'curriculum.changed': 'Nội dung đã thay đổi ở nơi khác. Hãy tải lại trước khi sửa tiếp.',
  'curriculum.slug_in_use': 'Đường dẫn này đã được dùng. Hãy chọn đường dẫn khác rồi lưu lại.',
  'curriculum.course_unavailable': 'Khóa học chưa xuất bản hoặc đã lưu trữ. Hãy kiểm tra lại khóa học.',
  'curriculum.archived': 'Nội dung đã lưu trữ và không thể chỉnh sửa.',
  'curriculum.annotation_target': 'Đoạn gắn từ phải khớp cách viết của entry đang tồn tại. Hãy kiểm tra lại các đoạn và từ đã chọn.',
  'curriculum.annotation_links_required': 'Các từ gắn trong ví dụ phải có trong danh sách từ của bài trước khi xuất bản. Bài đã xuất bản không được bỏ từ đang dùng trong ví dụ.',
  'curriculum.level_mismatch': 'Trình độ từ vựng phải trùng với khóa học. Hãy kiểm tra lại cấp độ N5–N1.',
  'curriculum.order_in_use': 'Thứ tự ngữ pháp đã được dùng. Hãy chọn thứ tự khác.',
  'curriculum.course_kind_mismatch': 'Loại bài không khớp khóa học. Hãy chọn khóa tiếng Nhật hoặc khóa kanji tương ứng.',
  'curriculum.course_kind_locked': 'Loại khóa học được giữ cố định sau khi tạo. Hãy tạo khóa riêng cho loại nội dung khác.',
  'curriculum.character_in_use': 'Chữ này đã có trong thư viện. Hãy tìm và sửa chữ hiện có.',
  'curriculum.kanji_target': 'Kanji phải còn hoạt động và có trong cách viết của từ. Hãy tải lại và kiểm tra liên kết.',
  'curriculum.kanji_items_required': 'Bài kanji cần ít nhất một chữ hợp lệ trước khi xuất bản.',
  'curriculum.kanji_in_use': 'Chữ đang được nội dung đã xuất bản sử dụng. Hãy gỡ liên kết trước khi lưu trữ.',
  'curriculum.limit_reached': 'Bài đã đạt giới hạn nội dung. Hãy tải lại và kiểm tra trước khi thêm.',
  'ai.not_configured': 'Chưa có nhà cung cấp AI nào dùng được. Hãy thêm khóa API của bạn ở trang Khóa API, hoặc chạy Ollama trên máy của bạn rồi thử lại.',
  'ai.key_storage_unavailable': 'Máy chủ chưa được cấu hình khóa mã hóa nên tạm thời chưa thể lưu khóa API. Bạn hãy quay lại sau khi quản trị viên hoàn tất cấu hình.',
  'ai.key_invalid': 'Nhà cung cấp không nhận khóa này. Hãy kiểm tra lại khóa, model và địa chỉ máy chủ, sau đó lưu khóa mới ở trang Khóa API.',
  'ai.key_duplicate': 'Khóa này đã được lưu cho tài khoản của bạn. Bạn có thể dùng khóa đã có, hoặc thu hồi nó trước khi lưu khóa mới.',
  'ai.quota': 'Nhà cung cấp đã hết lượt hoặc đang giới hạn tần suất. Hãy chờ ít phút rồi thử lại, hoặc dùng khóa của nhà cung cấp khác.',
  'ai.limit_reached': 'Bạn đã dùng hết lượt AI trong ngày hoặc hết lượt hội thoại của phiên này. Hãy quay lại vào ngày mai, hoặc mở một phiên luyện mới.',
  'ai.busy': 'Yêu cầu trước vẫn đang được xử lý. Hãy chờ kết quả hiện ra rồi gửi lại nếu cần.',
  'ai.timeout': 'Trợ lý AI phản hồi quá lâu. Hãy thử lại với câu ngắn hơn, hoặc chờ một chút rồi gửi lại.',
  'ai.provider_error': 'Nhà cung cấp AI đang gặp sự cố. Hãy thử lại sau ít phút, hoặc chọn khóa của nhà cung cấp khác.',
  'ai.invalid_output': 'Câu trả lời của AI chưa đúng định dạng nên Kotoba chưa dùng được. Hãy gửi lại, hoặc thử một model khác ở trang Khóa API.',
  'ai.session_closed': 'Phiên luyện này đã kết thúc. Hãy mở một phiên mới để tiếp tục.',
  'ai.not_found': 'Không tìm thấy nội dung AI này trong tài khoản của bạn. Hãy tải lại trang rồi chọn lại.',
  'ai.forbidden': 'Nội dung AI này không thuộc tài khoản của bạn. Hãy tải lại trang và chọn lại.',
  'ai.conflict': 'Nội dung AI đã thay đổi ở nơi khác. Hãy tải lại trang rồi thử lại.',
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

export function requestProtected(path: string, method: string, body: unknown, token: string, timeoutMs?: number) {
  return requestAt(path, method, body, token, false, timeoutMs)
}

async function requestAt(
  path: string,
  method: string,
  body: unknown,
  token: string | undefined,
  cookies: boolean,
  timeoutMs?: number,
): Promise<unknown> {
  let response: Response
  try {
    response = await fetch(`${apiOrigin}${path}`, {
      method,
      credentials: cookies || /^\/api\/(?:admin\/)?media\/[0-9a-f-]+\/access$/i.test(path) ? 'include' : 'omit',
      cache: 'no-store',
      redirect: 'error',
      signal: AbortSignal.timeout(timeoutMs ?? (body instanceof FormData ? 120_000 : 10_000)),
      headers: {
        ...(body && !(body instanceof FormData) ? { 'Content-Type': 'application/json' } : {}),
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
      },
      ...(body ? { body: body instanceof FormData ? body : JSON.stringify(body) } : {}),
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
    const contentFields = ['slug', 'title', 'description', 'summary', 'jlptLevel', 'sortOrder', 'version'] as const
    for (const field of contentFields) {
      if (problem.errors?.[field]) fields[field] = {
        slug: 'Dùng chữ thường không dấu, số và dấu gạch nối; tối đa 100 ký tự.',
        title: 'Tiêu đề cần từ 1 đến 200 ký tự.',
        description: 'Mô tả tối đa 4000 ký tự.',
        summary: 'Tóm tắt tối đa 2000 ký tự.',
        jlptLevel: 'Hãy chọn một cấp độ từ N5 đến N1.',
        sortOrder: 'Thứ tự phải là số nguyên từ 0 đến 1000000.',
        version: 'Hãy tải lại nội dung trước khi lưu.',
      }[field]
    }
    if (code === 'curriculum.slug_in_use') fields.slug = messages[code]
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
