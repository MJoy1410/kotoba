import { useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { authSession } from '../auth/auth-session'
import { AuthError } from '../auth/types'
import type { FieldErrors } from '../auth/types'
import { Button } from '../../shared/ui/Button'
import { Feedback } from '../../shared/ui/Feedback'
import type { ContentRow } from './types'
import { JLPT_LEVELS } from './jlpt-levels'

export function ContentEditor({ row, course, endpoint, action, courseKind = 'Japanese', onClose, onSaved, onUncertain }: {
  row: ContentRow | null; course: boolean; endpoint: string; action?: string; courseKind?: 'Japanese' | 'Kanji'
  onClose: () => void; onSaved: () => void; onUncertain: () => void
}) {
  const dialog = useRef<HTMLDialogElement>(null)
  const errorBox = useRef<HTMLDivElement>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [fields, setFields] = useState<FieldErrors>({})
  const [blocked, setBlocked] = useState(false)
  const label = action === 'publish' ? 'Xuất bản' : action === 'unpublish' ? 'Gỡ xuất bản' : action === 'archive' ? 'Lưu trữ' : row ? 'Lưu thay đổi' : course ? 'Tạo khóa học' : 'Tạo bài học'
  useEffect(() => {
    const previous = document.activeElement as HTMLElement | null
    const element = dialog.current
    element?.showModal()
    return () => { element?.close(); previous?.focus() }
  }, [])
  useEffect(() => { if (error) errorBox.current?.focus() }, [error])
  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (busy || blocked) return
    const data = new FormData(event.currentTarget)
    const body = action ? { version: row?.version } : {
      slug: data.get('slug'), title: data.get('title'), sortOrder: Number(data.get('sortOrder')),
      ...(course ? { description: data.get('description'), jlptLevel: data.get('jlptLevel'), kind: row?.kind ?? data.get('kind') } : { summary: data.get('summary') }),
      ...(row ? { version: row.version } : {}),
    }
    setBusy(true); setError(''); setFields({})
    try {
      await authSession.curriculumRequest(endpoint, action || !row ? 'POST' : 'PUT', body)
      onSaved()
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : 'Chưa lưu được. Hãy thử lại.')
      if (failure instanceof AuthError) setFields(failure.fields)
      if (!(failure instanceof AuthError) || failure.status === 0 || failure.status === 401 || failure.status === 409 && failure.code !== 'curriculum.slug_in_use' || failure.status >= 500) {
        setBlocked(true); onUncertain()
      }
    } finally { setBusy(false) }
  }
  function field(name: 'slug' | 'title' | 'sortOrder', title: string, defaultValue: string | number, maxLength?: number) {
    return <div className="field"><label htmlFor={`content-${name}`}>{title}</label>
      <input id={`content-${name}`} name={name} defaultValue={defaultValue} type={name === 'sortOrder' ? 'number' : 'text'}
        min={name === 'sortOrder' ? 0 : undefined} max={name === 'sortOrder' ? 1000000 : undefined} step={name === 'sortOrder' ? 1 : undefined}
        maxLength={maxLength} required aria-invalid={!!fields[name]} aria-describedby={fields[name] ? `${name}-error` : undefined}
        pattern={name === 'slug' ? '[a-z0-9]+(-[a-z0-9]+)*' : undefined} />
      {fields[name] && <p id={`${name}-error`} className="field-error">{fields[name]}</p>}</div>
  }
  return <dialog ref={dialog} className="content-dialog" aria-labelledby="content-editor-title" onCancel={(event) => { event.preventDefault(); if (!busy) onClose() }}>
    <form onSubmit={save} aria-busy={busy}>
      <h2 id="content-editor-title">{label}{action && row ? `: ${row.title}` : ''}</h2>
      {action && <p>{action === 'archive' ? 'Nội dung được giữ lại nhưng sẽ ẩn khỏi khu học tập. Chưa hỗ trợ khôi phục lưu trữ.' : action === 'unpublish' ? 'Người học sẽ không còn truy cập được nội dung này. Gỡ khóa học sẽ ẩn cả các bài bên trong.' : 'Người học sẽ thấy nội dung đã xuất bản khi khóa học đang xuất bản.'}</p>}
      {error && <Feedback ref={errorBox} kind="error" focusable>{error}</Feedback>}
      {!action && <fieldset disabled={busy || blocked}>
        {field('title', 'Tiêu đề', row?.title ?? '', 200)}
        {field('slug', 'Đường dẫn', row?.slug ?? '', 100)}
        <p className="field-hint">Dùng chữ thường không dấu và gạch nối, ví dụ: tieng-nhat-n5.</p>
        {course && <div className="field"><label htmlFor="content-kind">Loại khóa học</label><select id="content-kind" name="kind" defaultValue={row?.kind ?? courseKind} disabled={!!row} aria-describedby="course-kind-hint"><option value="Japanese">Tiếng Nhật — từ vựng và ngữ pháp</option><option value="Kanji">Kanji — bài học chữ Hán</option></select><p id="course-kind-hint" className="field-hint">Loại được chọn khi tạo khóa học. Mỗi khóa biên soạn và xuất bản riêng.</p></div>}
        {course && <div className="field"><label htmlFor="content-level">Trình độ</label><select id="content-level" name="jlptLevel" defaultValue={row?.jlptLevel ?? 'N5'}>{JLPT_LEVELS.map(level => <option key={level}>{level}</option>)}</select></div>}
        {field('sortOrder', 'Thứ tự hiển thị', row?.sortOrder ?? 0)}
        <div className="field"><label htmlFor="content-description">{course ? 'Mô tả' : 'Tóm tắt'}</label>
          <textarea id="content-description" name={course ? 'description' : 'summary'} rows={4} maxLength={course ? 4000 : 2000}
            defaultValue={(course ? row?.description : row?.summary) ?? ''} aria-invalid={!!fields[course ? 'description' : 'summary']}
            aria-describedby={fields[course ? 'description' : 'summary'] ? 'description-error' : undefined} />
          {fields[course ? 'description' : 'summary'] && <p id="description-error" className="field-error">{fields[course ? 'description' : 'summary']}</p>}
        </div>
      </fieldset>}
      <div className="content-actions editor-dialog-footer"><Button type="button" onClick={onClose} disabled={busy}>Đóng</Button><Button type="submit" variant="primary" busy={busy} disabled={busy || blocked}>{label}</Button></div>
    </form>
  </dialog>
}
