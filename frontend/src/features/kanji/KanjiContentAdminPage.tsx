import { useState } from 'react'
import { Link, useParams, useSearchParams } from 'react-router-dom'
import { authSession } from '../auth/auth-session'
import { useAuth } from '../auth/use-auth'
import { Button } from '../../shared/ui/Button'
import { EmptyState, Feedback, LoadingState } from '../../shared/ui/Feedback'
import { MutationDialog } from '../curriculum/MutationDialog'
import type { ContentExample, VocabularyLink } from '../curriculum/content-types'
import { readVocabularyPage } from '../curriculum/content-types'
import { useEditorialRead } from './use-editorial-read'
import { readContent } from './types'
import type { KanjiContent, KanjiGroup } from './types'
import './kanji.css'
import { KanjiMemoryIllustration, KanjiReadingGroups } from './KanjiReadingGroups'
import { KanjiItemsEditor } from './KanjiItemsEditor'
import '../curriculum/curriculum.css'
import '../curriculum/lesson-content.css'

export function KanjiContentAdminPage() {
  const { lessonId } = useParams()
  const { user } = useAuth()
  const [params, setParams] = useSearchParams()
  const r = useEditorialRead(`admin/kanji-lessons/${lessonId}`, readContent)
  const [editor, setEditor] = useState<string | null>(null)
  const [editingItems, setEditingItems] = useState(false)
  const [blocked, setBlocked] = useState(false)
  const [notice, setNotice] = useState('')
  if (!r.allowed) return <section><h1>Bạn không có quyền biên soạn kanji</h1><Link to="/learn">Về góc học tập</Link></section>
  const data = r.data
  const selected = data?.items.find(i => i.entry.id === params.get('kanji')) ?? data?.items[0]
  const group = data?.groups.find(g => g.kanjiId === selected?.entry.id)
  const editable = !!data && !data.lesson.archivedAt && (data.lesson.status === 'Draft' || !!user?.roles.includes('Admin'))
  return <section className="curriculum kanji-content-workspace"><nav className="editorial-breadcrumb" aria-label="Đường dẫn biên soạn"><Link className="text-link" to={data ? `/admin/courses/${data.lesson.courseId}/kanji-lessons` : '/admin/courses?kind=Kanji'}>Về danh sách bài học</Link></nav>
    <div className="content-heading"><div><h1>{data?.lesson.title ?? 'Nội dung bài kanji'}</h1><p>Từ ghép và ví dụ theo từng chữ; từ vựng dùng chung trong thư viện.</p></div><div className="content-actions"><Link className="button secondary" to="/admin/vocabulary">Mở thư viện từ vựng</Link><Link className="button secondary" to={`/admin/kanji-lessons/${lessonId}/media`}>PDF của bài</Link></div></div>
    <Button disabled={r.loading} onClick={() => { setEditor(null); setEditingItems(false); setBlocked(false); r.reload() }}>Tải lại nội dung</Button>
    {notice && <Feedback>{notice}</Feedback>}{blocked && <Feedback kind="error">Hãy tải lại nội dung trước khi sửa tiếp.</Feedback>}
    {r.loading && <LoadingState />}{r.error && <Feedback kind="error">{r.error}</Feedback>}
    {data && <p>{data.lesson.status === 'Published' ? 'Đã xuất bản' : 'Bản nháp'} · {data.groups.reduce((sum, g) => sum + g.vocabulary.length, 0)} từ ghép · {data.groups.reduce((sum, g) => sum + g.examples.length, 0)} ví dụ</p>}
    {data && <div className="content-heading"><h2>Chữ trong bài ({data.items.length})</h2><Button disabled={!editable || blocked} onClick={() => setEditingItems(true)}>Chọn và sắp chữ</Button></div>}
    {data && !data.items.length && <EmptyState title="Chưa chọn chữ cho bài">Chọn và sắp chữ trước khi thêm từ ghép và ví dụ.</EmptyState>}
    <nav className="kanji-group-nav" aria-label="Chọn chữ để biên soạn">{data?.items.map(i => <Button key={i.entry.id} aria-pressed={i.entry.id === selected?.entry.id} onClick={() => setParams({ kanji: i.entry.id })}><span lang="ja">{i.entry.character}</span> {i.entry.hanViet}</Button>)}</nav>
    {selected && <section aria-label={`Nội dung chữ ${selected.entry.character}`}><div className="content-heading kanji-character-heading"><h2><span className="kanji-glyph" lang="ja">{selected.entry.character}</span> {selected.entry.hanViet}</h2><KanjiMemoryIllustration character={selected.entry.character} /><Button variant="primary" disabled={!editable || blocked} onClick={() => setEditor(selected.entry.id)}>Sửa từ ghép và ví dụ</Button></div>
      {!editable && <Feedback>Chỉ Admin có thể sửa bài đã xuất bản. Nội dung lưu trữ không thể sửa.</Feedback>}
      <h3>Từ ghép ({group?.vocabulary.length ?? 0})</h3><KanjiReadingGroups entry={selected.entry} vocabulary={group?.vocabulary ?? []} renderWord={v => <div><strong lang="ja">{v.entry.surface} · {v.entry.reading}</strong><p>{v.entry.meaningVi}</p><Link to={`/admin/vocabulary?query=${encodeURIComponent(v.entry.surface)}`}>Sửa từ trong thư viện</Link>{v.category && !/^(on|kun)$/i.test(v.category) && <p><small>{v.category}</small></p>}</div>} />
      {!group?.vocabulary.length && <p>Chưa có từ ghép trong nhóm này.</p>}
      <h3>Ví dụ ({group?.examples.length ?? 0})</h3>{group?.examples.map((e, i) => <figure key={e.id ?? i}><p lang="ja" className="kanji-source-sentence">{e.sentenceJa}</p><p lang="ja">{e.reading}</p><figcaption>{e.translationVi}</figcaption></figure>)}
      {!group?.examples.length && <p>Chưa có ví dụ trong nhóm này.</p>}
    </section>}
    {editor && data && <GroupEditor key={editor} content={data} kanjiId={editor} onClose={() => setEditor(null)} onUncertain={() => setBlocked(true)} onSaved={() => { setEditor(null); setNotice('Đã lưu từ ghép và ví dụ.'); r.reload() }} />}
    {editingItems && data && <KanjiItemsEditor content={data} onClose={() => setEditingItems(false)} onUncertain={() => setBlocked(true)} onSaved={() => { setEditingItems(false); setNotice('Đã lưu chữ trong bài.'); r.reload() }} />}
  </section>
}

