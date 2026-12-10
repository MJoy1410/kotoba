import { useEffect } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { useAuth } from '../auth/use-auth'
import { EmptyState, LoadingState } from '../../shared/ui/Feedback'
import shiba from '../../assets/shiba-study.webp'
import { LearningDenied, LearningError } from './LearningFeedback'
import { learningPage, learningQuery, readPublishedPage, useLearningRead } from './learning-api'
import { LearningPagination, LearningSearch } from './LearningListControls'
import './learning.css'

export function CoursesPage() {
  const { user } = useAuth()
  const [params, setParams] = useSearchParams()
  const page = learningPage(params.get('page'))
  const query = learningQuery(params.get('q'))
  const resource = useLearningRead(`courses?${new URLSearchParams({ page: String(page), pageSize: '12', query })}`, readPublishedPage)
  useEffect(() => { document.title = 'Góc học tập · Kotoba' }, [])
  if (!resource.allowed) return <LearningDenied />
  function navigate(nextPage: number, nextQuery = query) {
    setParams({ ...(nextQuery ? { q: nextQuery } : {}), ...(nextPage > 1 ? { page: String(nextPage) } : {}) })
  }
  return <section className="learning-home" aria-labelledby="learning-home-heading">
    <div className="learning-hero"><div><p className="form-greeting" lang="ja">こんにちは！</p>
      <h1 id="learning-home-heading">Chào {user?.displayName},<br />mừng bạn đến với Kotoba.</h1>
      <p>Chọn một khóa học và bắt đầu từ bài bạn muốn học hôm nay.</p></div>
      <img className="learning-shiba" src={shiba} alt="" width="180" height="180" />
    </div>
    <div className="learning-section-heading"><h2>Các khóa học</h2><p>Học theo nhịp của bạn.</p></div>
    <LearningSearch query={query} label="Tìm khóa học theo tên hoặc đường dẫn" onSearch={q => navigate(1, q)} />
    {resource.loading && <LoadingState>Đang tải khóa học…</LoadingState>}
    {resource.error && <LearningError error={resource.error} status={resource.status} retry={resource.reload} />}
    {resource.data && (resource.data.items.length ? <ul className="learning-courses">{resource.data.items.map(course => <li key={course.id}>
      <span className="learning-level">{course.jlptLevel}</span><h3><Link to={`/learn/courses/${course.id}`}>{course.title}</Link></h3>
      {course.description && <p className="learning-prose">{course.description}</p>}<Link className="button secondary" to={`/learn/courses/${course.id}`} aria-label={`Chọn bài trong ${course.title}`}>Chọn bài học</Link>
    </li>)}</ul> : <EmptyState title={query ? 'Chưa tìm thấy khóa học phù hợp' : 'Bài học đang được chuẩn bị'}
      action={query ? <button className="text-link learning-link-button" type="button" onClick={() => navigate(1, '')}>Xóa từ khóa</button> : undefined}>
      {query ? 'Thử tên hoặc từ khóa khác để tìm khóa học.' : 'Khi nội dung được xuất bản, bạn sẽ tìm thấy bài học tại đây.'}
    </EmptyState>)}
    {resource.data && <LearningPagination page={page} pageSize={resource.data.pageSize} total={resource.data.total} loading={resource.loading} onPage={navigate} />}
  </section>
}
