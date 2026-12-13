import { createPortal } from 'react-dom'
import { PercentBar } from './CourseProgress'
import { readCourseProgress } from './course-progress-types'
import type { CourseProgressData } from './course-progress-types'
import { useEffect, useRef, useState } from 'react'
import { authSession } from '../auth/auth-session'
import { AuthError } from '../auth/types'
import { Button } from '../../shared/ui/Button'
import { useLearningRead } from './learning-api'
import './personal-learning.css'

type Progress = { startedAt: string; lastStudiedAt: string; lastSection: string | null; completedAt: string | null; version: string }
type Note = { body: string; createdAt: string; updatedAt: string; version: string }
type Section = { key: string; title: string; completed: boolean }
type Personal = { progress: Progress | null; note: Note | null; sections?: Section[]; percent?: number; course?: CourseProgressData }
const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i
const date = (v: unknown) => typeof v === 'string' && Number.isFinite(Date.parse(v))
function readProgress(value: unknown): Progress {
  const p = value as Progress
  if (!p || !uuid.test(p.version) || !date(p.startedAt) || !date(p.lastStudiedAt) || p.completedAt !== null && !date(p.completedAt)
    || ![null, 'words', 'grammar', 'media'].includes(p.lastSection)) throw new Error('Chưa đọc được tiến độ. Hãy tải lại.')
  return p
}
function readNote(value: unknown): Note {
  const n = value as Note
  if (!n || typeof n.body !== 'string' || n.body.length > 10000 || !uuid.test(n.version) || !date(n.createdAt) || !date(n.updatedAt)) throw new Error('Chưa đọc được ghi chú. Hãy tải lại.')
  return n
}
function readPersonal(value: unknown): Personal {
  const p = value as Personal
  if (!p || !('progress' in p) || !('note' in p)) throw new Error('Chưa tải được dữ liệu cá nhân.')
  if (p.sections !== undefined && (!Array.isArray(p.sections) || p.sections.length > 8 || p.sections.some(s => !s || typeof s.key !== 'string' || typeof s.title !== 'string' || typeof s.completed !== 'boolean'))) throw new Error('Chưa đọc được tiến độ từng phần.')
  if (p.percent !== undefined && (!Number.isFinite(p.percent) || p.percent < 0 || p.percent > 100)) throw new Error('Chưa đọc được phần trăm tiến độ.')
  return { progress: p.progress === null ? null : readProgress(p.progress), note: p.note === null ? null : readNote(p.note), sections: p.sections, percent: p.percent, course: p.course ? readCourseProgress(p.course) : undefined }
}

export function PersonalLearning({ lessonId, kanji = false, section = 'words', onResume }: { lessonId: string; kanji?: boolean; section?: string; onResume?: (section: string) => void }) {
  const path = `${kanji ? 'kanji-lessons' : 'lessons'}/${lessonId}`
  const r = useLearningRead(`${path}/personal`, readPersonal)
  return <aside className="personal-learning" aria-label="Học tập cá nhân">
    {r.loading && <p role="status">Đang tải tiến độ cá nhân…</p>}
    {r.error && <><p role="alert">Không tải được tiến độ và ghi chú: {r.error}</p><Button onClick={r.reload}>Thử tải lại</Button></>}
    {r.data && <PersonalEditor key={r.identity} initial={r.data} path={path} kanji={kanji} section={section} onResume={onResume} />}
  </aside>
}

