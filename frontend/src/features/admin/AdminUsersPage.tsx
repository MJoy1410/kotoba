import { useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { authSession } from '../auth/auth-session'
import { AuthError } from '../auth/types'
import { useAuth } from '../auth/use-auth'
import './admin-users.css'
import { Button } from '../../shared/ui/Button'
import { Feedback, EmptyState, LoadingState } from '../../shared/ui/Feedback'

interface Account {
  id: string
  email: string
  displayName: string
  roles: string[]
  isActive: boolean
  lockoutEnd: string | null
  createdAt: string
  updatedAt: string
  version: string
}
interface Page {
  items: Account[]
  page: number
  pageSize: number
  total: number
}
const roles = ['Learner', 'Moderator', 'Admin'] as const
const roleLabels = {
  Learner: 'Học viên',
  Moderator: 'Biên soạn và xuất bản',
  Admin: 'Quản trị viên',
}

function readPage(value: unknown): Page {
  const result = value as Page | null
  if (
    !result ||
    !Array.isArray(result.items) ||
    !Number.isInteger(result.total) ||
    !Number.isInteger(result.page) ||
    !Number.isInteger(result.pageSize) ||
    result.items.some(
      (row) =>
        !row ||
        typeof row.id !== 'string' ||
        typeof row.email !== 'string' ||
        typeof row.displayName !== 'string' ||
        typeof row.version !== 'string' ||
        typeof row.isActive !== 'boolean' ||
        !Array.isArray(row.roles) ||
        row.roles.some(
          (role) => !roles.includes(role as (typeof roles)[number]),
        ),
    )
  )
    throw new AuthError('Danh sách tài khoản không hợp lệ. Hãy tải lại.')
  return result
}
const messageFor = (error: unknown) =>
  error instanceof Error
    ? error.message
    : 'Chưa hoàn tất được thao tác. Hãy thử lại.'
const isLocked = (account: Account) =>
  account.lockoutEnd !== null && Date.parse(account.lockoutEnd) > Date.now()

export function AdminUsersPage() {
  const { user } = useAuth()
  const allowed =
    !!user?.roles.includes('Admin') && user.permissions.includes('users.manage')
  const canRoles = !!user?.permissions.includes('roles.manage')
  const [params, setParams] = useSearchParams()
  const rawPage = Number(params.get('page') ?? 1)
  const page =
    Number.isInteger(rawPage) && rawPage >= 1 && rawPage <= 100000 ? rawPage : 1
  const query = (params.get('query') ?? '').slice(0, 100)
  const [result, setResult] = useState<{
    key: string
    data: Page | null
    error: string
  }>({ key: '', data: null, error: '' })
  const [notice, setNotice] = useState('')
  const [reload, setReload] = useState(0)
  const [needsReload, setNeedsReload] = useState(false)
  const [editor, setEditor] = useState<{
    account: Account
    mode: 'roles' | 'status'
  } | null>(null)
  const requestKey = JSON.stringify([page, query, user?.id, reload])
  const busy = result.key !== requestKey
  const data = busy ? null : result.data
  const error = busy ? '' : result.error
  useEffect(() => {
    document.title = 'Quản lý tài khoản · Kotoba'
  }, [])
  useEffect(() => {
    if (!allowed) return
    let current = true
    void authSession
      .adminRequest(
        `?${new URLSearchParams({ page: String(page), pageSize: '20', query })}`,
      )
      .then((value) => {
        if (current) {
          setResult({ key: requestKey, data: readPage(value), error: '' })
          setNeedsReload(false)
        }
      })
      .catch((failure) => {
        if (current)
          setResult({ key: requestKey, data: null, error: messageFor(failure) })
      })
    return () => {
      current = false
    }
  }, [page, query, allowed, requestKey])

  if (!allowed)
    return (
      <section className="admin-denied">
        <h1>Bạn không có quyền quản lý tài khoản</h1>
        <p>
          Khu vực này dành cho Admin. Bạn vẫn có thể dùng các chức năng học của
          mình.
        </p>
        <Link className="button secondary" to="/learn">
          Về góc học tập
        </Link>
      </section>
    )
  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const query = String(
      new FormData(event.currentTarget).get('query') ?? '',
    ).trim()
    setParams(query ? { query } : {})
    setReload((value) => value + 1)
    setNotice('')
  }
  function refresh() {
    setReload((value) => value + 1)
  }
  return (
    <section className="admin-accounts" aria-labelledby="accounts-heading">
      <div className="admin-title">
        <div>
          <p className="form-greeting">Quản trị Kotoba</p>
          <h1 id="accounts-heading">Quản lý tài khoản</h1>
          <p>
            Phân vai trò và kiểm soát truy cập. Nội dung học cá nhân vẫn thuộc
            từng người dùng.
          </p>
        </div>
        <button className="button quiet" onClick={refresh} disabled={busy}>
          Tải lại danh sách
        </button>
      </div>
      <form className="admin-search" onSubmit={search}>
        <div>
          <label htmlFor="account-query">Tìm theo email hoặc tên</label>
          <input
            key={query}
            id="account-query"
            name="query"
            type="search"
            maxLength={100}
            autoComplete="off"
            defaultValue={query}
            placeholder="Nhập email hoặc tên…"
          />
        </div>
        <button className="button secondary" disabled={busy}>
          Tìm kiếm
        </button>
      </form>
      {notice && <Feedback>{notice}</Feedback>}
      {error && <Feedback kind="error">{error}</Feedback>}
      {needsReload && (
        <Feedback kind="error">
          Cần tải lại danh sách để xác nhận dữ liệu mới nhất trước khi sửa tiếp.
        </Feedback>
      )}
      {busy ? (
        <LoadingState>Đang tải tài khoản…</LoadingState>
      ) : (
        data && (
          <>
            <p className="admin-count" role="status">
              {data.total} tài khoản{query ? ` khớp với “${query}”` : ''}
            </p>
            {data.items.length === 0 ? (
              <EmptyState
                className="admin-empty"
                title="Chưa tìm thấy tài khoản"
                action={
                  <Button onClick={() => setParams({})}>Xóa bộ lọc</Button>
                }
              >
                Thử tìm bằng tên hoặc email khác, hoặc quay về trang đầu.
              </EmptyState>
            ) : (
              <div
                className="admin-table-scroll"
                role="region"
                aria-label="Danh sách tài khoản, có thể cuộn ngang"
                aria-describedby="accounts-scroll-help"
                tabIndex={0}
              >
                <p className="ui-table-hint" id="accounts-scroll-help">
                  Vuốt ngang hoặc dùng phím mũi tên để xem thêm cột.
                </p>
                <table className="admin-table">
                  <caption className="sr-only">
                    Tài khoản và quyền truy cập Kotoba
                  </caption>
                  <thead>
                    <tr>
                      <th scope="col">Tài khoản</th>
                      <th scope="col">Vai trò</th>
                      <th scope="col">Trạng thái</th>
                      <th scope="col">Thao tác</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.items.map((account) => (
                      <tr key={account.id}>
                        <th scope="row">
                          <span className="account-name">
                            {account.displayName}
                            {account.id === user?.id && (
                              <span className="self-badge">Bạn</span>
                            )}
                          </span>
                          <span className="account-email">{account.email}</span>
                        </th>
                        <td>
                          {account.roles.map((role) => (
                            <span className="role-badge" key={role}>
                              {role}
                            </span>
                          ))}
                        </td>
                        <td>
                          <span
                            className={`account-status ${!account.isActive || isLocked(account) ? 'account-disabled' : ''}`}
                          >
                            {!account.isActive
                              ? 'Đã khóa'
                              : isLocked(account)
                                ? 'Tạm khóa đăng nhập'
                                : 'Đang hoạt động'}
                          </span>
                        </td>
                        <td>
                          <div className="account-actions">
                            {canRoles && (
                              <button
                                className="button quiet"
                                disabled={needsReload}
                                onClick={() =>
                                  setEditor({ account, mode: 'roles' })
                                }
                                aria-label={`Đổi vai trò: ${account.email}`}
                              >
                                Đổi vai trò
                              </button>
                            )}
                            <button
                              className="button quiet"
                              disabled={needsReload}
                              onClick={() =>
                                setEditor({ account, mode: 'status' })
                              }
                              aria-label={`${account.isActive && !isLocked(account) ? 'Khóa' : 'Mở khóa'}: ${account.email}`}
                            >
                              {account.isActive && !isLocked(account)
                                ? 'Khóa'
                                : 'Mở khóa'}
                            </button>
                          </div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
            <nav className="admin-pagination" aria-label="Phân trang tài khoản">
              <button
                className="button quiet"
                disabled={page <= 1}
                onClick={() =>
                  setParams({
                    ...(query ? { query } : {}),
                    page: String(page - 1),
                  })
                }
              >
                Trang trước
              </button>
              <span>
                Trang {page} /{' '}
                {Math.max(1, Math.ceil(data.total / data.pageSize))}
              </span>
              <button
                className="button quiet"
                disabled={page * data.pageSize >= data.total}
                onClick={() =>
                  setParams({
                    ...(query ? { query } : {}),
                    page: String(page + 1),
                  })
                }
              >
                Trang sau
              </button>
            </nav>
          </>
        )
      )}
      {editor && (
        <AccountEditor
          account={editor.account}
          mode={editor.mode}
          self={editor.account.id === user?.id}
          onClose={() => setEditor(null)}
          onUncertain={() => setNeedsReload(true)}
          onSaved={(changed) => {
            setEditor(null)
            setNotice(
              changed
                ? 'Đã cập nhật tài khoản và kết thúc các phiên cũ.'
                : 'Thông tin không thay đổi.',
            )
            refresh()
          }}
        />
      )}
    </section>
  )
}

function AccountEditor({
  account,
  mode,
  self,
  onClose,
  onSaved,
  onUncertain,
}: {
  account: Account
  mode: 'roles' | 'status'
  self: boolean
  onClose: () => void
  onSaved: (changed: boolean) => void
  onUncertain: () => void
}) {
  const dialog = useRef<HTMLDialogElement>(null)
  const errorFocus = useRef<HTMLParagraphElement>(null)
  const [selected, setSelected] = useState(account.roles)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [mustReload, setMustReload] = useState(false)
  const nextActive = !account.isActive || isLocked(account)
  const title =
    mode === 'roles'
      ? 'Đổi vai trò tài khoản'
      : nextActive
        ? 'Mở khóa tài khoản'
        : 'Khóa tài khoản'
  useEffect(() => {
    const returnFocus =
      document.activeElement instanceof HTMLElement
        ? document.activeElement
        : null
    const element = dialog.current
    element?.showModal()
    return () => {
      element?.close()
      returnFocus?.focus()
    }
  }, [])
  useEffect(() => {
    if (error) errorFocus.current?.focus()
  }, [error])
  async function save(event: FormEvent) {
    event.preventDefault()
    if (!selected.length) {
      setError('Hãy chọn ít nhất một vai trò.')
      return
    }
    setBusy(true)
    setError('')
    try {
      const result = (await authSession.adminRequest(
        `/${account.id}/${mode}`,
        'POST',
        mode === 'roles'
          ? { roles: selected, version: account.version }
          : { isActive: nextActive, version: account.version },
      )) as Account
      if (!result || typeof result.version !== 'string')
        throw new AuthError(
          'Chưa xác nhận được kết quả lưu. Hãy tải lại danh sách.',
        )
      const changed = result.version !== account.version
      if (self && changed) authSession.endAfterAccountChange()
      else onSaved(changed)
    } catch (failure) {
      setError(messageFor(failure))
      if (
        !(failure instanceof AuthError) ||
        failure.status === 0 ||
        failure.status >= 500 ||
        ['users.changed', 'users.not_found', 'admin.retry_required'].includes(
          failure.code,
        )
      ) {
        setMustReload(true)
        onUncertain()
      }
    } finally {
      setBusy(false)
    }
  }
  return (
    <dialog
      className="account-dialog"
      ref={dialog}
      aria-labelledby="account-dialog-title"
      onKeyDown={(event) => {
        if (event.key !== 'Tab') return
        const controls = Array.from(
          event.currentTarget.querySelectorAll<HTMLElement>(
            'button:not(:disabled), input:not(:disabled), [href], [tabindex]:not([tabindex="-1"])',
          ),
        ).filter((element) => element.getClientRects().length > 0)
        const first = controls[0]
        const last = controls[controls.length - 1]
        if (event.shiftKey && document.activeElement === first) {
          event.preventDefault()
          last?.focus()
        } else if (!event.shiftKey && document.activeElement === last) {
          event.preventDefault()
          first?.focus()
        }
      }}
      onCancel={(event) => {
        if (busy) event.preventDefault()
        else onClose()
      }}
    >
      <form onSubmit={save} aria-busy={busy}>
        <h2 id="account-dialog-title">{title}</h2>
        <p className="dialog-account">
          {account.displayName}
          <br />
          <strong>{account.email}</strong>
        </p>
        {mode === 'roles' && (
          <fieldset disabled={busy || mustReload}>
            <legend>Vai trò sau khi lưu</legend>
            {roles.map((role) => (
              <label className="role-option" key={role}>
                <input
                  type="checkbox"
                  checked={selected.includes(role)}
                  onChange={(event) =>
                    setSelected((value) =>
                      event.target.checked
                        ? [...value, role]
                        : value.filter((item) => item !== role),
                    )
                  }
                />
                <span>
                  <strong>{role}</strong>
                  <small>{roleLabels[role]}</small>
                </span>
              </label>
            ))}
          </fieldset>
        )}
        <p className="dialog-impact">
          {mode === 'status' && !nextActive
            ? 'Người dùng sẽ không thể đăng nhập cho đến khi được mở khóa. '
            : ''}
          Thay đổi sẽ kết thúc mọi phiên đăng nhập cũ của tài khoản này.
          {self ? ' Bạn đang chỉnh chính mình và sẽ cần đăng nhập lại.' : ''}
        </p>
        {error && (
          <p className="form-alert" role="alert" tabIndex={-1} ref={errorFocus}>
            {error}
          </p>
        )}
        <div className="dialog-actions">
          <button
            type="button"
            className="button quiet"
            disabled={busy}
            onClick={onClose}
          >
            {mustReload ? 'Đóng để tải lại' : 'Hủy'}
          </button>
          <button className="button primary" disabled={busy || mustReload}>
            {busy ? 'Đang lưu…' : 'Xác nhận lưu'}
          </button>
        </div>
      </form>
    </dialog>
  )
}
