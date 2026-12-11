import { useLearningRead } from './learning-api'
import { Button } from '../../shared/ui/Button'
import './personal-learning.css'

import { readCourseProgress } from './course-progress-types'
import type { CourseProgressData } from './course-progress-types'
const number = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 2 })
export function PercentBar({ percent, label }: { percent: number; label: string }) {
  return <div className="learning-percent"><span>{label}</span><strong>{number.format(percent)}%</strong><progress aria-label={label} value={percent} max={100} /></div>
}
export function CourseProgressSummary({ data }: { data: CourseProgressData }) {
  return <section className="course-progress-summary" aria-label="Tiến độ khóa học">
    <PercentBar label="Tiến độ khóa học" percent={data.percent} />
    <p>{data.completedLessons}/{data.totalLessons} bài đã hoàn thành</p>
  </section>
}
export function CourseProgress({ courseId }: { courseId: string }) {
  const r = useLearningRead(`courses/${courseId}/personal`, readCourseProgress)
  return <>{r.loading && <p role="status">Đang tải tiến độ khóa học…</p>}{r.error && <div role="alert"><p>{r.error}</p><Button onClick={r.reload}>Tải lại tiến độ khóa học</Button></div>}{r.data && <CourseProgressSummary data={r.data} />}</>
}
