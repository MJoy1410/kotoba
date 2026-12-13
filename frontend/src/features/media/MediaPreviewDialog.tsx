import { lazy, Suspense, useEffect, useRef } from 'react'
import { Button } from '../../shared/ui/Button'
import { LoadingState } from '../../shared/ui/Feedback'
import { LearningAudioPlayer } from './LearningAudioPlayer'
import type { LearningAudio, LearningDocument } from './learning-media'
const LearningPdfViewer = lazy(() => import('./LearningPdfViewer').then(m => ({ default: m.LearningPdfViewer })))
export type MediaPreview = { document: LearningDocument } | { audio: LearningAudio }
export function MediaPreviewDialog({ preview, onClose }: { preview: MediaPreview; onClose: () => void }) {
  const ref = useRef<HTMLDialogElement>(null)
  useEffect(() => {
    const previous = document.activeElement as HTMLElement | null, dialog = ref.current
    dialog?.showModal()
    return () => { dialog?.close(); previous?.focus() }
  }, [])
  return <dialog ref={ref} className="content-dialog media-preview-dialog" aria-labelledby="media-preview-title" onCancel={e => { e.preventDefault(); onClose() }}><div className="media-preview-header"><h2 id="media-preview-title">Xem trước học liệu</h2><Button onClick={onClose}>Đóng xem trước</Button></div>{'document' in preview ? <Suspense fallback={<LoadingState>Đang mở PDF…</LoadingState>}><LearningPdfViewer key={`pdf:${preview.document.id}`} document={preview.document} editorial /></Suspense> : <LearningAudioPlayer key={`audio:${preview.audio.id}`} track={preview.audio} editorial />}</dialog>
}
