import { useState } from 'react'
import { Link, useParams, useSearchParams } from 'react-router-dom'
import { Button } from '../../shared/ui/Button'
import { EmptyState, Feedback, LoadingState } from '../../shared/ui/Feedback'
import { authSession } from '../auth/auth-session'
import { useAuth } from '../auth/use-auth'
import { EditorField, MutationDialog } from '../curriculum/MutationDialog'
import { readRow } from '../curriculum/types'
import { readContent, readLessonPage } from './types'
import type { Kanji, KanjiContent, KanjiLesson } from './types'
import { useEditorialRead } from './use-editorial-read'
import { KanjiPicker } from './KanjiPicker'
import '../curriculum/curriculum.css'
import '../curriculum/lesson-content.css'
import './kanji.css'

export function KanjiLessonsAdminPage() {
  const { courseId } = useParams()
  const { user } = useAuth()
  const [params, setParams] = useSearchParams()
  const query = (params.get('query') ?? '').slice(0, 100)
  const n = Number(params.get('page') ?? 1)
  const page = Number.isInteger(n) && n >= 1 && n <= 100000 ? n : 1
  const r = useEditorialRead(`admin/courses/${courseId}/kanji-lessons?${new URLSearchParams({ query, page: String(page), pageSize: '20' })}`, readLessonPage)
  const parent = useEditorialRead(`admin/courses/${courseId}`, readRow)
  const [editor, setEditor] = useState<{ row: KanjiLesson | null; action?: string } | null>(null)
  const [items, setItems] = useState<KanjiContent | null>(null)
  const [blocked, setBlocked] = useState(false)
  const [opening, setOpening] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  if (!r.allowed) return <section><h1>Bạn không có quyền biên soạn kanji</h1><Link to="/learn">Về góc học tập</Link></section>
  const admin = !!user?.roles.includes('Admin')
  const busy = r.loading || parent.loading || opening
  async function openItems(row: KanjiLesson) {
    setOpening(true); setError('')
    try { setItems(readContent(await authSession.curriculumRequest(`admin/kanji-lessons/${row.id}`))) }
    catch (e) { setError(e instanceof Error ? e.message : 'Chưa tải được nội dung.') }
    finally { setOpening(false) }
  }
  function saved() { setEditor(null); setItems(null); setNotice('Đã lưu bài kanji.'); r.reload() }
  return <section className="curriculum"><nav className="editorial-breadcrumb" aria-label="Đường dẫn biên soạn"><Link to="/admin/courses">Khóa học</Link><Link to="/admin/kanji">Thư viện kanji</Link></nav>
    <div className="content-heading"><div><h1>Bài kanji{parent.data ? ` · ${parent.data.title}` : ''}</h1><p>Lộ trình riêng, thứ tự độc lập với bài học từ vựng.</p></div><Button variant="primary" disabled={busy || blocked || !parent.data || parent.data.kind !== 'Kanji' || !!parent.data.archivedAt} onClick={() => setEditor({ row: null })}>Tạo bài kanji</Button></div>
    <form className="content-search" onSubmit={e => { e.preventDefault(); setParams({ query: String(new FormData(e.currentTarget).get('query') ?? '').trim() }) }}>
      <div className="field"><label htmlFor="kanji-lesson-query">Tìm bài kanji</label><input id="kanji-lesson-query" name="query" type="search" key={query} defaultValue={query} maxLength={100} autoComplete="off" /></div><Button type="submit">Tìm kiếm</Button><Button disabled={opening} onClick={() => { setBlocked(false); r.reload(); parent.reload() }}>Tải lại danh sách</Button></form>
    {notice && <Feedback>{notice}</Feedback>}{blocked && <Feedback kind="error">Tải lại danh sách trước khi sửa tiếp.</Feedback>}
    {(error || r.error || parent.error) && <Feedback kind="error">{error || r.error || parent.error}</Feedback>}{busy && <LoadingState />}
    {r.data?.total === 0 && <EmptyState title="Chưa có bài kanji">Tạo bài nháp rồi chọn chữ từ thư viện.</EmptyState>}
    <ul className="content-list">{r.data?.items.map(row => <li key={row.id}><div className="content-row-main"><span className={`content-badge ${row.status === 'Published' ? 'is-published' : ''}`}>{row.archivedAt ? 'Đã lưu trữ' : row.status === 'Published' ? 'Đã xuất bản' : 'Bản nháp'}</span><h2>{row.title}</h2><p>{row.description}</p><p>Thứ tự {row.sortOrder} · {row.slug}</p></div>
      {!row.archivedAt && !parent.data?.archivedAt && <div className="content-actions"><Link className="button secondary" to={`/admin/kanji-lessons/${row.id}/content`}>Từ ghép và ví dụ</Link><Button disabled={busy || blocked || row.status === 'Published' && !admin} onClick={() => setEditor({ row })}>Sửa thông tin</Button><Button disabled={busy || blocked || row.status === 'Published' && !admin} onClick={() => void openItems(row)}>Chọn và sắp chữ</Button>
        {row.status === 'Draft' && user?.permissions.includes('content.publish') && <Button disabled={busy || blocked} onClick={() => setEditor({ row, action: 'publish' })}>Xuất bản</Button>}
        {admin && <>{row.status === 'Published' && <Button disabled={busy || blocked} onClick={() => setEditor({ row, action: 'unpublish' })}>Gỡ xuất bản</Button>}<Button disabled={busy || blocked} onClick={() => setEditor({ row, action: 'archive' })}>Lưu trữ</Button></>}
      </div>}</li>)}</ul>
    {r.data && <nav className="content-pagination" aria-label="Phân trang bài kanji"><Button disabled={page <= 1 || busy} onClick={() => setParams({ query, page: String(page - 1) })}>Trang trước</Button><span>Trang {page} · {r.data.total} bài</span><Button disabled={page * r.data.pageSize >= r.data.total || busy} onClick={() => setParams({ query, page: String(page + 1) })}>Trang sau</Button></nav>}
    {editor && <MutationDialog title={editor.action ? `${({ publish: 'Xuất bản', unpublish: 'Gỡ xuất bản', archive: 'Lưu trữ' } as Record<string, string>)[editor.action]} bài kanji?` : editor.row ? 'Sửa bài kanji' : 'Tạo bài kanji'} onClose={() => setEditor(null)} onSaved={saved} onUncertain={() => setBlocked(true)} onSave={data => {
      if (editor.action) return authSession.curriculumRequest(`admin/kanji-lessons/${editor.row!.id}/${editor.action}`, 'POST', { version: editor.row!.version })
      const text = (name: string) => String(data.get(name) ?? '').trim()
      return authSession.curriculumRequest(editor.row ? `admin/kanji-lessons/${editor.row.id}` : `admin/courses/${courseId}/kanji-lessons`, editor.row ? 'PUT' : 'POST', { slug: text('slug'), title: text('title'), description: text('description') || null, sortOrder: Number(text('sortOrder')), version: editor.row?.version })
    }}>
      {editor.action ? <p>{editor.row!.title}. Bài xuất bản cần có chữ hợp lệ và khóa học đã xuất bản.</p> : <><EditorField name="title" label="Tiêu đề" maxLength={200} value={editor.row?.title} /><EditorField name="slug" label="Đường dẫn" maxLength={100} value={editor.row?.slug} /><EditorField name="description" label="Mô tả" multiline required={false} maxLength={4000} value={editor.row?.description ?? ''} /><EditorField name="sortOrder" label="Thứ tự" number value={editor.row?.sortOrder ?? 0} /></>}
    </MutationDialog>}
    {items && <ItemsEditor content={items} onClose={() => setItems(null)} onSaved={saved} onUncertain={() => setBlocked(true)} />}
  </section>
}

function ItemsEditor({ content, onClose, onSaved, onUncertain }: { content: KanjiContent; onClose: () => void; onSaved: () => void; onUncertain: () => void }) {
  const [selected, setSelected] = useState<Kanji[]>(() => content.items.map(i => i.entry))
  return <MutationDialog title={`Chữ trong ${content.lesson.title}`} onClose={onClose} onSaved={onSaved} onUncertain={onUncertain}
    onSave={() => authSession.curriculumRequest(`admin/kanji-lessons/${content.lesson.id}/items`, 'PUT', { version: content.lesson.version, items: selected.map((k, i) => ({ kanjiId: k.id, sortOrder: i })) })}>
    <KanjiPicker selected={selected} onChange={setSelected} />
  </MutationDialog>
}
