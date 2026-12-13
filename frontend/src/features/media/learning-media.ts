import { useEffect, useState } from 'react'
import { authSession } from '../auth/auth-session'
import { useAuth } from '../auth/use-auth'
import { apiOrigin } from '../auth/api'

export interface LearningAsset { id: string; kind: 'Pdf' | 'Audio'; originalName: string; contentType: string; byteSize: number }
export interface LearningDocument { id: string; asset: LearningAsset; title: string; pageStart: number | null; pageEnd: number | null; sortOrder: number }
export interface LearningAudio { id: string; asset: LearningAsset; title: string; transcriptJa: string | null; translationVi: string | null; sortOrder: number }
export interface LearningMedia { version: string; documents: LearningDocument[]; audio: LearningAudio[] }
const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i
export function readLearningMedia(value: unknown): LearningMedia {
  const v = value as LearningMedia
  if (!v || !uuid.test(v.version) || !Array.isArray(v.documents) || v.documents.length > 20 || !Array.isArray(v.audio) || v.audio.length > 50) throw new Error('Học liệu nhận được chưa hợp lệ.')
  for (const item of [...v.documents, ...v.audio]) if (!item || !uuid.test(item.id) || !item.title?.trim() || !item.asset || !uuid.test(item.asset.id)) throw new Error('Học liệu nhận được chưa hợp lệ.')
  for (const d of v.documents) if (d.asset.kind !== 'Pdf' || (d.pageStart === null) !== (d.pageEnd === null) || d.pageStart !== null && (!Number.isInteger(d.pageStart) || !Number.isInteger(d.pageEnd) || d.pageStart < 1 || d.pageEnd! < d.pageStart)) throw new Error('Khoảng trang PDF chưa hợp lệ.')
  for (const a of v.audio) if (a.asset.kind !== 'Audio' || a.transcriptJa !== null && typeof a.transcriptJa !== 'string' || a.translationVi !== null && typeof a.translationVi !== 'string') throw new Error('Audio nhận được chưa hợp lệ.')
  return v
}

export function useMediaAccess(assetId: string, editorial = false) {
  const { user } = useAuth()
  const userId = user?.id
  const [retry, setRetry] = useState(0)
  const prefix = editorial ? 'admin/media' : 'media'
  const key = JSON.stringify([assetId, editorial, user?.id, retry])
  const [result, setResult] = useState<{ key: string; error?: string }>({ key: '' })
  useEffect(() => {
    if (!userId) return
    let active = true, refreshing = false, failed = false
    async function renew() {
      if (refreshing) return
      refreshing = true
      try { await authSession.curriculumRequest(`${prefix}/${assetId}/access`, 'POST', {}); if (active) setResult({ key }) }
      catch (error) { failed = true; if (active) setResult({ key, error: error instanceof Error ? error.message : 'Chưa mở được học liệu.' }) }
      finally { refreshing = false }
    }
    void renew()
    const timer = window.setInterval(() => { if (active && !failed) void renew() }, 60000)
    return () => { active = false; window.clearInterval(timer) }
  }, [assetId, key, userId, prefix])
  return { ready: result.key === key && !result.error, error: result.key === key ? result.error : undefined, url: `${apiOrigin}/api/${prefix}/${assetId}/content`, retry: () => setRetry(x => x + 1) }
}
