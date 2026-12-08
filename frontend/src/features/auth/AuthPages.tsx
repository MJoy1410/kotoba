import { useEffect, useRef, useState } from 'react'
import type { FormEvent, ReactNode } from 'react'
import {
  Link,
  Navigate,
  Outlet,
  useLocation,
  useNavigate,
  useSearchParams,
} from 'react-router-dom'
import { authSession, safeReturnTo } from './auth-session'
import { AuthError } from './types'
import type { FieldErrors } from './types'
import { useAuth } from './use-auth'

export function Brand() {
  return (
    <Link className="wordmark" to="/" aria-label="Kotoba, trang chủ">
      <span className="brand-stamp" lang="ja" aria-hidden="true">
        学
      </span>
      <span translate="no">
        kotoba
        <span className="brand-kana" lang="ja">
          ことば
        </span>
      </span>
    </Link>
  )
}

function GoogleIcon() {
  return (
    <svg width="20" height="20" viewBox="0 0 24 24" aria-hidden="true">
      <path
        fill="#4285F4"
        d="M21.8 12.2c0-.7-.1-1.4-.2-2.1H12v4h5.5a4.8 4.8 0 0 1-2.1 3.2v2.6h3.4c2-1.8 3-4.5 3-7.7Z"
      />
      <path
        fill="#34A853"
        d="M12 22c2.8 0 5.2-.9 6.9-2.5l-3.4-2.6c-.9.6-2.1 1-3.5 1-2.7 0-5-1.8-5.8-4.2H2.7v2.7A10.4 10.4 0 0 0 12 22Z"
      />
      <path
        fill="#FBBC05"
        d="M6.2 13.7a6.2 6.2 0 0 1 0-3.4V7.6H2.7a10.4 10.4 0 0 0 0 8.8l3.5-2.7Z"
      />
      <path
        fill="#EA4335"
        d="M12 6.1c1.6 0 3 .5 4.1 1.6l3.1-3A10 10 0 0 0 12 2a10.4 10.4 0 0 0-9.3 5.6l3.5 2.7C7 7.9 9.3 6.1 12 6.1Z"
      />
    </svg>
  )
}

function AuthLayout({ children }: { children: ReactNode }) {
  return (
    <div className="auth-layout">
      <aside className="auth-story" aria-label="Cùng Kotoba học tiếng Nhật">
        <Brand />
        <div className="story-copy">
          <p className="japanese-greeting" lang="ja">
            こんにちは！
          </p>
          <p className="story-title">
            Mỗi ngày,
            <br />
            thêm một chút
            <br />
            tiếng Nhật.
          </p>
          <p>
            Một nơi cho những từ mới,
            <br />
            và cả những lần bắt đầu lại.
          </p>
        </div>
        <div className="word-cards" aria-hidden="true">
          <div className="word-card card-back">
            <span lang="ja">あ</span>
          </div>
          <div className="word-card card-front">
            <span className="card-reading" lang="ja">
              ことば
            </span>
            <span className="card-kanji" lang="ja">
              言葉
            </span>
            <span className="card-rule" />
            <span>kotoba · lời nói, ngôn từ</span>
          </div>
          <span className="card-spark spark-one" />
          <span className="card-spark spark-two" />
        </div>
        <p className="story-foot">Học từng chút. Hiểu thêm mỗi ngày.</p>
      </aside>
      <main id="main" className="auth-content" tabIndex={-1}>
        {children}
      </main>
    </div>
  )
}

export function SessionWait() {
  return (
    <main id="main" tabIndex={-1}>
      <div className="session-wait" role="status">
        <span className="loading-dot" aria-hidden="true" />
        Đang kiểm tra phiên của bạn…
      </div>
    </main>
  )
}

