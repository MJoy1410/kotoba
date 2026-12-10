import { useEffect, useRef } from 'react'
import { Link } from 'react-router-dom'
import { Button } from '../ui/Button'
import { StudyIcon } from './StudyIcon'

export function AccountDropdown({ displayName, busy, onLogout }: { displayName?: string; busy: boolean; onLogout: () => void }) {
  const details = useRef<HTMLDetailsElement>(null)
  const trigger = useRef<HTMLElement>(null)
  useEffect(() => {
    function outside(event: Event) {
      if (event.target instanceof Node && !details.current?.contains(event.target) && details.current) details.current.open = false
    }
    document.addEventListener('pointerdown', outside)
    document.addEventListener('focusin', outside)
    return () => {
      document.removeEventListener('pointerdown', outside)
      document.removeEventListener('focusin', outside)
    }
  }, [])
  return <details ref={details} className="account-dropdown" onKeyDown={event => {
    if (event.key === 'Escape') { event.preventDefault(); if (details.current) details.current.open = false; trigger.current?.focus() }
  }}>
    <summary ref={trigger} aria-label="Menu tài khoản" title={displayName}>
      <span className="account-avatar" aria-hidden="true">{displayName?.slice(0, 1).toLocaleUpperCase('vi')}</span>
      <span className="account-trigger-name">{displayName}</span><svg viewBox="0 0 16 16" width="16" height="16" fill="none" stroke="currentColor" strokeWidth="1.7" aria-hidden="true"><path d="m4 6 4 4 4-4" /></svg>
    </summary>
    <div className="account-dropdown-panel"><p>{displayName}</p><Link to="/account"><StudyIcon name="user" />Tài khoản</Link><Button onClick={onLogout} busy={busy}><StudyIcon name="logout" />{busy ? 'Đang đăng xuất…' : 'Đăng xuất'}</Button></div>
  </details>
}