function PersonalEditor({ initial, path, kanji, section, onResume }: { initial: Personal; path: string; kanji: boolean; section: string; onResume?: (section: string) => void }) {
  const [progress, setProgress] = useState(initial.progress)
  const [snapshot, setSnapshot] = useState(initial)
  const [pendingSection, setPendingSection] = useState<{ key: string; completed: boolean } | null>(null)
  const [busy, setBusy] = useState(false)
  const [progressError, setProgressError] = useState('')
  const mounted = useRef(false)
  const observedSection = useRef(section)
  const progressFlight = useRef(false)
  useEffect(() => { mounted.current = true; return () => { mounted.current = false } }, [])

  async function study(action: 'study' | 'complete' | 'reopen' | 'section', resume = false, target?: Section) {
    if (busy || progressFlight.current) return
    progressFlight.current = true
    setBusy(true); setProgressError('')
    if (target) setPendingSection({ key: target.key, completed: !target.completed })
    const nextSection = resume ? progress?.lastSection ?? section : section
    try {
      const saved = readProgress(await authSession.curriculumRequest(`${path}/progress`, 'PUT', { version: progress?.version ?? null, action, lastSection: kanji ? null : nextSection, section: target?.key, completed: target ? !target.completed : undefined }))
      if (mounted.current) { setProgress(saved); if (resume && saved.lastSection) onResume?.(saved.lastSection) }
      if (action !== 'study') {
        const latest = readPersonal(await authSession.curriculumRequest(`${path}/personal`))
        if (mounted.current) { setProgress(latest.progress); setSnapshot(latest) }
      }
    } catch (e) {
      if (mounted.current) setProgressError(e instanceof AuthError && e.status === 409
        ? 'Tiến độ đã thay đổi ở tab khác. Tải lại tiến độ trước khi lưu tiếp.' : 'Chưa xác nhận được tiến độ đã lưu. Tải lại để kiểm tra rồi thử tiếp.')
    } finally { progressFlight.current = false; if (mounted.current) { setBusy(false); setPendingSection(null) } }
  }
  // Remember sections only after an explicit start; never clear completion on study.
  useEffect(() => {
    if (kanji || !progress || observedSection.current === section || busy || progressError) return
    const timer = window.setTimeout(() => {
      if (progressFlight.current) return
      progressFlight.current = true; setBusy(true)
      void authSession.curriculumRequest(`${path}/progress`, 'PUT', { version: progress.version, action: 'study', lastSection: section }).then(readProgress)
        .then(saved => { if (mounted.current) { observedSection.current = section; setProgress(saved) } })
        .catch(() => { if (mounted.current) setProgressError('Chưa lưu được vị trí học. Tải lại tiến độ để kiểm tra.') })
        .finally(() => { progressFlight.current = false; if (mounted.current) setBusy(false) })
    }, 500)
    return () => window.clearTimeout(timer)
  }, [kanji, progress, section, busy, progressError, path])

  async function reloadProgress() {
    setBusy(true)
    try { const p = readPersonal(await authSession.curriculumRequest(`${path}/personal`)); if (mounted.current) { setProgress(p.progress); setSnapshot(p); setProgressError('') } }
    catch { if (mounted.current) setProgressError('Chưa tải được tiến độ. Hãy thử lại khi có kết nối.') }
    finally { if (mounted.current) setBusy(false) }
  }
  return <>
    <div className="personal-progress">
      <div className="personal-progress-meter"><PercentBar label="Tiến độ bài học" percent={snapshot.percent ?? (progress?.completedAt ? 100 : 0)} /><p role="status"><span>{!progress ? 'Chưa bắt đầu' : progress.completedAt ? 'Đã hoàn thành' : 'Đang học'}</span>{snapshot.sections?.length ? ` · ${snapshot.sections.filter(s => s.completed).length}/${snapshot.sections.length} phần` : ''}</p></div>
      <div className="personal-actions">
        <Button variant="secondary" busy={busy} disabled={!!progressError} onClick={() => void study('study', true)}>{progress ? 'Tiếp tục học' : 'Bắt đầu học'}</Button>
        {progress && <Button busy={busy} disabled={!!progressError} onClick={() => void study(progress.completedAt ? 'reopen' : 'complete')}>{progress.completedAt ? 'Bỏ đánh dấu hoàn thành' : 'Đánh dấu hoàn thành'}</Button>}
      </div>
    </div>
    {!!snapshot.sections?.length && <fieldset className="lesson-section-progress" aria-busy={busy} disabled={busy || !!progressError}><legend className="sr-only">Đánh dấu các phần đã học</legend><div>{snapshot.sections.map(item => {
      const checked = pendingSection?.key === item.key ? pendingSection.completed : item.completed
      return <label key={item.key}><input type="checkbox" checked={checked} onChange={() => void study('section', false, item)} /><span className="section-tick" aria-hidden="true">{checked ? '✓' : ''}</span><span>{item.title}</span></label>
    })}</div></fieldset>}
    {progressError && <div role="alert"><p>{progressError}</p><Button busy={busy} onClick={() => void reloadProgress()}>Tải lại tiến độ</Button></div>}
    <PersonalNote key={path} initial={initial.note} path={path} />
  </>
}

