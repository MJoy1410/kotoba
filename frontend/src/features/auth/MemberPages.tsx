import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { Link, NavLink, Outlet, useLocation } from 'react-router-dom'
import { authSession } from './auth-session'
import { MemberNavigation } from '../../shared/layout/MemberNavigation'
import { Button } from '../../shared/ui/Button'
import { Feedback } from '../../shared/ui/Feedback'
import { AuthError } from './types'
import { useAuth } from './use-auth'
import { useReducedMotion } from 'motion/react'
import { AccountDropdown } from '../../shared/layout/AccountDropdown'

export function MemberLayout() {
  const { user, message } = useAuth()
  const { pathname } = useLocation()
  const playful = !pathname.startsWith('/admin/')
  const reduced = useReducedMotion()
  const [effects, setEffects] = useState(true)
  const canAdmin =
    !!user?.roles.includes('Admin') && user.permissions.includes('users.manage')
  const inAdmin = canAdmin && pathname.startsWith('/admin/')
  const [busy, setBusy] = useState(false)
  async function logout() {
    setBusy(true)
    try {
      await authSession.logout()
    } catch {
      /* SessionProblem supplies recovery. */
    } finally {
      setBusy(false)
    }
  }
  return (
    <div className={`member-layout ${playful ? 'is-playful' : ''}`} data-motion={effects && !reduced ? 'on' : 'off'}>
      <MemberNavigation
        key={pathname}
        admin={canAdmin}
        editorial={!!user?.permissions.includes('content.draft.write')}
        busy={busy}
        onLogout={logout}
        playful={playful}
      />
      <div className={`member-body ${inAdmin ? 'is-admin' : ''}`}>
        {inAdmin && (
          <aside className="admin-sidebar">
            <p>Quản trị Kotoba</p>
            <nav aria-label="Điều hướng quản trị">
              <NavLink to="/admin/users">Tài khoản người dùng</NavLink>
              {user?.permissions.includes('content.draft.write') && <NavLink to="/admin/courses">Khóa học và bài học</NavLink>}
              {user?.permissions.includes('content.draft.write') && <NavLink to="/admin/vocabulary">Thư viện từ vựng</NavLink>}
              <Link to="/learn">Về góc học tập</Link>
            </nav>
          </aside>
        )}
        <main id="main" tabIndex={-1} className="member-main">
          {playful && <div className="study-toolbar"><span><span className="study-sun" aria-hidden="true" />{pathname === '/account' ? 'Góc của bạn' : 'Hôm nay, học một điều mới.'}</span><AccountDropdown key={pathname} displayName={user?.displayName} busy={busy} onLogout={logout} /></div>}
          {message && <Feedback>{message}</Feedback>}
          <Outlet context={{ enabled: effects && !reduced, reduced: !!reduced, toggle: () => setEffects(value => !value) }} />
        </main>
      </div>
      <footer className="member-footer">
        <span translate="no">Kotoba</span>
        <span>Học từng chút, hiểu thêm mỗi ngày.</span>
        <span>{user?.roles.join(', ')}</span>
      </footer>
    </div>
  )
}

export function AccountPage() {
  const { user } = useAuth()
  const [busy, setBusy] = useState<'check' | 'link' | null>(null)
  const [message, setMessage] = useState('')
  const [error, setError] = useState('')
  useEffect(() => {
    document.title = 'Tài khoản · Kotoba'
  }, [])
  async function check() {
    setBusy('check')
    setError('')
    setMessage('')
    try {
      if (await authSession.checkUser())
        setMessage(
          'Phiên đang hoạt động. Thông tin tài khoản đã được xác nhận từ API.',
        )
    } catch (failure) {
      setError(
        failure instanceof AuthError
          ? failure.message
          : 'Chưa kiểm tra được phiên. Hãy thử lại.',
      )
    } finally {
      setBusy(null)
    }
  }
  async function link(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (busy) return
    const password = String(
      new FormData(event.currentTarget).get('linkPassword') ?? '',
    )
    if (!password.trim()) {
      setError('Hãy nhập lại mật khẩu Kotoba để xác nhận liên kết.')
      return
    }
    setBusy('link')
    setError('')
    setMessage('')
    try {
      await authSession.startGoogle('/account', password)
    } catch (failure) {
      setError(
        failure instanceof AuthError
          ? failure.message
          : 'Chưa thể liên kết Google. Hãy thử lại.',
      )
      setBusy(null)
    }
  }
  return (
    <>
      <div className="page-heading">
        <p className="form-greeting" lang="ja">
          あなたのアカウント
        </p>
        <h1>Tài khoản của bạn</h1>
        <p>Thông tin đăng nhập và cách bạn trở lại Kotoba.</p>
      </div>
      <div className="account-grid">
        <section className="account-card" aria-labelledby="profile-title">
          <h2 id="profile-title">Thông tin cá nhân</h2>
          <dl className="profile-details">
            <div>
              <dt>Tên hiển thị</dt>
              <dd>{user?.displayName}</dd>
            </div>
            <div>
              <dt>Email</dt>
              <dd>{user?.email}</dd>
            </div>
            <div>
              <dt>Vai trò</dt>
              <dd>
                {user?.roles.map((role) => (
                  <span className="role-badge" key={role}>
                    {role}
                  </span>
                ))}
              </dd>
            </div>
          </dl>
          <Button variant="secondary" onClick={check} disabled={busy !== null}>
            {busy === 'check' ? 'Đang kiểm tra…' : 'Kiểm tra phiên'}
          </Button>
        </section>
        <section className="account-card" aria-labelledby="link-title">
          <h2 id="link-title">Liên kết Google</h2>
          <p id="link-description">
            Nếu đã có mật khẩu Kotoba, bạn có thể liên kết Google để đăng nhập
            thuận tiện hơn. Mật khẩu hiện tại vẫn dùng được.
          </p>
          <form onSubmit={link} aria-busy={busy === 'link'}>
            <div className="field">
              <label htmlFor="linkPassword">Xác nhận mật khẩu Kotoba</label>
              <input
                id="linkPassword"
                name="linkPassword"
                type="password"
                autoComplete="current-password"
                maxLength={128}
                required
                aria-describedby="link-description"
                disabled={busy !== null}
              />
            </div>
            <button
              className="button secondary"
              type="submit"
              disabled={busy !== null}
            >
              {busy === 'link' ? 'Đang mở Google…' : 'Liên kết với Google'}
            </button>
          </form>
          <p className="field-hint">
            Tài khoản chỉ dùng Google chưa có mật khẩu Kotoba để thực hiện bước
            này.
          </p>
        </section>
      </div>
      {message && (
        <p className="form-notice" role="status">
          {message}
        </p>
      )}
      {error && (
        <p className="form-alert" role="alert">
          {error}
        </p>
      )}
    </>
  )
}
