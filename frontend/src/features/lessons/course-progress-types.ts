export type CourseProgressData = { courseId: string; totalLessons: number; completedLessons: number; percent: number }
export function readCourseProgress(value: unknown): CourseProgressData {
  const p = value as CourseProgressData
  if (!p || typeof p.courseId !== 'string' || !Number.isInteger(p.totalLessons) || p.totalLessons < 0
    || !Number.isInteger(p.completedLessons) || p.completedLessons < 0 || p.completedLessons > p.totalLessons
    || !Number.isFinite(p.percent) || p.percent < 0 || p.percent > 100) throw new Error('Chưa đọc được tiến độ khóa học.')
  return p
}