export function SessionProblem() {
  const auth = useAuth()
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const pending = auth.status === 'oauth'
  async function recover() {
    setBusy(true)
    setError('')
    try {
      if (pending) await authSession.cancelPendingGoogle()
      else await authSession.logout()
    } catch (failure) {
      setError(
        failure instanceof AuthError
          ? failure.message
          : 'Chưa thể hoàn tất. Hãy thử lại.',
      )
    } finally {
      setBusy(false)
    }
  }
  return (
    <main id="main" className="session-problem" tabIndex={-1}>
      <h1>
        {pending ? 'Hoàn tất đăng nhập Google' : 'Cần kiểm tra lại phiên'}
      </h1>
      <p>
        {pending
          ? 'Một tab đang xử lý đăng nhập Google. Hãy quay lại tab đó để hoàn tất. Nếu đã hủy, bạn có thể khôi phục phiên khi lượt chờ hết hạn sau tối đa 5 phút.'
          : auth.message}
      </p>
      {error && (
        <p className="form-alert" role="alert">
          {error}
        </p>
      )}
      <div className="button-row">
        <button className="button primary" onClick={recover} disabled={busy}>
          {busy
            ? 'Đang xử lý…'
            : pending
              ? 'Kiểm tra lại phiên'
              : 'Thử đăng xuất lại'}
        </button>
        {!pending && (
          <Link className="text-link" to="/login">
            Đăng nhập lại
          </Link>
        )}
      </div>
    </main>
  )
}

export function RequireAuth() {
  const auth = useAuth()
  const location = useLocation()
  useEffect(() => {
    void authSession.restore()
  }, [location.pathname])
  if (auth.status === 'checking') return <SessionWait />
  if (auth.status === 'oauth' || auth.status === 'unavailable')
    return (
      <div className="standalone">
        <Brand />
        <SessionProblem />
      </div>
    )
  if (auth.status !== 'authenticated')
    return (
      <Navigate
        replace
        to={`/login?returnTo=${encodeURIComponent(safeReturnTo(location.pathname))}`}
      />
    )
  return <Outlet />
}

const googleMessages: Record<string, string> = {
  account_link_required:
    'Email Google này đã có tài khoản Kotoba. Hãy đăng nhập bằng mật khẩu, rồi liên kết Google tại mục Tài khoản.',
  link_conflict:
    'Tài khoản Google này đã có liên kết khác. Hãy chọn lại tài khoản Google của bạn.',
  invalid_account:
    'Tài khoản hoặc phiên đã thay đổi trong lúc chờ Google. Hãy đăng nhập lại.',
  invalid_external:
    'Lượt đăng nhập Google đã hết hạn hoặc đã được dùng. Bạn hãy bắt đầu lại.',
  invalid_google_identity:
    'Chưa nhận được đủ thông tin Google và email đã xác minh. Hãy thử tài khoản Google khác.',
  oauth_failed:
    'Chưa hoàn tất xác thực Google. Bạn có thể thử lại hoặc đăng nhập bằng email.',
}

export function GoogleCallbackPage() {
  const auth = useAuth()
  if (auth.status === 'checking') return <SessionWait />
  if (auth.status === 'authenticated')
    return <Navigate replace to={authSession.callbackReturnTo} />
  if (auth.status === 'unavailable' || auth.status === 'oauth')
    return (
      <div className="standalone">
        <Brand />
        <SessionProblem />
      </div>
    )
  return (
    <AuthPage
      mode="login"
      notice={
        googleMessages[authSession.callbackStatus ?? ''] ||
        'Không thể hoàn tất lượt Google này. Hãy bắt đầu lại.'
      }
    />
  )
}

