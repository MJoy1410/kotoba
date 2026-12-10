import { useEffect, useState } from 'react'
import { Link, useParams, useSearchParams } from 'react-router-dom'
import { authSession } from '../auth/auth-session'
import { useAuth } from '../auth/use-auth'
import { Button } from '../../shared/ui/Button'
import { EmptyState, Feedback, LoadingState } from '../../shared/ui/Feedback'
import { EditorField, MutationDialog } from './MutationDialog'
import { ExamplesEditor } from './ExamplesEditor'
import { VocabularyEditor } from './VocabularyEditor'
import { readContent, readVocabularyPage, exampleInput, assertExamples } from './content-types'
import type { ContentExample, GrammarPoint, LessonContent, VocabularyEntry, VocabularyLink, VocabularyPage } from './content-types'
import './curriculum.css'
import './lesson-content.css'
import { vocabularyType } from './vocabulary-filters'
import type { WordType } from './vocabulary-filters'

type Editor = { kind: 'links' } | { kind: 'word'; entry: VocabularyEntry } | { kind: 'grammar'; grammar: GrammarPoint | null } | { kind: 'remove'; grammar: GrammarPoint }

export function LessonContentAdminPage() {
  const { lessonId } = useParams()
  const [params, setParams] = useSearchParams()
  const section = params.get('section') === 'grammar' ? 'grammar' : 'vocabulary'
  const [wordType, setWordType] = useState<WordType>('all')
  const [subtype, setSubtype] = useState('all')
  const { user } = useAuth()
  const allowed = !!user?.permissions.includes('content.draft.write')
  const [reload, setReload] = useState(0)
  const [result, setResult] = useState<{ key: string; data?: LessonContent; error?: string }>({ key: '' })
  const [editor, setEditor] = useState<Editor | null>(null)
  const [blocked, setBlocked] = useState(false)
  const [notice, setNotice] = useState('')
  const key = JSON.stringify([lessonId, reload, user?.id])
  const busy = key !== result.key
  const data = busy ? undefined : result.data
  const editable = !!data && !data.lesson.archivedAt && (data.lesson.status === 'Draft' || user?.roles.includes('Admin'))
  const visibleVocabulary = data?.vocabulary.filter(({ entry }) => {
    const classification = vocabularyType(entry.partOfSpeech)
    return (wordType === 'all' || classification.type === wordType) && (subtype === 'all' || classification.subtype === subtype)
  }) ?? []
  useEffect(() => { document.title = 'Biên soạn nội dung bài · Kotoba' }, [])
  useEffect(() => {
    if (!allowed) return
    let current = true
    void authSession.curriculumRequest(`admin/lessons/${lessonId}/content`).then(readContent)
      .then(data => { if (current) { setResult({ key, data }); setBlocked(false) } })
      .catch(error => { if (current) setResult({ key, error: error instanceof Error ? error.message : 'Chưa tải được bài.' }) })
    return () => { current = false }
  }, [allowed, key, lessonId])
  if (!allowed) return <section><h1>Bạn không có quyền biên soạn nội dung</h1><Link to="/learn">Về góc học tập</Link></section>
  const callbacks = { onClose: () => setEditor(null), onUncertain: () => setBlocked(true), onSaved: () => { setEditor(null); setNotice('Đã lưu nội dung bài học.'); setReload(x => x + 1) } }
  return <section className="curriculum lesson-content-admin">
    <nav className="editorial-breadcrumb" aria-label="Đường dẫn biên soạn"><Link className="text-link" to={data ? `/admin/courses/${data.lesson.courseId}/lessons` : '/admin/courses'}>Về danh sách bài học</Link></nav>
    <div className="content-heading"><div><h1>{data?.lesson.title ?? 'Biên soạn nội dung bài học'}</h1><p>Thư viện từ dùng chung, ví dụ và ngữ pháp của bài.</p></div><div className="content-actions"><Link className="button secondary" to="/admin/vocabulary">Mở thư viện từ vựng</Link><Link className="button secondary" to={`/admin/lessons/${lessonId}/media`}>PDF và audio</Link></div></div>
    <Button disabled={busy} onClick={() => { setEditor(null); setReload(x => x + 1) }}>Tải lại nội dung</Button>
    {notice && <Feedback>{notice}</Feedback>}{blocked && <Feedback kind="error">Cần tải lại nội dung trước khi sửa tiếp.</Feedback>}
    {busy ? <LoadingState /> : result.error ? <Feedback kind="error">{result.error}</Feedback> : null}
    {data && <>
      <div className="editorial-lesson-strip"><span className={`content-badge ${data.lesson.status === 'Published' && !data.lesson.archivedAt ? 'is-published' : ''}`}>{data.lesson.archivedAt ? 'Đã lưu trữ' : data.lesson.status === 'Published' ? 'Đã xuất bản' : 'Bản nháp'}</span><span>{data.vocabulary.length} từ vựng</span><span>{data.grammar.length} mục ngữ pháp</span></div>
      <nav className="editorial-section-nav" aria-label="Mục nội dung bài"><Button aria-pressed={section === 'vocabulary'} aria-controls="lesson-vocabulary-panel" onClick={() => setParams(p => { p.set('section', 'vocabulary'); return p }, { preventScrollReset: true })}>Từ vựng trong bài <span>{data.vocabulary.length}</span></Button><Button aria-pressed={section === 'grammar'} aria-controls="lesson-grammar-panel" onClick={() => setParams(p => { p.set('section', 'grammar'); return p }, { preventScrollReset: true })}>Ngữ pháp <span>{data.grammar.length}</span></Button></nav>
      {!editable && <Feedback>Bài đã xuất bản hoặc lưu trữ. Moderator chỉ sửa nội dung bài nháp.</Feedback>}
      <section id="lesson-vocabulary-panel" hidden={section !== 'vocabulary'} aria-labelledby="lesson-vocabulary-heading"><div className="content-heading"><h2 id="lesson-vocabulary-heading">Từ vựng trong bài</h2><Button disabled={!editable || blocked} onClick={() => setEditor({ kind: 'links' })}>Chọn và sắp xếp từ</Button></div>
        <div className="lesson-word-filters"><div className="field"><label htmlFor="lesson-word-type">Lọc từ loại</label><select id="lesson-word-type" value={wordType} onChange={e => { setWordType(e.target.value as WordType); setSubtype('all') }}><option value="all">Tất cả từ loại</option><option value="noun">Danh từ</option><option value="verb">Động từ</option><option value="adjective">Tính từ</option><option value="other">Loại khác</option></select></div>
          {wordType === 'verb' && <div className="field"><label htmlFor="lesson-verb-group">Nhóm động từ</label><select id="lesson-verb-group" value={subtype} onChange={e => setSubtype(e.target.value)}><option value="all">Tất cả nhóm</option><option value="1">Nhóm 1</option><option value="2">Nhóm 2</option><option value="3">Nhóm 3</option><option value="unspecified">Chưa ghi nhóm</option></select></div>}
          {wordType === 'adjective' && <div className="field"><label htmlFor="lesson-adjective-ending">Đuôi tính từ</label><select id="lesson-adjective-ending" value={subtype} onChange={e => setSubtype(e.target.value)}><option value="all">Tất cả đuôi</option><option value="i">Đuôi い (i)</option><option value="na">Đuôi な (na)</option><option value="unspecified">Chưa ghi đuôi</option></select></div>}
          <p role="status">Hiển thị {visibleVocabulary.length} / {data.vocabulary.length} từ</p>
          {wordType !== 'all' && <Button onClick={() => { setWordType('all'); setSubtype('all') }}>Xóa bộ lọc</Button>}
        </div>
        {!data.vocabulary.length && <EmptyState title="Chưa gắn từ vựng">Thêm từ trong thư viện rồi chọn từ cho bài học này.</EmptyState>}
        {!!data.vocabulary.length && !visibleVocabulary.length && <EmptyState title="Không có từ khớp bộ lọc">Chọn từ loại khác hoặc xóa bộ lọc để xem lại toàn bộ từ trong bài.</EmptyState>}
        <ul className="content-list lesson-vocabulary-grid">{visibleVocabulary.map(link => <li key={link.entry.id}><div className="content-row-main"><h3 lang="ja">{link.entry.surface} <span className="vocabulary-reading">{link.entry.reading}</span></h3><p>{link.entry.meaningVi}</p><p className="content-meta">{link.category} · {link.entry.partOfSpeech} · {link.entry.examples.length} ví dụ</p></div><Button disabled={!editable || blocked} onClick={() => setEditor({ kind: 'word', entry: link.entry })}>Sửa từ: {link.entry.surface}</Button></li>)}</ul>
      </section>
      <section id="lesson-grammar-panel" hidden={section !== 'grammar'} aria-labelledby="lesson-grammar-heading"><div className="content-heading"><h2 id="lesson-grammar-heading">Ngữ pháp</h2><Button variant="primary" disabled={!editable || blocked} onClick={() => setEditor({ kind: 'grammar', grammar: null })}>Thêm ngữ pháp</Button></div>
        {!data.grammar.length && <EmptyState title="Chưa có ngữ pháp">Thêm mẫu cấu trúc, giải thích và ví dụ cho bài.</EmptyState>}
        <ul className="content-list">{data.grammar.map(grammar => <li key={grammar.id}><div className="content-row-main"><h3>{grammar.title}</h3><p className="japanese-pattern" lang="ja">{grammar.pattern}</p><p className="preserve-lines">{grammar.explanationVi}</p><p className="content-meta">{grammar.examples.length} ví dụ</p></div><div className="content-actions"><Button disabled={!editable || blocked} onClick={() => setEditor({ kind: 'grammar', grammar })}>Sửa ngữ pháp</Button><Button disabled={!editable || blocked} onClick={() => setEditor({ kind: 'remove', grammar })}>Bỏ ngữ pháp</Button></div></li>)}</ul>
      </section>
    </>}
    {data && editor?.kind === 'links' && <MembershipEditor content={data} {...callbacks} />}
    {data && editor?.kind === 'word' && <VocabularyEditor entry={editor.entry} vocabulary={data.vocabulary.map(l => l.entry)} {...callbacks} />}
    {data && editor?.kind === 'grammar' && <GrammarEditor content={data} grammar={editor.grammar} {...callbacks} />}
    {data && editor?.kind === 'remove' && <MutationDialog title={`Bỏ ngữ pháp: ${editor.grammar.title}`} saveLabel="Bỏ ngữ pháp" {...callbacks} onSave={() => authSession.curriculumRequest(`admin/grammar/${editor.grammar.id}/remove`, 'POST', { version: data.lesson.version })}><p>Ngữ pháp và các ví dụ của mục này sẽ được bỏ khỏi bài. Các từ trong thư viện được giữ lại.</p></MutationDialog>}
  </section>
}

