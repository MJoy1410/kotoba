import { useEffect, useRef } from 'react'
import { useLocation } from 'react-router-dom'

export function RouteFocus() {
  const { pathname } = useLocation()
  const previous = useRef(pathname)
  useEffect(() => {
    if (previous.current === pathname) return
    previous.current = pathname
    const frame = requestAnimationFrame(() =>
      document.getElementById('main')?.focus({ preventScroll: false }),
    )
    return () => cancelAnimationFrame(frame)
  }, [pathname])
  return null
}
