import { KanjiCharacterTabs } from './KanjiCharacterTabs'
import { LessonMap } from '../lessons/LessonMap'
import { StudyScene } from '../lessons/StudyScene'
import { MotionToggle } from '../lessons/MotionToggle'
import { CourseProgress } from '../lessons/CourseProgress'
import { PersonalLearning } from '../lessons/PersonalLearning'
import { LessonMediaPanel } from '../media/LessonMediaPanel'
import { useState } from 'react'
import { Link, useParams, useSearchParams } from 'react-router-dom'
import { Button } from '../../shared/ui/Button'
import { EmptyState, LoadingState } from '../../shared/ui/Feedback'
import { LearningError } from '../lessons/LearningFeedback'
import { readPublishedPage, useLearningRead } from '../lessons/learning-api'
import { WordLookup } from '../lessons/WordLookup'
import { readVocabularyPage } from '../curriculum/content-types'
import { readContent, readKanji, readLessonPage } from './types'
import type { Kanji } from './types'
import { KanjiMemoryIllustration } from './KanjiReadingGroups'
import '../lessons/learning.css'
import './kanji.css'

function KanjiReadings({ entry }: { entry: Kanji }) {
  return <><dl className="kanji-readings"><div><dt>Âm On</dt><dd lang="ja">{entry.onReadings.join('、') || 'Chưa có âm On'}</dd></div><div><dt>Âm Kun</dt><dd lang="ja">{entry.kunReadings.join('、') || 'Chưa có âm Kun'}</dd></div></dl>
    <p>{entry.meaningVi}</p>{entry.strokeCount && <p>{entry.strokeCount} nét</p>}{entry.mnemonic && <p>{entry.mnemonic}</p>}</>
}

function usePage() {
  const [params, setParams] = useSearchParams()
  const n = Number(params.get('page') ?? 1)
  const page = Number.isInteger(n) && n > 0 && n <= 100000 ? n : 1
  return { page, change: (p: number) => setParams(v => { v.set('page', String(p)); return v }) }
}
function Pager({ page, total, size, change }: { page: number; total: number; size: number; change: (p: number) => void }) {
  return <nav className="content-actions" aria-label="Phân trang"><Button disabled={page <= 1} onClick={() => change(page - 1)}>Trang trước</Button><span>Trang {page}</span><Button disabled={page * size >= total} onClick={() => change(page + 1)}>Trang sau</Button></nav>
}

export function KanjiCoursesPage() {
  const p = usePage()
  const r = useLearningRead(`courses?kind=Kanji&page=${p.page}&pageSize=20`, readPublishedPage)
  return <section className="kanji-reader"><h1>Học kanji</h1><p>Chọn khóa học để mở lộ trình kanji riêng của bạn.</p>
    {r.loading && <LoadingState />}{r.error && <LearningError error={r.error} status={r.status} retry={r.reload} />}
    {r.data?.total === 0 && <EmptyState title="Chưa có khóa học xuất bản">Hãy quay lại khi khóa học sẵn sàng.</EmptyState>}
    <ul className="content-list">{r.data?.items.map(c => <li key={c.id}><h2><Link to={`/learn/kanji/courses/${c.id}`}>{c.title}</Link></h2><p>{c.description}</p></li>)}</ul>
    {r.data && <Pager page={p.page} total={r.data.total} size={r.data.pageSize} change={p.change} />}
  </section>
}

export function KanjiCoursePage() {
  const { courseId } = useParams()
  const p = usePage()
  const [params, setParams] = useSearchParams()
  const list = params.get('view') === 'list'
  const r = useLearningRead(`courses/${courseId}/kanji-lessons?page=${p.page}&pageSize=20`, readLessonPage)
  return <section className="learning-course kanji-learning-course"><Link to="/learn#courses">Các khóa học</Link>
    <div className="learning-section-heading course-map-heading"><StudyScene /><MotionToggle /><div><p className="study-kicker">Từng nét chữ, từng bước tiến</p><h1>Lộ trình kanji</h1><p>Chọn bài bạn muốn học hôm nay.</p></div></div>
    <CourseProgress key={courseId} courseId={courseId!} />
    <div className="learning-view-toggle" role="group" aria-label="Cách xem bài học"><Button aria-pressed={!list} onClick={() => setParams(v => { v.delete('view'); return v })}>Bản đồ</Button><Button aria-pressed={list} onClick={() => setParams(v => { v.set('view', 'list'); return v })}>Danh sách</Button></div>
    {r.loading && <LoadingState />}{r.error && <LearningError error={r.error} status={r.status} retry={r.reload} />}
    {r.data?.total === 0 && <EmptyState title="Chưa có bài kanji xuất bản">Khóa học này chưa có bài kanji để học.</EmptyState>}
    {r.data && (list ? <ol className="learning-lesson-list">{r.data.items.map(l => <li key={l.id}><div><h2><Link to={`/learn/kanji/lessons/${l.id}`}>{l.title}</Link></h2><p>{l.description}</p></div><Link className="button secondary" to={`/learn/kanji/lessons/${l.id}`}>Vào học</Link></li>)}</ol> : r.data.items.length > 0 && <LessonMap lessons={r.data.items.map(l => ({ ...l, summary: l.description }))} offset={(p.page - 1) * r.data.pageSize} lessonBasePath="/learn/kanji/lessons" />)}
    {r.data && <Pager page={p.page} total={r.data.total} size={r.data.pageSize} change={p.change} />}
  </section>
}