export function AuthPage({
  mode,
  notice,
}: {
  mode: 'login' | 'register'
  notice?: string
}) {
  const auth = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const [search] = useSearchParams()
  const returnTo = safeReturnTo(search.get('returnTo'))
  const registering = mode === 'register'
  const form = useRef<HTMLFormElement>(null)
  const errorSummary = useRef<HTMLDivElement>(null)
  const [errors, setErrors] = useState<FieldErrors>({})
  const [message, setMessage] = useState('')
  const [busy, setBusy] = useState<'email' | 'google' | null>(null)
  const [visible, setVisible] = useState(false)
  const registered = (location.state as { registered?: boolean } | null)
    ?.registered
  useEffect(() => {
    document.title = `${registering ? 'Tạo tài khoản' : 'Đăng nhập'} · Kotoba`
  }, [registering])
  useEffect(() => {
    if (message) errorSummary.current?.focus()
  }, [message, errors])
  if (auth.status === 'checking') return <SessionWait />
  if (auth.status === 'oauth')
    return (
      <div className="standalone">
        <Brand />
        <SessionProblem />
      </div>
    )
  if (auth.status === 'authenticated') return <Navigate replace to={returnTo} />

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (busy) return
    const data = new FormData(event.currentTarget)
    const email = String(data.get('email') ?? '')
    const password = String(data.get('password') ?? '')
    const displayName = String(data.get('displayName') ?? '')
    const next: FieldErrors = {}
    const emailInput = form.current?.elements.namedItem(
      'email',
    ) as HTMLInputElement
    if (!email.trim() || email.length > 256 || emailInput.validity.typeMismatch)
      next.email = 'Hãy nhập một địa chỉ email hợp lệ.'
    if (
      !password.trim() ||
      password.length > 128 ||
      (registering && password.length < 15)
    )
      next.password = registering
        ? 'Mật khẩu cần từ 15 đến 128 ký tự.'
        : 'Hãy nhập mật khẩu của bạn, tối đa 128 ký tự.'
    if (registering && (!displayName.trim() || displayName.trim().length > 100))
      next.displayName = 'Tên hiển thị cần từ 1 đến 100 ký tự.'
    setErrors(next)
    setMessage('')
    if (Object.keys(next).length > 0) {
      setMessage('Có thông tin cần kiểm tra lại.')
      return
    }
    setBusy('email')
    try {
      if (registering) {
        await authSession.register(email, password, displayName)
        navigate(`/login?returnTo=${encodeURIComponent(returnTo)}`, {
          replace: true,
          state: { registered: true },
        })
      } else {
        await authSession.login(email, password)
        navigate(returnTo, { replace: true })
      }
    } catch (failure) {
      setErrors(failure instanceof AuthError ? failure.fields : {})
      setMessage(
        failure instanceof AuthError
          ? failure.message
          : 'Chưa hoàn tất được đăng nhập. Hãy thử lại.',
      )
    } finally {
      setBusy(null)
    }
  }

  async function google() {
    setBusy('google')
    setMessage('')
    try {
      await authSession.startGoogle(returnTo)
    } catch (failure) {
      setMessage(
        failure instanceof AuthError
          ? failure.message
          : 'Chưa thể mở đăng nhập Google. Hãy thử lại.',
      )
      setBusy(null)
    }
  }

  return (
    <AuthLayout>
      <div className="auth-form-wrap">
        <Link className="mobile-brand" to="/" translate="no">
          kotoba<span lang="ja">ことば</span>
        </Link>
        <p className="form-greeting" lang="ja">
          {registering ? 'はじめまして' : 'おかえりなさい'}
        </p>
        <h1>
          {registering ? 'Bắt đầu cùng Kotoba' : 'Chào bạn, lại gặp rồi!'}
        </h1>
        <p className="form-intro">
          {registering
            ? 'Tạo một tài khoản để bắt đầu hành trình học tiếng Nhật của bạn.'
            : 'Đăng nhập để trở về góc học tiếng Nhật của bạn.'}
        </p>
        {(notice || registered || auth.message) && (
          <p className="form-notice" role="status">
            {notice ||
              (registered
                ? 'Tài khoản đã được tạo. Bạn hãy đăng nhập để bắt đầu.'
                : auth.message)}
          </p>
        )}
        {auth.status === 'unavailable' && (
          <p className="form-notice" role="status">
            Bạn có thể đăng nhập lại để tạo phiên mới.
          </p>
        )}
        {message && (
          <div
            className="form-alert"
            role="alert"
            tabIndex={-1}
            ref={errorSummary}
          >
            <p>{message}</p>
            {Object.entries(errors).length > 0 && (
              <ul>
                {Object.entries(errors).map(([field, error]) => (
                  <li key={field}>
                    <a href={`#${field}`}>{error}</a>
                  </li>
                ))}
              </ul>
            )}
          </div>
        )}
        <button
          className="button google-button"
          type="button"
          onClick={google}
          disabled={busy !== null}
        >
          <GoogleIcon />
          {busy === 'google' ? 'Đang mở Google…' : 'Tiếp tục với Google'}
        </button>
        <div className="form-divider">
          <span>hoặc dùng email</span>
        </div>
        <form
          ref={form}
          onSubmit={submit}
          noValidate
          aria-busy={busy === 'email'}
        >
          {registering && (
            <div className="field">
              <label htmlFor="displayName">Tên hiển thị</label>
              <input
                id="displayName"
                name="displayName"
                autoComplete="nickname"
                maxLength={100}
                required
                aria-invalid={!!errors.displayName}
                aria-describedby={
                  errors.displayName ? 'displayName-error' : undefined
                }
                disabled={busy !== null}
              />
              {errors.displayName && (
                <p className="field-error" id="displayName-error">
                  {errors.displayName}
                </p>
              )}
            </div>
          )}
          <div className="field">
            <label htmlFor="email">Email</label>
            <input
              id="email"
              name="email"
              type="email"
              autoComplete="username"
              inputMode="email"
              spellCheck={false}
              autoCapitalize="none"
              maxLength={256}
              required
              aria-invalid={!!errors.email}
              aria-describedby={errors.email ? 'email-error' : undefined}
              disabled={busy !== null}
            />
            {errors.email && (
              <p className="field-error" id="email-error">
                {errors.email}
              </p>
            )}
          </div>
          <div className="field">
            <label htmlFor="password">Mật khẩu</label>
            <div className="password-input">
              <input
                id="password"
                name="password"
                type={visible ? 'text' : 'password'}
                autoComplete={registering ? 'new-password' : 'current-password'}
                minLength={registering ? 15 : undefined}
                maxLength={128}
                required
                aria-invalid={!!errors.password}
                aria-describedby={
                  errors.password
                    ? 'password-error password-help'
                    : 'password-help'
                }
                disabled={busy !== null}
              />
              <button
                type="button"
                className="password-toggle"
                onClick={() => setVisible(!visible)}
                aria-pressed={visible}
                aria-label={visible ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'}
                disabled={busy !== null}
              >
                {visible ? 'Ẩn' : 'Hiện'}
              </button>
            </div>
            <p className="field-hint" id="password-help">
              {registering
                ? 'Từ 15 đến 128 ký tự. Bạn có thể dùng một cụm từ dễ nhớ.'
                : 'Dùng mật khẩu bạn đã tạo với Kotoba.'}
            </p>
            {errors.password && (
              <p className="field-error" id="password-error">
                {errors.password}
              </p>
            )}
          </div>
          <button
            className="button primary submit-button"
            type="submit"
            disabled={busy !== null}
          >
            {busy === 'email'
              ? registering
                ? 'Đang tạo tài khoản…'
                : 'Đang đăng nhập…'
              : registering
                ? 'Tạo tài khoản'
                : 'Đăng nhập'}
          </button>
        </form>
        <p className="auth-switch">
          {registering ? 'Bạn đã có tài khoản?' : 'Bạn mới đến Kotoba?'}{' '}
          <Link
            to={`${registering ? '/login' : '/register'}?returnTo=${encodeURIComponent(returnTo)}`}
          >
            {registering ? 'Đăng nhập' : 'Tạo tài khoản'}
          </Link>
        </p>
        <p className="auth-footnote">
          Một bước nhỏ hôm nay, thêm một điều hiểu ngày mai.
        </p>
      </div>
    </AuthLayout>
  )
}
