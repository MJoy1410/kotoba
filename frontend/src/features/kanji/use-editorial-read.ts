import { useEffect, useState } from 'react'
import { useAuth } from '../auth/use-auth'
import { authSession } from '../auth/auth-session'

export function useEditorialRead<T>(path: string, read: (v: unknown) => T) {
  const { user } = useAuth()
  const allowed = !!user?.permissions.includes('content.draft.write')
  const [reload, setReload] = useState(0)
  const [result, setResult] = useState<{ key: string; data?: T; error?: string }>({ key: '' })
  const key = JSON.stringify([path, reload, user?.id])
  useEffect(() => {
    if (!allowed) return
    let active = true
    void authSession.curriculumRequest(path).then(read).then(data => { if (active) setResult({ key, data }) })
      .catch(e => { if (active) setResult({ key, error: e instanceof Error ? e.message : 'Chưa tải được dữ liệu.' }) })
    return () => { active = false }
  }, [allowed, key, path, read])
  return { allowed, loading: allowed && key !== result.key, data: allowed && key === result.key ? result.data : undefined,
    error: key === result.key ? result.error : undefined, reload: () => setReload(x => x + 1) }
}