function GroupEditor({ content, kanjiId, onClose, onSaved, onUncertain }: { content: KanjiContent; kanjiId: string; onClose: () => void; onSaved: () => void; onUncertain: () => void }) {
  const k = content.items.find(i => i.entry.id === kanjiId)!.entry
  const original = content.groups.find(g => g.kanjiId === kanjiId)
  const [vocabulary, setVocabulary] = useState<VocabularyLink[]>(() => original?.vocabulary ?? [])
  const [examples, setExamples] = useState<ContentExample[]>(() => original?.examples ?? [])
  const [query, setQuery] = useState('')
  const [page, setPage] = useState(1)
  const catalog = useEditorialRead(`admin/kanji/${kanjiId}/vocabulary?${new URLSearchParams({ query, page: String(page), pageSize: '20' })}`, readVocabularyPage)
  function changeExample(index: number, patch: Partial<ContentExample>) { setExamples(all => all.map((e, i) => i === index ? { ...e, ...patch } : e)) }
  function move(index: number, step: number) { const next = [...vocabulary]; [next[index], next[index + step]] = [next[index + step], next[index]]; setVocabulary(next) }
  return <MutationDialog title={`Từ ghép và ví dụ của ${k.character}`} onClose={onClose} onSaved={onSaved} onUncertain={onUncertain} onSave={() => {
    const edited: KanjiGroup = { kanjiId, vocabulary, examples }
    const groups = content.items.map(({ entry }) => entry.id === kanjiId ? edited : content.groups.find(g => g.kanjiId === entry.id)).filter((g): g is KanjiGroup => !!g)
    return authSession.curriculumRequest(`admin/kanji-lessons/${content.lesson.id}/content`, 'PUT', { version: content.lesson.version,
      groups: groups.map(g => ({ kanjiId: g.kanjiId, vocabulary: g.vocabulary.map((v, i) => ({ vocabularyId: v.entry.id, sortOrder: i, category: v.category })),
        examples: g.examples.map((e, i) => ({ sentenceJa: e.sentenceJa, reading: e.reading, translationVi: e.translationVi, sortOrder: i })) })) })
  }}>
    <datalist id="kanji-reading-categories"><option value="On" /><option value="Kun" /></datalist>
    <h3>Từ ghép đã chọn ({vocabulary.length})</h3><ol className="kanji-compound-editor">{vocabulary.map((v, i) => <li key={v.entry.id}><p lang="ja">{v.entry.surface} · {v.entry.reading}</p><p>{v.entry.meaningVi}</p>
      <div className="field"><label htmlFor={`kanji-category-${i}`}>Nhóm âm của {v.entry.surface}</label><input id={`kanji-category-${i}`} name={`category-${i}`} list="kanji-reading-categories" autoComplete="off" maxLength={80} value={v.category ?? ''} onChange={e => setVocabulary(all => all.map((w, at) => at === i ? { ...w, category: e.target.value || null } : w))} /></div>
      <div className="content-actions"><Button disabled={i === 0} onClick={() => move(i, -1)} aria-label={`Đưa từ ${v.entry.surface} lên`}>Lên</Button><Button disabled={i === vocabulary.length - 1} onClick={() => move(i, 1)} aria-label={`Đưa từ ${v.entry.surface} xuống`}>Xuống</Button><Button onClick={() => setVocabulary(all => all.filter(w => w.entry.id !== v.entry.id))}>Bỏ từ {v.entry.surface}</Button></div>
    </li>)}</ol>
    <p>Tạo từ và liên kết chữ trong Thư viện từ vựng trước, rồi chọn từ vào bài tại đây.</p>
    <div className="field"><label htmlFor="kanji-compound-search">Tìm từ ghép đã liên kết</label><input id="kanji-compound-search" name="query" type="search" autoComplete="off" value={query} maxLength={100} onChange={e => { setQuery(e.target.value); setPage(1) }} onKeyDown={e => { if (e.key === 'Enter') e.preventDefault() }} /></div>
    {catalog.loading && <LoadingState />}{catalog.error && <Feedback kind="error">{catalog.error}</Feedback>}
    <ul className="kanji-picker-results">{catalog.data?.items.filter(w => !vocabulary.some(v => v.entry.id === w.id)).map(w => <li key={w.id}><Button disabled={vocabulary.length >= 30} onClick={() => setVocabulary(all => [...all, { entry: w, sortOrder: all.length, category: null }])}>Thêm từ {w.surface} · {w.reading}</Button></li>)}</ul>
    {catalog.data && <div className="content-actions"><Button disabled={page <= 1} onClick={() => setPage(x => x - 1)}>Trang từ trước</Button><span>Trang {page}</span><Button disabled={page * catalog.data.pageSize >= catalog.data.total} onClick={() => setPage(x => x + 1)}>Trang từ sau</Button></div>}
    <h3>Ví dụ ({examples.length})</h3>{examples.map((e, i) => <section className="kanji-example-editor" key={i}><h4>Ví dụ {i + 1}</h4>
      <div className="field"><label htmlFor={`kanji-example-${i}-sentence`}>Câu Nhật {i + 1}</label><textarea id={`kanji-example-${i}-sentence`} name={`sentence-${i}`} lang="ja" autoComplete="off" required maxLength={2000} value={e.sentenceJa} onChange={v => changeExample(i, { sentenceJa: v.target.value })} /></div>
      <div className="field"><label htmlFor={`kanji-example-${i}-reading`}>Cách đọc câu {i + 1}</label><textarea id={`kanji-example-${i}-reading`} name={`reading-${i}`} lang="ja" autoComplete="off" required maxLength={2000} value={e.reading} onChange={v => changeExample(i, { reading: v.target.value })} /></div>
      <div className="field"><label htmlFor={`kanji-example-${i}-translation`}>Bản dịch ví dụ {i + 1}</label><textarea id={`kanji-example-${i}-translation`} name={`translation-${i}`} autoComplete="off" required maxLength={2000} value={e.translationVi} onChange={v => changeExample(i, { translationVi: v.target.value })} /></div>
      <Button onClick={() => setExamples(all => all.filter((_, at) => at !== i))}>Bỏ ví dụ {i + 1}</Button>
    </section>)}
    <Button disabled={examples.length >= 20} onClick={() => setExamples(all => [...all, { sentenceJa: '', reading: '', translationVi: '', sortOrder: all.length, segments: [] }])}>Thêm ví dụ</Button>
  </MutationDialog>
}