type EditorCallbacks = { onClose: () => void; onSaved: () => void; onUncertain: () => void }
function GrammarEditor({ content, grammar, ...callbacks }: { content: LessonContent; grammar: GrammarPoint | null } & EditorCallbacks) {
  const [examples, setExamples] = useState<ContentExample[]>(() => grammar?.examples ?? [])
  return <MutationDialog title={grammar ? 'Sửa ngữ pháp' : 'Thêm ngữ pháp'} {...callbacks} onSave={data => {
    assertExamples(examples)
    return authSession.curriculumRequest(grammar ? `admin/grammar/${grammar.id}` : `admin/lessons/${content.lesson.id}/grammar`, grammar ? 'PUT' : 'POST', {
      version: content.lesson.version, title: data.get('title'), pattern: data.get('pattern'), explanationVi: data.get('explanationVi'), sortOrder: Number(data.get('sortOrder')), examples: exampleInput(examples),
    })
  }}>
    <EditorField label="Tên ngữ pháp" name="title" value={grammar?.title} maxLength={200} />
    <EditorField label="Mẫu cấu trúc" name="pattern" value={grammar?.pattern} maxLength={2000} />
    <EditorField label="Giải thích tiếng Việt" name="explanationVi" value={grammar?.explanationVi} maxLength={12000} multiline />
    <EditorField label="Thứ tự ngữ pháp" name="sortOrder" value={grammar?.sortOrder ?? content.grammar.length} number />
    <ExamplesEditor examples={examples} onChange={setExamples} vocabulary={content.vocabulary.map(l => l.entry)} />
  </MutationDialog>
}

