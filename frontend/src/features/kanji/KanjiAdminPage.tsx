import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { authSession } from '../auth/auth-session'
import { useAuth } from '../auth/use-auth'
import { Button } from '../../shared/ui/Button'
import { EmptyState, Feedback, LoadingState } from '../../shared/ui/Feedback'
import { EditorField, MutationDialog } from '../curriculum/MutationDialog'
import { readKanjiPage } from './types'
import type { Kanji } from './types'
import { useEditorialRead } from './use-editorial-read'
import '../curriculum/curriculum.css'
import '../curriculum/lesson-content.css'
import './kanji.css'
import { JLPT_LEVELS } from '../curriculum/jlpt-levels'

export function KanjiAdminPage() {
  const { user } = useAuth()
  const [params, setParams] = useSearchParams()
  const query = (params.get('query') ?? '').slice(0, 100)
  const n = Number(params.get('page') ?? 1)
  const page = Number.isInteger(n) && n >= 1 && n <= 100000 ? n : 1
  const r = useEditorialRead(`admin/kanji?${new URLSearchParams({ query, page: String(page), pageSize: '20' })}`, readKanjiPage)
  const [editor, setEditor] = useState<{ entry: Kanji | null; archive?: boolean } | null>(null)
  const [blocked, setBlocked] = useState(false)
  const [notice, setNotice] = useState('')
  if (!r.allowed) return <section><h1>Bạn không có quyền biên soạn kanji</h1><Link to="/learn">Về góc học tập</Link></section>
  function search(e: FormEvent<HTMLFormElement>) { e.preventDefault(); const q = String(new FormData(e.currentTarget).get('query') ?? '').trim(); setParams(q ? { query: q } : {}) }
  function saved() { setEditor(null); setNotice('Đã lưu kanji.'); r.reload() }
  return <section className="curriculum vocabulary-workspace"><div className="content-heading"><div><h1>Thư viện kanji</h1><p>Chữ, âm đọc và nghĩa dùng chung cho các bài kanji.</p></div><Button variant="primary" disabled={blocked || r.loading} onClick={() => setEditor({ entry: null })}>Thêm kanji</Button></div>
    <Link className="text-link" to="/admin/courses?kind=Kanji">Chọn khóa học để biên soạn bài kanji</Link>
    <form className="content-search" onSubmit={search}><div className="field"><label htmlFor="kanji-query">Tìm chữ, Hán Việt hoặc nghĩa</label><input id="kanji-query" name="query" key={query} defaultValue={query} type="search" maxLength={100} autoComplete="off" /></div><Button type="submit">Tìm kiếm</Button><Button onClick={() => { setBlocked(false); setEditor(null); r.reload() }}>Tải lại thư viện</Button></form>
    {notice && <Feedback>{notice}</Feedback>}{blocked && <Feedback kind="error">Đóng hộp biên soạn và tải lại thư viện trước khi sửa tiếp.</Feedback>}
    {r.loading && <LoadingState />}{r.error && <Feedback kind="error">{r.error}</Feedback>}
    {r.data?.total === 0 && <EmptyState title="Chưa có kanji phù hợp">Thêm chữ đã đối chiếu hoặc thử từ khóa khác.</EmptyState>}
    <ul className="content-list kanji-library">{r.data?.items.map(k => <li key={k.id}><div className="content-row-main"><h2><span className="kanji-glyph" lang="ja">{k.character}</span> {k.hanViet}</h2><p>{k.meaningVi}</p><p lang="ja">On: {k.onReadings.join('、') || '—'} · Kun: {k.kunReadings.join('、') || '—'}</p><p>{k.jlptLevel}{k.strokeCount ? ` · ${k.strokeCount} nét` : ''}</p></div>
      <div className="content-actions"><Button disabled={blocked} onClick={() => setEditor({ entry: k })}>Sửa {k.character}</Button>{user?.permissions.includes('content.archive') && <Button disabled={blocked} onClick={() => setEditor({ entry: k, archive: true })}>Lưu trữ {k.character}</Button>}</div></li>)}</ul>
    {r.data && <nav className="content-pagination" aria-label="Phân trang kanji"><Button disabled={page <= 1 || r.loading} onClick={() => setParams({ query, page: String(page - 1) })}>Trang trước</Button><span>Trang {page} · {r.data.total} chữ</span><Button disabled={page * r.data.pageSize >= r.data.total || r.loading} onClick={() => setParams({ query, page: String(page + 1) })}>Trang sau</Button></nav>}
    {editor && <MutationDialog title={editor.archive ? `Lưu trữ ${editor.entry!.character}?` : editor.entry ? `Sửa chữ ${editor.entry.character}` : 'Thêm kanji'} onClose={() => setEditor(null)} onSaved={saved} onUncertain={() => setBlocked(true)} onSave={data => {
      const k = editor.entry
      if (editor.archive) return authSession.curriculumRequest(`admin/kanji/${k!.id}/archive`, 'POST', { version: k!.version })
      const text = (name: string) => String(data.get(name) ?? '').trim()
      const readings = (name: string) => text(name) ? text(name).split(/[,、\n]/).map(x => x.trim()).filter(Boolean) : []
      return authSession.curriculumRequest(`admin/kanji${k ? `/${k.id}` : ''}`, k ? 'PUT' : 'POST', { character: text('character'), hanViet: text('hanViet'), meaningVi: text('meaningVi'), onReadings: readings('onReadings'), kunReadings: readings('kunReadings'), strokeCount: text('strokeCount') ? Number(text('strokeCount')) : null, mnemonic: text('mnemonic') || null, jlptLevel: text('jlptLevel'), version: k?.version })
    }}>
      {editor.archive ? <p>Chữ sẽ ẩn khỏi thư viện. Chỉ lưu trữ được khi không còn bài hoặc từ đã xuất bản sử dụng.</p> : <>
        <EditorField name="character" label="Chữ kanji" maxLength={8} value={editor.entry?.character} /><EditorField name="hanViet" label="Âm Hán Việt" maxLength={100} value={editor.entry?.hanViet} />
        <EditorField name="meaningVi" label="Nghĩa tiếng Việt" multiline maxLength={4000} value={editor.entry?.meaningVi} />
        <p>Mỗi âm đọc cách nhau bằng dấu phẩy; có thể để trống.</p><EditorField name="onReadings" label="Âm On" required={false} value={editor.entry?.onReadings.join(', ')} /><EditorField name="kunReadings" label="Âm Kun" required={false} value={editor.entry?.kunReadings.join(', ')} />
        <div className="field"><label htmlFor="kanji-strokes">Số nét (1–64)</label><input id="kanji-strokes" name="strokeCount" type="number" min={1} max={64} step={1} autoComplete="off" defaultValue={editor.entry?.strokeCount ?? ''} /></div>
        <EditorField name="mnemonic" label="Gợi nhớ" multiline required={false} maxLength={4000} value={editor.entry?.mnemonic ?? ''} />
        <div className="field"><label htmlFor="kanji-level">Trình độ</label><select id="kanji-level" name="jlptLevel" defaultValue={editor.entry?.jlptLevel ?? 'N5'}>{JLPT_LEVELS.map(level => <option key={level}>{level}</option>)}</select></div>
      </>}
    </MutationDialog>}
  </section>
}
