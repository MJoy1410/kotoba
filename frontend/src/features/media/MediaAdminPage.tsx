import { useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { useAuth } from '../auth/use-auth'
import { authSession } from '../auth/auth-session'
import { AuthError } from '../auth/types'
import { MediaUploadFields } from './MediaUploadFields'
import { Button } from '../../shared/ui/Button'
import { Feedback, LoadingState } from '../../shared/ui/Feedback'
import { MutationDialog } from '../curriculum/MutationDialog'
import { useEditorialRead } from '../kanji/use-editorial-read'
import type { ContentRow } from '../curriculum/types'
import { MediaPreviewDialog } from './MediaPreviewDialog'
import type { MediaPreview } from './MediaPreviewDialog'
import type { LearningAsset, LearningAudio, LearningDocument } from './learning-media'
import './learning-media.css'
import './media.css'
import '../curriculum/curriculum.css'
import '../curriculum/lesson-content.css'

interface Asset { id: string; kind: 'Pdf' | 'Audio' | 'ImportFile'; originalName: string; byteSize: number; contentType?: string }
interface Document { id?: string; asset: Asset; title: string; pageStart: number | null; pageEnd: number | null; sortOrder: number }
interface Audio { id?: string; asset: Asset; title: string; transcriptJa: string | null; translationVi: string | null; sortOrder: number }
function previewAsset(a: Asset, kind: 'Pdf' | 'Audio'): LearningAsset { return { ...a, kind, contentType: a.contentType ?? (kind === 'Pdf' ? 'application/pdf' : 'audio/mpeg') } }
function previewDocument(d: Document): LearningDocument { return { ...d, id: d.id ?? d.asset.id, asset: previewAsset(d.asset, 'Pdf') } }
function previewAudio(a: Audio): LearningAudio { return { ...a, id: a.id ?? a.asset.id, asset: previewAsset(a.asset, 'Audio') } }
interface Content { version: string; documents: Document[]; audio: Audio[] }
interface Catalog { items: Asset[]; page: number; pageSize: number; total: number }
function readMedia(value: unknown): Content {
  const v = value as Content
  if (!v || typeof v.version !== 'string' || !Array.isArray(v.documents) || !Array.isArray(v.audio)) throw new Error('Chưa đọc được học liệu.')
  return v
}
function readCatalog(value: unknown): Catalog {
  const v = value as Catalog
  if (!v || !Array.isArray(v.items) || !Number.isInteger(v.total)) throw new Error('Chưa đọc được thư viện file.')
  return v
}
function readParent(value: unknown): ContentRow {
  const v = (value as { lesson?: ContentRow })?.lesson
  if (!v || typeof v.title !== 'string') throw new Error('Chưa đọc được bài học.')
  return v
}

export function MediaAdminPage({ kanji = false }: { kanji?: boolean }) {
  const { lessonId } = useParams()
  const { user } = useAuth()
  const prefix = kanji ? 'kanji-lessons' : 'lessons'
  const path = `admin/${prefix}/${lessonId}/media`
  const parent = useEditorialRead(`admin/${prefix}/${lessonId}${kanji ? '' : '/content'}`, readParent)
  const content = useEditorialRead(path, readMedia)
  const [page, setPage] = useState(1)
  const library = useEditorialRead(`admin/media?page=${page}&pageSize=20${kanji ? '&kind=Pdf' : ''}`, readCatalog)
  const [dialog, setDialog] = useState<'upload' | 'attach' | null>(null)
  const [blocked, setBlocked] = useState(false)
  const [notice, setNotice] = useState('')
  const [preview, setPreview] = useState<MediaPreview | null>(null)
  if (!content.allowed || !user?.permissions.includes('media.upload')) return <section><h1>Bạn không có quyền quản lý học liệu</h1><Link to="/learn">Về góc học tập</Link></section>
  const editable = !!parent.data && !parent.data.archivedAt && (parent.data.status === 'Draft' || user.roles.includes('Admin'))
  function reload() { setDialog(null); setPreview(null); setBlocked(false); content.reload(); parent.reload(); library.reload() }
  return <section className="curriculum media-workspace">
    <Link to={`/admin/${prefix}/${lessonId}/content`}>Về nội dung bài</Link>
    <div className="content-heading"><div><h1>Học liệu · {parent.data?.title ?? 'Bài học'}</h1><p>{kanji ? 'Tải PDF lên thư viện, sau đó gắn vào bài kanji.' : 'Tải file lên thư viện, sau đó gắn PDF hoặc audio vào bài.'}</p></div><Button onClick={reload}>Tải lại học liệu</Button></div>
    {notice && <Feedback>{notice}</Feedback>}{blocked && <Feedback kind="error">Kết quả lưu chưa được xác nhận hoặc nội dung đã đổi. Tải lại học liệu trước khi sửa tiếp.</Feedback>}
    {(content.loading || parent.loading) && <LoadingState />}{(content.error || parent.error) && <Feedback kind="error">{content.error || parent.error}</Feedback>}
    {!editable && parent.data && <Feedback>Chỉ Admin sửa học liệu của bài đã xuất bản; bài lưu trữ không thể sửa.</Feedback>}
    <div className="content-actions"><Button variant="primary" disabled={blocked} onClick={() => setDialog('upload')}>Tải file lên</Button><Button disabled={!editable || blocked || !content.data} onClick={() => setDialog('attach')}>Gắn và sắp học liệu</Button></div>
    <h2>PDF của bài ({content.data?.documents.length ?? 0})</h2>
    <ul className="content-list">{content.data?.documents.map((d, i) => <li key={i}><div><h3>{d.title}</h3><p>{d.asset.originalName} · {d.pageStart ? `Trang PDF ${d.pageStart}–${d.pageEnd}` : 'Toàn bộ tài liệu'}</p></div><Button onClick={() => setPreview({ document: previewDocument(d) })} aria-label={`Xem PDF: ${d.title}`}>Xem PDF</Button></li>)}</ul>
    {!kanji && <><h2>Audio của bài ({content.data?.audio.length ?? 0})</h2><ul className="content-list">{content.data?.audio.map((a, i) => <li key={i}><div><h3>{a.title}</h3><p>{a.asset.originalName}</p><p>{a.transcriptJa ? 'Đã nhập transcript' : 'Chưa có transcript'}</p></div><Button onClick={() => setPreview({ audio: previewAudio(a) })} aria-label={`Nghe thử: ${a.title}`}>Nghe thử</Button></li>)}</ul></>}
    {preview && <MediaPreviewDialog preview={preview} onClose={() => setPreview(null)} />}
    <h2>Thư viện file bạn được quản lý</h2><p>File vừa tải chưa tự xuất hiện với người học. File CSV chỉ lưu nguồn để chuẩn bị nhập dữ liệu.</p>
    {library.loading && <LoadingState />}{library.error && <Feedback kind="error">{library.error}</Feedback>}
    <ul className="content-list">{library.data?.items.map(a => <li key={a.id}><span>{a.originalName} · {a.kind} · {(a.byteSize / 1024 / 1024).toFixed(2)} MB</span>{a.kind === 'Pdf' && <Button onClick={() => setPreview({ document: previewDocument({ asset: a, title: a.originalName, pageStart: null, pageEnd: null, sortOrder: 0 }) })} aria-label={`Xem PDF: ${a.originalName}`}>Xem PDF</Button>}{a.kind === 'Audio' && <Button onClick={() => setPreview({ audio: previewAudio({ asset: a, title: a.originalName, transcriptJa: null, translationVi: null, sortOrder: 0 }) })} aria-label={`Nghe thử: ${a.originalName}`}>Nghe thử</Button>}</li>)}</ul>
    {library.data && <nav className="content-pagination" aria-label="Phân trang file"><Button disabled={page <= 1 || library.loading} onClick={() => setPage(p => p - 1)}>Trang trước</Button><span>Trang {page} · {library.data.total} file</span><Button disabled={page * 20 >= library.data.total || library.loading} onClick={() => setPage(p => p + 1)}>Trang sau</Button></nav>}
    {dialog === 'upload' && <MutationDialog title="Tải file học liệu" saveLabel="Tải file" onClose={() => setDialog(null)} onUncertain={() => setBlocked(true)} onSaved={() => { reload(); setNotice('Đã tải file. Chọn Gắn và sắp học liệu để đưa file vào bài.') }} onSave={async form => {
      const file = form.get('file') as File | null
      const max = form.get('kind') === 'ImportFile' ? 2 : 50
      if (!file?.size || file.size > max * 1024 * 1024) throw new Error(`Chọn file không rỗng, tối đa ${max} MB.`)
      try { return await authSession.curriculumRequest('admin/media', 'POST', form) }
      catch (error) { if (!(error instanceof AuthError)) throw new AuthError('Chưa xác nhận được kết quả tải file. Hãy tải lại học liệu trước khi thử tiếp.'); throw error }
    }}><MediaUploadFields /></MutationDialog>}
    {dialog === 'attach' && content.data && <MediaEditor key={content.data.version} kanji={kanji} content={content.data} path={path} onClose={() => setDialog(null)} onUncertain={() => setBlocked(true)} onSaved={() => { reload(); setNotice('Đã lưu học liệu của bài.') }} />}
  </section>
}

function MediaEditor({ content, kanji, path, onClose, onUncertain, onSaved }: { content: Content; kanji: boolean; path: string; onClose: () => void; onUncertain: () => void; onSaved: () => void }) {
  const [documents, setDocuments] = useState(content.documents)
  const [audio, setAudio] = useState(content.audio)
  const [page, setPage] = useState(1)
  const catalog = useEditorialRead(`admin/media?page=${page}&pageSize=20${kanji ? '&kind=Pdf' : ''}`, readCatalog)
  function changeDocument(index: number, patch: Partial<Document>) { setDocuments(all => all.map((d, i) => i === index ? { ...d, ...patch } : d)) }
  function changeAudio(index: number, patch: Partial<Audio>) { setAudio(all => all.map((a, i) => i === index ? { ...a, ...patch } : a)) }
  return <MutationDialog title="Gắn và sắp học liệu" onClose={onClose} onUncertain={onUncertain} onSaved={onSaved} onSave={() => authSession.curriculumRequest(path, 'PUT', { version: content.version, documents: documents.map((d, sortOrder) => ({ assetId: d.asset.id, title: d.title, pageStart: d.pageStart, pageEnd: d.pageEnd, sortOrder })), audio: audio.map((a, sortOrder) => ({ assetId: a.asset.id, title: a.title, transcriptJa: a.transcriptJa, translationVi: a.translationVi, sortOrder })) })}>
    <p>Chọn file bên dưới để thêm. Bỏ liên kết không xóa file trong thư viện. Trang PDF là số trang vật lý, bắt đầu từ 1.</p>
    <h3>PDF ({documents.length})</h3>{documents.map((d, i) => <section className="media-editor-item" key={i}><h4>PDF {i + 1}: {d.asset.originalName}</h4><label>Tên PDF {i + 1}<input value={d.title} required maxLength={200} onChange={e => changeDocument(i, { title: e.target.value })} /></label><div className="media-page-range"><label>Trang bắt đầu PDF {i + 1}<input type="number" min={1} max={1000000} value={d.pageStart ?? ''} onChange={e => changeDocument(i, { pageStart: e.target.value ? Number(e.target.value) : null })} /></label><label>Trang kết thúc PDF {i + 1}<input type="number" min={d.pageStart ?? 1} max={1000000} value={d.pageEnd ?? ''} onChange={e => changeDocument(i, { pageEnd: e.target.value ? Number(e.target.value) : null })} /></label></div><div className="content-actions"><Button disabled={i === 0} onClick={() => setDocuments(all => { const next = [...all]; [next[i - 1], next[i]] = [next[i], next[i - 1]]; return next })}>Đưa PDF {i + 1} lên</Button><Button onClick={() => setDocuments(all => all.filter((_, at) => at !== i))}>Bỏ PDF {i + 1}</Button></div></section>)}
    {!kanji && <><h3>Audio ({audio.length})</h3>{audio.map((a, i) => <section className="media-editor-item" key={i}><h4>Audio {i + 1}: {a.asset.originalName}</h4><label>Tên audio {i + 1}<input value={a.title} required maxLength={200} onChange={e => changeAudio(i, { title: e.target.value })} /></label><label>Transcript Nhật {i + 1} (tùy chọn)<textarea lang="ja" value={a.transcriptJa ?? ''} maxLength={20000} onChange={e => changeAudio(i, { transcriptJa: e.target.value || null })} /></label><label>Bản dịch audio {i + 1} (tùy chọn)<textarea value={a.translationVi ?? ''} maxLength={20000} onChange={e => changeAudio(i, { translationVi: e.target.value || null })} /></label><div className="content-actions"><Button disabled={i === 0} onClick={() => setAudio(all => { const next = [...all]; [next[i - 1], next[i]] = [next[i], next[i - 1]]; return next })}>Đưa audio {i + 1} lên</Button><Button onClick={() => setAudio(all => all.filter((_, at) => at !== i))}>Bỏ audio {i + 1}</Button></div></section>)}</>}
    <h3>Chọn file từ thư viện</h3>{catalog.loading && <LoadingState />}{catalog.error && <Feedback kind="error">{catalog.error}</Feedback>}
    <ul className="media-file-picker">{catalog.data?.items.filter(a => a.kind !== 'ImportFile' && (!kanji || a.kind === 'Pdf')).map(a => <li key={a.id}><Button disabled={a.kind === 'Pdf' ? documents.length >= 20 : audio.length >= 50} onClick={() => a.kind === 'Pdf' ? setDocuments(all => [...all, { asset: a, title: a.originalName, pageStart: null, pageEnd: null, sortOrder: all.length }]) : setAudio(all => [...all, { asset: a, title: a.originalName, transcriptJa: null, translationVi: null, sortOrder: all.length }])}>Thêm {a.originalName}</Button></li>)}</ul>
    {catalog.data && <div className="content-actions"><Button disabled={page <= 1 || catalog.loading} onClick={() => setPage(p => p - 1)}>File trang trước</Button><span>Trang {page}</span><Button disabled={page * 20 >= catalog.data.total || catalog.loading} onClick={() => setPage(p => p + 1)}>File trang sau</Button></div>}
  </MutationDialog>
}
