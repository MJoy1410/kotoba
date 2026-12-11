import { lazy, Suspense, useState } from 'react'
import { Button } from '../../shared/ui/Button'
import { EmptyState, LoadingState } from '../../shared/ui/Feedback'
import { useLearningRead } from '../lessons/learning-api'
import { LearningError } from '../lessons/LearningFeedback'
import { readLearningMedia } from './learning-media'
import { LearningAudioPlayer } from './LearningAudioPlayer'
import './learning-media.css'

const LearningPdfViewer = lazy(() => import('./LearningPdfViewer').then(m => ({ default: m.LearningPdfViewer })))

export function LessonMediaPanel({ lessonId, kanji = false }: { lessonId: string; kanji?: boolean }) {
  const resource = useLearningRead(`${kanji ? 'kanji-lessons' : 'lessons'}/${lessonId}/media`, readLearningMedia)
  const [audioId, setAudioId] = useState<string | null>(null)
  const [documentId, setDocumentId] = useState<string | null>(null)
  const data = resource.data
  const audio = data?.audio.find(a => a.id === audioId), document = data?.documents.find(d => d.id === documentId)
  return <div className="lesson-media-panel">
    {resource.loading && <LoadingState>Đang tải danh sách học liệu…</LoadingState>}
    {resource.error && <LearningError error={resource.error} status={resource.status} retry={resource.reload} />}
    {data && !data.audio.length && !data.documents.length && <EmptyState title="Bài chưa có học liệu đính kèm">Bạn vẫn có thể học nội dung của bài. PDF và audio sẽ xuất hiện khi được người biên soạn gắn vào bài.</EmptyState>}
    {data && !kanji && data.audio.length > 0 && <section aria-label="Nghe theo bài"><h2>Nghe theo bài</h2><p>Chọn track để nghe. Bạn có thể tua, đổi tốc độ hoặc lặp lại khi luyện nghe.</p><ul className="learning-media-list">{data.audio.map(a => <li key={a.id}><Button aria-pressed={audioId === a.id} onClick={() => setAudioId(a.id)}>{a.title}</Button></li>)}</ul>
      {audio && <LearningAudioPlayer key={`${resource.identity}:${audio.id}`} track={audio} />}</section>}
    {data && data.documents.length > 0 && <section aria-label="Tài liệu PDF của bài"><h2>Tài liệu PDF</h2><ul className="learning-media-list">{data.documents.map(d => <li key={d.id}><Button aria-pressed={documentId === d.id} onClick={() => setDocumentId(d.id)}>Mở PDF: {d.title}</Button></li>)}</ul>
      {document && <Suspense fallback={<LoadingState>Đang mở trình xem PDF…</LoadingState>}><LearningPdfViewer key={`${resource.identity}:${document.id}`} document={document} /></Suspense>}</section>}
  </div>
}
