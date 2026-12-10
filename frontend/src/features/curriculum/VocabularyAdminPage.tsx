import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { authSession } from '../auth/auth-session'
import { useAuth } from '../auth/use-auth'
import { Button } from '../../shared/ui/Button'
import { EmptyState, Feedback, LoadingState } from '../../shared/ui/Feedback'
import { VocabularyEditor } from './VocabularyEditor'
import { VocabularyKanjiEditor } from '../kanji/VocabularyKanjiEditor'
import { readVocabularyPage } from './content-types'
import type { VocabularyEntry, VocabularyPage } from './content-types'
import './curriculum.css'
import './lesson-content.css'

export function VocabularyAdminPage() {
  const { user } = useAuth()
  const allowed = !!user?.permissions.includes('content.draft.write')
  const [params, setParams] = useSearchParams()
  const query = (params.get('query') ?? '').slice(0, 100)
  const number = Number(params.get('page') ?? 1)
  const page = Number.isInteger(number) && number > 0 && number <= 100000 ? number : 1
  const [reload, setReload] = useState(0)
  const [result, setResult] = useState<{ key: string; data?: VocabularyPage; error?: string }>({ key: '' })
  const [editor, setEditor] = useState<{ entry: VocabularyEntry | null } | null>(null)
  const [blocked, setBlocked] = useState(false)
  const [kanjiEntry, setKanjiEntry] = useState<VocabularyEntry | null>(null)
  const [notice, setNotice] = useState('')
  const key = JSON.stringify([query, page, reload, user?.id])
  const busy = key !== result.key
  const data = busy ? undefined : result.data
  useEffect(() => { document.title = 'Thư viện từ vựng · Kotoba' }, [])
  useEffect(() => {
    if (!allowed) return
    let current = true
    void authSession.curriculumRequest(`admin/vocabulary?${new URLSearchParams({ query, page: String(page), pageSize: '20' })}`).then(readVocabularyPage)
      .then(data => { if (current) { setResult({ key, data }); setBlocked(false) } })
      .catch(error => { if (current) setResult({ key, error: error instanceof Error ? error.message : 'Chưa tải được thư viện.' }) })
    return () => { current = false }
  }, [allowed, key, page, query])
  if (!allowed) return <section><h1>Bạn không có quyền biên soạn nội dung</h1><Link to="/learn">Về góc học tập</Link></section>
  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); const query = String(new FormData(event.currentTarget).get('query') ?? '').trim(); setParams(query ? { query } : {}); setReload(x => x + 1)
  }
  return <section className="curriculum vocabulary-workspace"><nav className="editorial-breadcrumb" aria-label="Đường dẫn biên soạn"><Link to="/admin/courses" className="text-link">Về khóa học và bài học</Link></nav>
    <div className="content-heading"><div><h1>Thư viện từ vựng</h1><p>Biên soạn một lần, liên kết cùng một từ vào nhiều bài học.</p></div><Button variant="primary" disabled={busy || blocked} onClick={() => setEditor({ entry: null })}>Thêm từ vựng</Button></div>
    <form className="content-search" onSubmit={search}><div className="field"><label htmlFor="vocabulary-query">Tìm cách viết, kana hoặc nghĩa</label><input id="vocabulary-query" name="query" type="search" key={query} defaultValue={query} maxLength={100} autoComplete="off" placeholder="Ví dụ: 私, わたし hoặc tôi…" /></div><Button type="submit" variant="secondary" disabled={busy}>Tìm kiếm</Button><Button disabled={busy} onClick={() => { setEditor(null); setReload(x => x + 1) }}>Tải lại thư viện</Button></form>
    {data && <p className="editorial-result-count" role="status">{data.total} từ vựng<span>Cùng một từ có thể được dùng trong nhiều bài học</span></p>}
    {notice && <Feedback>{notice}</Feedback>}{blocked && <Feedback kind="error">Hãy đóng hộp biên soạn và tải lại thư viện trước khi sửa tiếp.</Feedback>}
    {busy ? <LoadingState /> : result.error ? <Feedback kind="error">{result.error}</Feedback> : null}
    {data && !data.items.length && <EmptyState title="Chưa có từ phù hợp">Thử từ khóa khác hoặc thêm một entry mới.</EmptyState>}
    <ul className="content-list">{data?.items.map(entry => <li key={entry.id}><div className="content-row-main"><h2 lang="ja">{entry.surface} <span className="vocabulary-reading">{entry.reading}</span></h2><p>{entry.meaningVi}</p><p className="content-meta">{entry.partOfSpeech} · {entry.jlptLevel} · {entry.examples.length} ví dụ</p></div><div className="content-actions"><Button disabled={blocked || busy} onClick={() => setEditor({ entry })}>Sửa từ: {entry.surface}</Button><Button disabled={blocked || busy} onClick={() => setKanjiEntry(entry)}>Liên kết kanji: {entry.surface}</Button></div></li>)}</ul>
    {data && data.total > 0 && <nav className="content-pagination" aria-label="Phân trang thư viện"><Button disabled={page <= 1 || busy} onClick={() => setParams({ query, page: String(page - 1) })}>Trang trước</Button><span>Trang {page} · {data.total} từ</span><Button disabled={page * data.pageSize >= data.total || busy} onClick={() => setParams({ query, page: String(page + 1) })}>Trang sau</Button></nav>}
    {editor && <VocabularyEditor entry={editor.entry} vocabulary={data?.items ?? []} onClose={() => setEditor(null)} onUncertain={() => setBlocked(true)} onSaved={() => { setEditor(null); setNotice('Đã lưu từ vựng.'); setReload(x => x + 1) }} />}
    {kanjiEntry && <VocabularyKanjiEditor key={kanjiEntry.id} entry={kanjiEntry} onClose={() => setKanjiEntry(null)} onUncertain={() => setBlocked(true)} onSaved={() => { setKanjiEntry(null); setNotice('Đã lưu liên kết kanji.'); setReload(x => x + 1) }} />}
  </section>
}