function PersonalNote({ initial, path }: { initial: Note | null; path: string }) {
  const [open, setOpen] = useState(false)
  const panel = useRef<HTMLDialogElement>(null)
  const toggle = useRef<HTMLButtonElement>(null)
  const field = useRef<HTMLTextAreaElement>(null)
  function close() { panel.current?.close(); setOpen(false); toggle.current?.focus() }
  function show() { panel.current?.show(); setOpen(true); field.current?.focus() }

  const [saved, setSaved] = useState(initial)
  const [body, setBody] = useState(initial?.body ?? '')
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const [reloading, setReloading] = useState(false)
  const mounted = useRef(false)
  const inFlight = useRef(false)
  const dirty = body !== (saved?.body ?? '')
  useEffect(() => { mounted.current = true; return () => { mounted.current = false } }, [])
  useEffect(() => {
    if (!dirty) return
    function leave(e: BeforeUnloadEvent) { e.preventDefault(); e.returnValue = '' }
    function link(e: MouseEvent) {
      const a = e.target instanceof Element ? e.target.closest('a[href]') : null
      if (a && !window.confirm('Ghi chú chưa lưu. Rời trang và bỏ phần thay đổi?')) { e.preventDefault(); e.stopPropagation() }
    }
    window.addEventListener('beforeunload', leave); document.addEventListener('click', link, true)
    return () => { window.removeEventListener('beforeunload', leave); document.removeEventListener('click', link, true) }
  }, [dirty])
  useEffect(() => {
    if (!dirty || saving || error || reloading) return
    const timer = window.setTimeout(() => {
      if (inFlight.current) return
      inFlight.current = true; setSaving(true)
      void authSession.curriculumRequest(`${path}/note`, 'PUT', { version: saved?.version ?? null, body }).then(readNote)
        .then(note => { if (mounted.current) setSaved(note) })
        .catch(e => { if (mounted.current) setError(e instanceof AuthError && e.status === 409
          ? 'Ghi chú đã được sửa ở tab khác. Bản đang gõ vẫn ở đây; hãy sao chép trước khi tải bản đã lưu.'
          : 'Chưa xác nhận được ghi chú đã lưu. Bản đang gõ vẫn ở đây. Thử lưu lại hoặc tải bản đã lưu để kiểm tra.') })
        .finally(() => { inFlight.current = false; if (mounted.current) setSaving(false) })
    }, 900)
    return () => window.clearTimeout(timer)
  }, [dirty, saving, error, reloading, path, body, saved])
  async function reload() {
    if (dirty && !window.confirm('Tải bản đã lưu sẽ bỏ phần ghi chú chưa lưu đang gõ. Bạn đã sao chép phần cần giữ?')) return
    setReloading(true)
    try {
      const p = readPersonal(await authSession.curriculumRequest(`${path}/personal`))
      if (mounted.current) { setSaved(p.note); setBody(p.note?.body ?? ''); setError('') }
    } catch { if (mounted.current) setError('Không tải được ghi chú. Phần đang gõ vẫn được giữ ở đây.') }
    finally { if (mounted.current) setReloading(false) }
  }
  return createPortal(<>
    <button ref={toggle} type="button" className={`note-fab${error ? ' has-error' : ''}`} aria-label={open ? 'Đóng ghi chú riêng' : 'Mở ghi chú riêng'} aria-expanded={open} aria-controls="personal-note-panel" title="Ghi chú riêng" onClick={() => open ? close() : show()}>
      <svg viewBox="0 0 24 24" width="24" height="24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="m15 5 4 4M4 20l4-1 12-12a2.8 2.8 0 0 0-4-4L4 15l-1 6Z"/><path d="M13 21h8"/></svg>
      {(dirty || error) && <span className="note-fab-dot" aria-hidden="true" />}
    </button>
    {!open && error && <span className="note-hidden-status" role="status">Ghi chú chưa lưu. Mở ghi chú riêng để thử lại.</span>}
    <dialog ref={panel} id="personal-note-panel" className="personal-note" aria-labelledby="personal-note-heading" onCancel={event => { event.preventDefault(); close() }} onKeyDown={event => { if (event.key === 'Escape') { event.preventDefault(); close() } }}>
    <div className="note-panel-heading"><div><h2 id="personal-note-heading">Ghi chú riêng</h2><p>Tự lưu · Chỉ mình bạn xem được</p></div><button type="button" className="note-panel-close" aria-label="Đóng bảng ghi chú" onClick={close}>×</button></div>
    <label htmlFor="personal-note-body">Ghi chú cho bài học</label>
    <textarea ref={field} id="personal-note-body" value={body} maxLength={10000} rows={5} onChange={e => setBody(e.target.value)} aria-describedby="personal-note-status" disabled={reloading} />
    <p id="personal-note-status" role="status" aria-live="polite">{saving ? 'Đang lưu ghi chú…' : error ? 'Ghi chú chưa lưu' : dirty ? 'Có thay đổi chưa lưu' : saved ? 'Đã lưu ghi chú' : 'Chưa có ghi chú'} · {body.length}/10000</p>
    {error && <p role="alert">{error}</p>}
    <div className="personal-actions">{error && <Button disabled={saving || reloading} onClick={() => setError('')}>Thử lưu lại</Button>}<Button disabled={saving || reloading} onClick={() => void reload()}>Tải bản đã lưu</Button></div>
  </dialog>
  </>, document.body)
}