export function KanjiLessonPage() {
  const { lessonId } = useParams()
  const [params, setParams] = useSearchParams()
  const documents = params.get('tab') === 'media'
  const r = useLearningRead(`kanji-lessons/${lessonId}`, readContent)
  const [lookup, setLookup] = useState<{ id: string; opener: HTMLElement } | null>(null)
  const words = new Map(r.data?.groups.flatMap(g => g.vocabulary.map(v => [v.entry.id, v.entry] as const)))
  return <section className="kanji-reader kanji-lesson-reader"><Link to={r.data ? `/learn/kanji/courses/${r.data.lesson.courseId}` : '/learn/kanji'}>Về danh sách bài kanji</Link><h1>{r.data?.lesson.title ?? 'Bài kanji'}</h1>
    {r.loading && <LoadingState />}{r.error && <LearningError error={r.error} status={r.status} retry={r.reload} />}
    {r.data && <><p>{r.data.lesson.description}</p><PersonalLearning key={r.identity} lessonId={lessonId!} kanji /><nav className="kanji-group-nav" aria-label="Nội dung bài kanji"><Button aria-pressed={!documents} onClick={() => setParams(p => { p.delete('tab'); return p }, { preventScrollReset: true })}>Chữ và từ ghép</Button><Button aria-pressed={documents} onClick={() => setParams(p => { p.set('tab', 'media'); return p }, { preventScrollReset: true })}>Tài liệu PDF</Button></nav>{documents ? <LessonMediaPanel key={r.identity} lessonId={lessonId!} kanji /> : <KanjiCharacterTabs content={r.data} onLookup={(id, opener) => setLookup({ id, opener })} />}</>}
    {lookup && <WordLookup key={lookup.id} id={lookup.id} opener={lookup.opener} furigana words={words} onClose={() => setLookup(null)} />}
  </section>
}

export function KanjiDetailPage() {
  const { kanjiId } = useParams()
  const p = usePage()
  const r = useLearningRead(`kanji/${kanjiId}`, readKanji)
  const words = useLearningRead(`kanji/${kanjiId}/vocabulary?page=${p.page}&pageSize=20`, readVocabularyPage)
  const [lookup, setLookup] = useState<{ id: string; opener: HTMLElement } | null>(null)
  return <section className="kanji-reader"><Link to="/learn/kanji">Về học kanji</Link><h1>{r.data ? `Kanji ${r.data.character} · ${r.data.hanViet}` : 'Chi tiết kanji'}</h1>
    {r.loading && <LoadingState />}{r.error && <LearningError error={r.error} status={r.status} retry={r.reload} />}
    {r.data && <><span className="kanji-detail-glyph" lang="ja" aria-hidden="true">{r.data.character}</span><KanjiMemoryIllustration character={r.data.character} /><KanjiReadings entry={r.data} /><h2>Từ có chữ này</h2>
      {words.loading && <LoadingState />}{words.error && <LearningError error={words.error} status={words.status} retry={words.reload} />}
      {words.data?.total === 0 && <EmptyState title="Chưa có từ liên quan được xuất bản">Bạn có thể tiếp tục học các chữ khác.</EmptyState>}
      <ul className="content-list">{words.data?.items.map(w => <li key={w.id}><Button onClick={e => setLookup({ id: w.id, opener: e.currentTarget })}><span lang="ja">{w.surface} · {w.reading}</span></Button><p>{w.meaningVi}</p></li>)}</ul>
      {words.data && <Pager page={p.page} total={words.data.total} size={words.data.pageSize} change={p.change} />}
    </>}
    {lookup && <WordLookup key={lookup.id} id={lookup.id} opener={lookup.opener} furigana words={new Map(words.data?.items.map(w => [w.id, w]))} onClose={() => setLookup(null)} />}
  </section>
}
