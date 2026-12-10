import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useParams, useSearchParams } from 'react-router-dom'
import { authSession } from '../auth/auth-session'
import { useAuth } from '../auth/use-auth'
import { Button } from '../../shared/ui/Button'
import { EmptyState, Feedback, LoadingState } from '../../shared/ui/Feedback'
import { ContentEditor } from './ContentEditor'
import { readPage, readRow } from './types'
import type { ContentPage, ContentRow } from './types'
import './curriculum.css'

export function CurriculumAdminPage() {
  const { courseId } = useParams()
  const { user } = useAuth()
  const course = !courseId
  const admin = !!user?.roles.includes('Admin')
  const allowed = !!user?.permissions.includes('content.draft.write')
  const [params, setParams] = useSearchParams()
  const raw = Number(params.get('page') ?? 1)
  const page = Number.isInteger(raw) && raw >= 1 && raw <= 100000 ? raw : 1
  const query = (params.get('query') ?? '').slice(0, 100)
  const kind = ['Japanese', 'Kanji'].includes(params.get('kind') ?? '') ? params.get('kind')! : ''
  const [reload, setReload] = useState(0)
  const [result, setResult] = useState<{ key: string; data?: ContentPage; parent?: ContentRow; error?: string }>({ key: '' })
  const [editor, setEditor] = useState<{ row: ContentRow | null; action?: string } | null>(null)
  const [notice, setNotice] = useState('')
  const [needsReload, setNeedsReload] = useState(false)
  const endpoint = course ? 'admin/courses' : `admin/courses/${courseId}/lessons`
  const key = JSON.stringify([endpoint, page, query, kind, reload, user?.id])
  const busy = result.key !== key
  const data = busy ? undefined : result.data
  const parent = busy ? undefined : result.parent
  const error = busy ? '' : result.error
  useEffect(() => { document.title = `${course ? 'Khóa học' : 'Biên soạn bài học'} · Kotoba` }, [course])
  useEffect(() => {
    if (!allowed) return
    let current = true
    const suffix = new URLSearchParams({ page: String(page), pageSize: '20', query, ...(course && kind ? { kind } : {}) })
    void Promise.all([
      authSession.curriculumRequest(`${endpoint}?${suffix}`).then(readPage),
      courseId ? authSession.curriculumRequest(`admin/courses/${courseId}`).then(readRow) : Promise.resolve(undefined),
    ]).then(([data, parent]) => { if (current) { setResult({ key, data, parent }); setNeedsReload(false) } })
      .catch((failure) => { if (current) setResult({ key, error: failure instanceof Error ? failure.message : 'Chưa tải được nội dung.' }) })
    return () => { current = false }
  }, [allowed, key, endpoint, page, query, courseId, course, kind])
  if (!allowed) return <section><h1>Bạn không có quyền biên soạn nội dung</h1><Link to="/learn" className="text-link">Về góc học tập</Link></section>
  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const text = String(new FormData(event.currentTarget).get('query') ?? '').trim()
    setParams({ ...(text ? { query: text } : {}), ...(kind ? { kind } : {}) })
    setReload(x => x + 1)
  }
  function destination(row: ContentRow) { return course ? `admin/courses/${row.id}` : `admin/lessons/${row.id}` }
  return <section className="curriculum" aria-labelledby="curriculum-title">
    <nav className="editorial-breadcrumb" aria-label="Đường dẫn biên soạn">{!course && <Link className="text-link" to="/admin/courses">Về danh sách khóa học</Link>}<Link className="text-link vocabulary-library-link" to="/admin/vocabulary">Thư viện từ vựng</Link></nav>
    <div className="content-heading"><div><h1 id="curriculum-title">{course ? 'Khóa học' : parent?.title ?? 'Biên soạn bài học'}</h1>
      <p>{course ? 'Quản lý riêng khóa tiếng Nhật và khóa kanji. Mỗi khóa có bài và trạng thái xuất bản độc lập.' : 'Chuẩn bị bản nháp rồi xuất bản bài học cho học viên.'}</p></div>
      {(admin || !course) && <Button variant="primary" disabled={busy || needsReload || !!error || !!parent?.archivedAt} onClick={() => setEditor({ row: null })}>{course ? 'Tạo khóa học' : 'Tạo bài học'}</Button>}
    </div>
    {course && <div className="field course-kind-filter"><label htmlFor="course-kind-filter">Lọc loại khóa học</label><select id="course-kind-filter" value={kind} onChange={e => setParams({ ...(query ? { query } : {}), ...(e.target.value ? { kind: e.target.value } : {}) })}><option value="">Tất cả khóa học</option><option value="Japanese">Tiếng Nhật</option><option value="Kanji">Kanji</option></select></div>}
    {parent && <p className="content-parent-state">Khóa học: {parent.archivedAt ? 'Đã lưu trữ' : parent.status === 'Published' ? 'Đã xuất bản' : 'Bản nháp — cần Admin xuất bản khóa học trước khi xuất bản bài.'}</p>}
    <form className="content-search" onSubmit={search}><div className="field"><label htmlFor="content-query">Tìm theo tiêu đề hoặc đường dẫn</label><input id="content-query" name="query" type="search" maxLength={100} defaultValue={query} key={query} autoComplete="off" placeholder={course ? 'Ví dụ: Tiếng Nhật N5…' : 'Ví dụ: Bài 1…'} /></div><Button type="submit" variant="secondary" disabled={busy}>Tìm kiếm</Button><Button onClick={() => { setEditor(null); setReload(x => x + 1) }} disabled={busy}>Tải lại danh sách</Button></form>
    {data && <p className="editorial-result-count" role="status">{data.total} {course ? 'khóa học' : 'bài học'}{query ? ` khớp với “${query}”` : ''}<span>Nháp để biên soạn · Xuất bản để học viên truy cập</span></p>}
    {notice && <Feedback>{notice}</Feedback>}
    {needsReload && <Feedback kind="error">Hãy đóng hộp chỉnh sửa và tải lại danh sách trước khi thao tác tiếp.</Feedback>}
    {busy && <LoadingState>Đang tải {course ? 'khóa học' : 'bài học'}…</LoadingState>}
    {error && <Feedback kind="error">{error}</Feedback>}
    {data && data.items.length === 0 && <EmptyState title={course ? 'Chưa có khóa học phù hợp' : 'Chưa có bài học phù hợp'}>{query ? 'Hãy thử từ khóa khác.' : course ? 'Admin có thể tạo khóa học đầu tiên.' : 'Tạo một bài nháp để bắt đầu biên soạn.'}</EmptyState>}
    <ul className="content-list">{data?.items.map(row => <li key={row.id}>
      <div className="content-row-main"><span className={`content-badge ${row.status === 'Published' && !row.archivedAt ? 'is-published' : ''}`}>{row.archivedAt ? 'Đã lưu trữ' : row.status === 'Published' ? 'Đã xuất bản' : 'Bản nháp'}</span>
        <h2>{course ? <Link to={`/admin/courses/${row.id}/${row.kind === 'Kanji' ? 'kanji-lessons' : 'lessons'}`}>{row.title}</Link> : row.title}</h2>
        <p>{row.description ?? row.summary}</p><p className="content-meta">{course && `${row.kind === 'Kanji' ? 'Khóa kanji' : 'Khóa tiếng Nhật'} · `}{row.jlptLevel && `${row.jlptLevel} · `}Thứ tự {row.sortOrder} · {row.slug}</p>
      </div>
      <div className="content-actions">
        {!course && <Link className="button secondary" to={`/admin/lessons/${row.id}/content`}>Nội dung bài</Link>}
        {course && <Link className="button secondary" to={`/admin/courses/${row.id}/${row.kind === 'Kanji' ? 'kanji-lessons' : 'lessons'}`}>{row.kind === 'Kanji' ? 'Biên soạn kanji' : 'Biên soạn bài'}</Link>}
        {!row.archivedAt && !parent?.archivedAt && <>
          {(admin || !course && row.status === 'Draft') && <Button disabled={needsReload || busy} onClick={() => setEditor({ row })}>Chỉnh sửa</Button>}
          {(admin || !course && user?.permissions.includes('content.publish')) && row.status === 'Draft' && <Button variant="primary" disabled={needsReload || busy || !course && parent?.status !== 'Published'} onClick={() => setEditor({ row, action: 'publish' })}>Xuất bản</Button>}
          {admin && row.status === 'Published' && user?.permissions.includes('content.unpublish') && <Button disabled={needsReload || busy} onClick={() => setEditor({ row, action: 'unpublish' })}>Gỡ xuất bản</Button>}
          {admin && user?.permissions.includes('content.archive') && <Button disabled={needsReload || busy} onClick={() => setEditor({ row, action: 'archive' })}>Lưu trữ</Button>}
        </>}
      </div>
    </li>)}</ul>
    {data && data.total > 0 && <nav className="content-pagination" aria-label="Phân trang nội dung"><Button disabled={page <= 1 || busy} onClick={() => setParams({ query, ...(kind ? { kind } : {}), page: String(page - 1) })}>Trang trước</Button><span>Trang {page} / {Math.max(1, Math.ceil(data.total / data.pageSize))} · {data.total} mục</span><Button disabled={page * data.pageSize >= data.total || busy} onClick={() => setParams({ query, ...(kind ? { kind } : {}), page: String(page + 1) })}>Trang sau</Button></nav>}
    {editor && <ContentEditor course={course} courseKind={kind === 'Kanji' ? 'Kanji' : 'Japanese'} row={editor.row} action={editor.action}
      endpoint={editor.row ? `${destination(editor.row)}${editor.action ? `/${editor.action}` : ''}` : endpoint}
      onClose={() => setEditor(null)} onUncertain={() => setNeedsReload(true)}
      onSaved={() => { setEditor(null); setNotice(editor.action === 'publish' ? 'Đã xuất bản nội dung.' : editor.action === 'unpublish' ? 'Đã gỡ xuất bản.' : editor.action === 'archive' ? 'Đã lưu trữ nội dung.' : 'Đã lưu nội dung.'); setReload(x => x + 1) }} />}
  </section>
}
