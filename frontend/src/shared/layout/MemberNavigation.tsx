import { useRef, useState } from 'react'
import { Link, NavLink, useLocation } from 'react-router-dom'
import { Brand } from '../ui/Brand'
import { Button } from '../ui/Button'
import { StudyIcon } from './StudyIcon'

export function MemberNavigation({
  admin,
  editorial,
  busy,
  onLogout,
  playful = false,
}: {
  admin: boolean
  editorial: boolean
  busy: boolean
  onLogout: () => void
  playful?: boolean
}) {
  const { pathname, hash } = useLocation()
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
        {playful ? <>
          <Link to="/learn" aria-current={pathname === '/learn' && !hash ? 'page' : undefined}><StudyIcon name="home" />Góc học tập</Link>
          <Link to="/learn#courses" aria-current={pathname.startsWith('/learn/') || hash === '#courses' ? 'page' : undefined}><StudyIcon name="book" />Bài học</Link>
          <div className="study-coming" aria-label="Các mục sắp có">
            <span aria-disabled="true"><StudyIcon name="kanji" />Kanji <small>Sắp có</small></span>
            <span aria-disabled="true"><StudyIcon name="review" />Ôn tập <small>Sắp có</small></span>
            <span aria-disabled="true"><StudyIcon name="listen" />Luyện nghe <small>Sắp có</small></span>
            <span aria-disabled="true"><StudyIcon name="spark" />Trợ lý AI <small>Sắp có</small></span>
          </div>
        </> : <NavLink to="/learn">Góc học tập</NavLink>}
        {!playful && <NavLink to="/account">Tài khoản</NavLink>}
        {admin && <NavLink to="/admin/users">{playful && <StudyIcon name="user" />}Quản lý tài khoản</NavLink>}
        {editorial && <NavLink to="/admin/courses">{playful && <StudyIcon name="edit" />}Biên soạn nội dung</NavLink>}
        {!playful && <Button className="logout-button" onClick={onLogout} busy={busy}>
          {playful && <StudyIcon name="logout" />}{busy ? 'Đang đăng xuất…' : 'Đăng xuất'}
        </Button>}
      </nav>
      {playful && <div className="study-sidebar-note"><div className="sidebar-fuji" aria-hidden="true" /><p lang="ja">一歩ずつ。</p><p>Từng chút một,<br />tiếng Nhật gần hơn.</p></div>}
    </header>
  )
}
