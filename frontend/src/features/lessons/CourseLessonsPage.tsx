import { MotionToggle } from './MotionToggle'
import { CourseProgress } from './CourseProgress'
import { useEffect } from 'react'
import { Link, useParams, useSearchParams } from 'react-router-dom'
import { Button } from '../../shared/ui/Button'
import { EmptyState, LoadingState } from '../../shared/ui/Feedback'
import { LearningDenied, LearningError } from './LearningFeedback'
import { learningPage, learningQuery, readPublishedPage, useLearningRead } from './learning-api'
import { LearningPagination, LearningSearch } from './LearningListControls'
import { LessonMap } from './LessonMap'
import './learning.css'
import { StudyScene } from './StudyScene'

export function CourseLessonsPage() {
  const { courseId } = useParams()
  const [params, setParams] = useSearchParams()
  const page = learningPage(params.get('page'))
  const query = learningQuery(params.get('q'))
  const list = params.get('view') === 'list'
  const resource = useLearningRead(`courses/${courseId}/lessons?${new URLSearchParams({ page: String(page), pageSize: '20', query })}`, readPublishedPage)
  useEffect(() => { document.title = 'Lộ trình bài học · Kotoba' }, [])
  if (!resource.allowed) return <LearningDenied />
  function navigate(nextPage: number, nextQuery = query, nextList = list) {
    setParams({ ...(nextQuery ? { q: nextQuery } : {}), ...(nextPage > 1 ? { page: String(nextPage) } : {}), ...(nextList ? { view: 'list' } : {}) })
  }
  return <section className="learning-course" aria-labelledby="learning-course-heading">
    <Link className="text-link" to="/learn">Về các khóa học</Link>
    <div className="learning-section-heading course-map-heading"><StudyScene /><MotionToggle /><div><p className="study-kicker">Đi một vòng, học thêm một chút</p><h1 id="learning-course-heading">Lộ trình bài học</h1><p>Chọn bất kỳ bài nào. Bạn không cần hoàn thành bài trước để học bài sau.</p></div></div>
    <CourseProgress key={courseId} courseId={courseId!} />
    <LearningSearch query={query} label="Tìm bài học theo tên hoặc đường dẫn" onSearch={q => navigate(1, q)} />
    <div className="learning-view-toggle" role="group" aria-label="Cách xem bài học">
      <Button aria-pressed={!list} onClick={() => navigate(page, query, false)}>Bản đồ</Button><Button aria-pressed={list} onClick={() => navigate(page, query, true)}>Danh sách</Button>
    </div>
    {resource.loading && <LoadingState>Đang tải bài học…</LoadingState>}
    {resource.error && <LearningError error={resource.error} status={resource.status} retry={resource.reload} />}
    {resource.data && (resource.data.items.length ? list ? <ol className="learning-lesson-list" start={(page - 1) * resource.data.pageSize + 1}>
      {resource.data.items.map(lesson => <li key={lesson.id}><div><h2><Link to={`/learn/lessons/${lesson.id}`}>{lesson.title}</Link></h2>{lesson.summary && <p className="learning-prose">{lesson.summary}</p>}</div><Link className="button secondary" to={`/learn/lessons/${lesson.id}`} aria-label={`Học ${lesson.title}`}>Vào học</Link></li>)}
    </ol> : <LessonMap lessons={resource.data.items} offset={(page - 1) * resource.data.pageSize} />
      : <EmptyState title={query ? 'Chưa tìm thấy bài phù hợp' : 'Các bài học đang được chuẩn bị'}>{query ? 'Thử tên bài hoặc từ khóa khác.' : 'Khóa học chưa có bài được xuất bản. Bạn có thể quay lại chọn khóa khác.'}</EmptyState>)}
    {resource.data && <LearningPagination page={page} pageSize={resource.data.pageSize} total={resource.data.total} loading={resource.loading} onPage={navigate} />}
  </section>
}
