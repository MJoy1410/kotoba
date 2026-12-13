import { useRef, useState } from 'react'
import { Link, NavLink, useLocation } from 'react-router-dom'
import { Brand } from '../ui/Brand'
import { Button } from '../ui/Button'
import { StudyIcon } from './StudyIcon'

export function MemberNavigation({
  admin,
  editorial,
  knowledgeWrite = false,
  workspace = false,
}: {
  admin: boolean
  editorial: boolean
  knowledgeWrite?: boolean
  workspace?: boolean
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
        aria-label={workspace ? 'Điều hướng quản trị' : 'Điều hướng chính'}
        className={open ? 'navigation-open' : ''}
      >
        {workspace ? <>
          <span className="workspace-nav-label">Biên soạn & quản lý</span>
          {admin && <NavLink to="/admin/users"><StudyIcon name="user" />Quản lý tài khoản</NavLink>}
          {editorial && <><Link to="/admin/courses" aria-current={pathname.startsWith('/admin/courses') || pathname.startsWith('/admin/lessons') ? 'page' : undefined}><StudyIcon name="book" />Khóa học và bài học</Link><NavLink to="/admin/vocabulary"><StudyIcon name="book" />Thư viện từ vựng</NavLink><NavLink to="/admin/kanji"><StudyIcon name="kanji" />Thư viện kanji</NavLink></>}{knowledgeWrite && <NavLink to="/admin/ai/knowledge"><StudyIcon name="spark" />Kho tri thức AI</NavLink>}
          <Link className="workspace-back" to="/learn"><StudyIcon name="home" />Về góc học tập</Link>
        </> : <>
          <Link to="/learn" aria-current={pathname === '/learn' && !hash ? 'page' : undefined}><StudyIcon name="home" />Góc học tập</Link>
          <Link to="/learn#courses" aria-current={pathname.startsWith('/learn/') && !pathname.startsWith('/learn/kanji') && !pathname.startsWith('/learn/jlpt') || hash === '#courses' ? 'page' : undefined}><StudyIcon name="book" />Bài học</Link>
          <NavLink to="/learn/kanji"><StudyIcon name="kanji" />Kanji</NavLink>
          <NavLink to="/learn/jlpt"><StudyIcon name="exam" />Luyện thi JLPT</NavLink>
          <NavLink to="/ai" end><StudyIcon name="spark" />Trợ lý AI</NavLink>
          <NavLink to="/ai/kaiwa"><StudyIcon name="listen" />Luyện nói</NavLink>
          <NavLink to="/ai/keys"><StudyIcon name="user" />Khóa AI</NavLink>
          <div className="study-coming" aria-label="Các mục sắp có">

            <span aria-disabled="true"><StudyIcon name="review" />Ôn tập <small>Sắp có</small></span>
            <span aria-disabled="true"><StudyIcon name="listen" />Luyện nghe <small>Sắp có</small></span>
          </div>
          {admin && <NavLink to="/admin/users"><StudyIcon name="user" />Quản lý tài khoản</NavLink>}
          {editorial && <NavLink to="/admin/courses"><StudyIcon name="edit" />Biên soạn nội dung</NavLink>}
          {knowledgeWrite && <NavLink to="/admin/ai/knowledge"><StudyIcon name="spark" />Kho tri thức AI</NavLink>}
        </>}
      </nav>
      <div className="study-sidebar-note"><div className="sidebar-fuji" aria-hidden="true" /><p lang="ja">一歩ずつ。</p><p>{workspace ? <>Chăm chút từng bài,<br />gửi thêm một điều hay.</> : <>Từng chút một,<br />tiếng Nhật gần hơn.</>}</p></div>
    </header>
  )
}