function MembershipEditor({ content, ...callbacks }: { content: LessonContent } & EditorCallbacks) {
  const [links, setLinks] = useState<VocabularyLink[]>(() => content.vocabulary)
  const [query, setQuery] = useState('')
  const [page, setPage] = useState(1)
  const [draftQuery, setDraftQuery] = useState('')
  const [result, setResult] = useState<{ key: string; data?: VocabularyPage; error?: string }>({ key: '' })
  const key = JSON.stringify([query, page])
  const busy = result.key !== key
  useEffect(() => {
    let current = true
    void authSession.curriculumRequest(`admin/vocabulary?${new URLSearchParams({ query, page: String(page), pageSize: '20' })}`).then(readVocabularyPage)
      .then(data => { if (current) setResult({ key, data }) }).catch(error => { if (current) setResult({ key, error: error instanceof Error ? error.message : 'Chưa tải được từ.' }) })
    return () => { current = false }
  }, [key, query, page])
  function move(index: number, offset: number) { const next = [...links]; [next[index], next[index + offset]] = [next[index + offset], next[index]]; setLinks(next) }
  return <MutationDialog title="Chọn và sắp xếp từ trong bài" {...callbacks} onSave={() => authSession.curriculumRequest(`admin/lessons/${content.lesson.id}/vocabulary`, 'PUT', {
    version: content.lesson.version, items: links.map((l, i) => ({ vocabularyId: l.entry.id, sortOrder: i, category: l.category })),
  })}>
    <h3>Đã chọn: {links.length} từ</h3>
    <ol className="membership-list">{links.map((link, i) => <li key={link.entry.id}><span lang="ja">{link.entry.surface}</span><div className="field"><label htmlFor={`category-${i}`}>Nhóm từ: {link.entry.surface}</label><input id={`category-${i}`} value={link.category ?? ''} maxLength={80} onChange={e => setLinks(links.map((l, at) => at === i ? { ...l, category: e.target.value } : l))} /></div><div className="content-actions"><Button type="button" disabled={i === 0} onClick={() => move(i, -1)}>Lên: {link.entry.surface}</Button><Button type="button" disabled={i === links.length - 1} onClick={() => move(i, 1)}>Xuống: {link.entry.surface}</Button><Button type="button" onClick={() => setLinks(links.filter((_, at) => at !== i))}>Bỏ từ: {link.entry.surface}</Button></div></li>)}</ol>
    <div className="field"><label htmlFor="pick-word-query">Tìm từ trong thư viện</label><input id="pick-word-query" type="search" maxLength={100} value={draftQuery} onChange={e => setDraftQuery(e.target.value)} /></div>
    <Button type="button" onClick={() => { setQuery(draftQuery.trim()); setPage(1) }}>Tìm từ</Button>
    {busy ? <LoadingState /> : result.error ? <Feedback kind="error">{result.error}</Feedback> : null}
    {!busy && <ul className="content-list">{result.data?.items.map(entry => <li key={entry.id}><div><strong lang="ja">{entry.surface}</strong><p>{entry.reading} · {entry.meaningVi}</p></div><Button type="button" disabled={links.length >= 300 || links.some(l => l.entry.id === entry.id)} onClick={() => setLinks([...links, { entry, sortOrder: links.length, category: null }])}>Chọn từ: {entry.surface}</Button></li>)}</ul>}
    <div className="content-pagination"><Button type="button" disabled={busy || page === 1} onClick={() => setPage(x => x - 1)}>Trang từ trước</Button><span>Trang {page}</span><Button type="button" disabled={busy || !result.data || page * result.data.pageSize >= result.data.total} onClick={() => setPage(x => x + 1)}>Trang từ sau</Button></div>
  </MutationDialog>
}
