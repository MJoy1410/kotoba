import { PersonalLearning } from './PersonalLearning'
import { LessonMediaPanel } from '../media/LessonMediaPanel'
import { useEffect, useMemo, useRef, useState } from 'react'
import { Link, useParams, useSearchParams } from 'react-router-dom'
import { Button } from '../../shared/ui/Button'
import { EmptyState, LoadingState } from '../../shared/ui/Feedback'
import { AnnotatedExample } from './AnnotatedExample'
import { LearningDenied, LearningError } from './LearningFeedback'
import { learningQuery, matchesWord, readLearningContent, useLearningRead } from './learning-api'
import { LearningSearch } from './LearningListControls'
import { WordLookup } from './WordLookup'
import './learning.css'

export function LessonPage() {
  const { lessonId } = useParams()
  const [params, setParams] = useSearchParams()
  const activeTab = params.get('tab') === 'media' ? 'media' : params.get('tab') === 'grammar' ? 'grammar' : 'words'
  const grammar = activeTab === 'grammar'
  const furigana = params.get('furigana') !== 'off'
  const query = learningQuery(params.get('q'))
  const resource = useLearningRead(`lessons/${lessonId}/content`, readLearningContent)
  const data = resource.data
  const words = useMemo(() => new Map(data?.vocabulary.map(v => [v.entry.id, v.entry]) ?? []), [data])
  const [lookup, setLookup] = useState<{ id: string; opener: HTMLButtonElement; context: string } | null>(null)
  const tabs = useRef<(HTMLButtonElement | null)[]>([])
  useEffect(() => { document.title = `${data?.lesson.title ?? 'Bài học'} · Kotoba` }, [data?.lesson.title])
  if (!resource.allowed) return <LearningDenied />
  function tab(next: 'words' | 'grammar' | 'media') {
    const p = new URLSearchParams(params)
    if (next === 'words') p.delete('tab'); else p.set('tab', next)
    setParams(p, { preventScrollReset: true })
  }
  function onLookup(id: string, opener: HTMLButtonElement) { setLookup({ id, opener, context: resource.identity }) }
  const filtered = data?.vocabulary.filter(v => matchesWord(v.entry, query)) ?? []
  return <article className="learning-lesson" aria-labelledby="lesson-heading">
    <nav className="learning-breadcrumb" aria-label="Đường dẫn bài học"><Link to="/learn">Các khóa học</Link>{data && <Link to={`/learn/courses/${data.lesson.courseId}`}>Danh sách bài học</Link>}</nav>
    <div className="learning-lesson-heading"><h1 id="lesson-heading">{data?.lesson.title ?? 'Bài học'}</h1>{data?.lesson.summary && <p className="learning-prose">{data.lesson.summary}</p>}</div>
    {resource.loading && <LoadingState>Đang tải nội dung bài học…</LoadingState>}
    {resource.error && <LearningError error={resource.error} status={resource.status} retry={resource.reload} />}
    {data && <>
      <PersonalLearning key={resource.identity} lessonId={lessonId!} section={activeTab} onResume={next => tab(next === 'media' ? 'media' : next === 'grammar' ? 'grammar' : 'words')} />
      <div className="learning-reader-controls">
        <div className="lesson-tabs" role="tablist" aria-label="Nội dung bài học" onKeyDown={event => {
          const current = activeTab === 'media' ? 2 : grammar ? 1 : 0
          const next = event.key === 'Home' ? 0 : event.key === 'End' ? 2 : event.key === 'ArrowRight' ? (current + 1) % 3 : event.key === 'ArrowLeft' ? (current + 2) % 3 : null
          if (next === null) return
          event.preventDefault(); tab((['words', 'grammar', 'media'] as const)[next]); tabs.current[next]?.focus()
        }}>
          <button id="lesson-words-tab" ref={el => { tabs.current[0] = el }} role="tab" type="button" aria-selected={activeTab === 'words'} aria-controls="lesson-words-panel" tabIndex={activeTab === 'words' ? 0 : -1} onClick={() => tab('words')}>Từ vựng ({data.vocabulary.length})</button>
          <button id="lesson-grammar-tab" ref={el => { tabs.current[1] = el }} role="tab" type="button" aria-selected={grammar} aria-controls="lesson-grammar-panel" tabIndex={grammar ? 0 : -1} onClick={() => tab('grammar')}>Ngữ pháp ({data.grammar.length})</button>
          <button id="lesson-media-tab" ref={el => { tabs.current[2] = el }} role="tab" type="button" aria-selected={activeTab === 'media'} aria-controls="lesson-media-panel" tabIndex={activeTab === 'media' ? 0 : -1} onClick={() => tab('media')}>Nghe và tài liệu</button>
        </div>
        <Button className="furigana-toggle" aria-pressed={furigana} onClick={() => {
          const p = new URLSearchParams(params); if (furigana) p.set('furigana', 'off'); else p.delete('furigana'); setParams(p, { preventScrollReset: true })
        }}>Furigana: {furigana ? 'bật' : 'tắt'}</Button>
      </div>
      <section id="lesson-words-panel" role="tabpanel" aria-labelledby="lesson-words-tab" tabIndex={0} hidden={activeTab !== 'words'}>
        <LearningSearch query={query} label="Tìm cách viết, kana hoặc nghĩa trong bài" onSearch={q => { const p = new URLSearchParams(params); if (q) p.set('q', q); else p.delete('q'); setParams(p, { preventScrollReset: true }) }} />
        <p className="learning-muted" role="status">{filtered.length} / {data.vocabulary.length} từ trong bài</p>
        {filtered.length ? <ul className="learning-vocabulary">{filtered.map(({ entry, category }) => <li className="learning-word" key={entry.id}>
          {category && <p className="word-category">{category}</p>}
          <div className="learning-word-heading"><div><h2 lang="ja">{entry.surface}</h2><p className="word-reading" lang="ja">{entry.reading}</p></div><Button variant="secondary" aria-haspopup="dialog" onClick={event => onLookup(entry.id, event.currentTarget)} aria-label={`Xem từ ${entry.surface}`}>Chi tiết từ</Button></div>
          <p className="word-meaning">{entry.meaningVi}</p><p className="learning-muted">{entry.partOfSpeech}</p>
          {entry.examples.length ? entry.examples.map((example, index) => <AnnotatedExample key={example.id ?? index} example={example} furigana={furigana} words={words} onLookup={onLookup} />)
            : <p className="learning-muted">Từ này chưa có câu ví dụ.</p>}
        </li>)}</ul> : <EmptyState title={query ? 'Chưa tìm thấy từ phù hợp' : 'Bài chưa có từ vựng'}>{query ? 'Thử tìm bằng cách viết, kana hoặc nghĩa khác.' : 'Bạn có thể chuyển sang phần ngữ pháp nếu bài đã có nội dung.'}</EmptyState>}
      </section>
      <section id="lesson-grammar-panel" role="tabpanel" aria-labelledby="lesson-grammar-tab" tabIndex={0} hidden={!grammar}>
        {data.grammar.length ? data.grammar.map(point => <section className="learning-grammar" key={point.id} aria-labelledby={`grammar-${point.id}`}>
          <h2 id={`grammar-${point.id}`}>{point.title}</h2><p className="grammar-pattern" lang="ja">{point.pattern}</p><p className="learning-prose">{point.explanationVi}</p>
          {point.examples.length ? point.examples.map((example, index) => <AnnotatedExample key={example.id ?? index} example={example} furigana={furigana} words={words} onLookup={onLookup} />) : <p className="learning-muted">Mục này chưa có câu ví dụ.</p>}
        </section>) : <EmptyState title="Bài chưa có ngữ pháp">Bạn vẫn có thể học các từ trong bài.</EmptyState>}
      </section>
      <section id="lesson-media-panel" role="tabpanel" aria-labelledby="lesson-media-tab" tabIndex={0} hidden={activeTab !== 'media'}>{activeTab === 'media' && <LessonMediaPanel key={resource.identity} lessonId={lessonId!} />}</section>
      {lookup?.context === resource.identity && <WordLookup key={lookup.id} id={lookup.id} opener={lookup.opener} furigana={furigana} words={words} onClose={() => setLookup(null)} />}
    </>}
  </article>
}
