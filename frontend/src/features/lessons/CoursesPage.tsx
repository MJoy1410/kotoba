import { useEffect, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { useAuth } from '../auth/use-auth'
import { EmptyState, LoadingState } from '../../shared/ui/Feedback'
import shiba from '../../assets/shiba-study.webp'
import { LearningDenied, LearningError } from './LearningFeedback'
import { learningPage, learningQuery, readPublishedPage, useLearningRead } from './learning-api'
import { LearningPagination, LearningSearch } from './LearningListControls'
import './learning.css'
import { StudyScene } from './StudyScene'
import { StudyIcon } from '../../shared/layout/StudyIcon'
import { StudyPreview } from './StudyPreview'
import { MotionToggle } from './MotionToggle'

export function CoursesPage() {
  const { user } = useAuth()
  const [greeting, setGreeting] = useState(0)
  const [params, setParams] = useSearchParams()
  const page = learningPage(params.get('page'))
  const query = learningQuery(params.get('q'))
  const resource = useLearningRead(`courses?${new URLSearchParams({ page: String(page), pageSize: '12', query })}`, readPublishedPage)
  const preview = resource.data?.items.find(c => c.kind !== 'Kanji')
  useEffect(() => { document.title = 'Góc học tập · Kotoba' }, [])
  if (!resource.allowed) return <LearningDenied />
  function navigate(nextPage: number, nextQuery = query) {
    setParams({ ...(nextQuery ? { q: nextQuery } : {}), ...(nextPage > 1 ? { page: String(nextPage) } : {}) })
  }
  return <section className="learning-home" aria-labelledby="learning-home-heading">
    <div className="learning-hero"><MotionToggle /><StudyScene /><div className="learning-hero-copy"><p className="form-greeting" lang="ja">こんにちは！</p>
      <h1 id="learning-home-heading">Chào {user?.displayName}!<br />Hôm nay học gì?</h1>
      <p>Chọn một khóa học và bắt đầu từ bài bạn muốn học hôm nay.</p><a className="button primary hero-start" href="#courses">Khám phá bài học <span aria-hidden="true">↗</span></a></div>
      <div className="learning-mascot"><span key={greeting} className="shiba-speech" role="status">{greeting % 2 ? 'がんばって！ Cố lên nhé!' : 'Cùng học nhé!'}</span><button className="shiba-hello" type="button" aria-label="Chào Shiba" onClick={() => setGreeting(value => value + 1)}><img className="learning-shiba" src={shiba} alt="" width="280" height="210" /></button></div>
    </div>
    {!query && page === 1 && preview && <StudyPreview courseId={preview.id} />}
    <div id="courses" className="learning-section-heading"><div><p className="study-kicker">Một trang sách, một khởi đầu</p><h2>Các khóa học</h2></div><p>Học theo nhịp của bạn.</p></div>
    <LearningSearch query={query} label="Tìm khóa học theo tên hoặc đường dẫn" onSearch={q => navigate(1, q)} />
    {resource.loading && <LoadingState>Đang tải khóa học…</LoadingState>}
    {resource.error && <LearningError error={resource.error} status={resource.status} retry={resource.reload} />}
    {resource.data && (resource.data.items.length ? <ul className="learning-courses">{resource.data.items.map(course => <li key={course.id}>
      <div className="course-card-art" aria-hidden="true"><span className="course-book"><span>日本語</span><strong>{course.jlptLevel}</strong></span><span className="course-card-flower">✿</span></div><div className="course-card-copy"><span className="learning-level">{course.kind === 'Kanji' ? 'Kanji' : 'Tiếng Nhật'} · {course.jlptLevel}</span><h3><Link to={course.kind === 'Kanji' ? `/learn/kanji/courses/${course.id}` : `/learn/courses/${course.id}`}>{course.title}</Link></h3>
      {course.description && <p className="learning-prose">{course.description}</p>}<Link className="button primary" to={course.kind === 'Kanji' ? `/learn/kanji/courses/${course.id}` : `/learn/courses/${course.id}`} aria-label={`Chọn bài trong ${course.title}`}><StudyIcon name="book" />Chọn bài học <span aria-hidden="true">→</span></Link></div>
    </li>)}</ul> : <EmptyState title={query ? 'Chưa tìm thấy khóa học phù hợp' : 'Bài học đang được chuẩn bị'}
      action={query ? <button className="text-link learning-link-button" type="button" onClick={() => navigate(1, '')}>Xóa từ khóa</button> : undefined}>
      {query ? 'Thử tên hoặc từ khóa khác để tìm khóa học.' : 'Khi nội dung được xuất bản, bạn sẽ tìm thấy bài học tại đây.'}
    </EmptyState>)}
    {resource.data && <LearningPagination page={page} pageSize={resource.data.pageSize} total={resource.data.total} loading={resource.loading} onPage={navigate} />}
  </section>
}
