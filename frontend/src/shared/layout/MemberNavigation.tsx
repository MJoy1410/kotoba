import { useRef, useState } from 'react'
import { NavLink } from 'react-router-dom'
import { Brand } from '../ui/Brand'
import { Button } from '../ui/Button'

export function MemberNavigation({
  admin,
  editorial,
  busy,
  onLogout,
}: {
  admin: boolean
  editorial: boolean
  busy: boolean
  onLogout: () => void
}) {
  const [open, setOpen] = useState(false)
  const toggle = useRef<HTMLButtonElement>(null)
  return (
    <header
      className="member-header"
      onKeyDown={(event) => {
        if (event.key === 'Escape' && open) {
          setOpen(false)
          toggle.current?.focus()
        }
      }}
    >
      <Brand />
      <Button
        className="navigation-toggle"
        ref={toggle}
        aria-expanded={open}
        aria-controls="member-navigation"
        onClick={() => setOpen((value) => !value)}
      >
        <svg
          viewBox="0 0 24 24"
          width="20"
          height="20"
          fill="none"
          stroke="currentColor"
          strokeWidth="1.7"
          aria-hidden="true"
        >
          <path d={open ? 'm6 6 12 12M6 18 18 6' : 'M4 6h16M4 12h16M4 18h16'} />
        </svg>
        {open ? 'Đóng menu' : 'Mở menu'}
      </Button>
      <nav
        id="member-navigation"
        aria-label="Điều hướng chính"
        className={open ? 'navigation-open' : ''}
      >
        <NavLink to="/learn">Góc học tập</NavLink>
        <NavLink to="/account">Tài khoản</NavLink>
        {admin && <NavLink to="/admin/users">Quản lý tài khoản</NavLink>}
        {editorial && <NavLink to="/admin/courses">Biên soạn nội dung</NavLink>}
        <Button className="logout-button" onClick={onLogout} busy={busy}>
          {busy ? 'Đang đăng xuất…' : 'Đăng xuất'}
        </Button>
      </nav>
    </header>
  )
}
