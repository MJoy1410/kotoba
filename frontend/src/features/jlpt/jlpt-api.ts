import { isJlptLevel } from '../curriculum/jlpt-levels'

export interface JlptLevelSummary {
  level: string
  vocabCount: number
  kanjiCount: number
  grammarCount: number
  courseId: string | null
  kanjiCourseId: string | null
}

const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i
const invalid = () => new Error('Dữ liệu JLPT không hợp lệ. Hãy tải lại trang.')

function isCount(value: unknown): value is number {
  return typeof value === 'number' && Number.isInteger(value) && value >= 0
}

function isOptionalId(value: unknown): value is string | null {
  return value === null || (typeof value === 'string' && uuid.test(value))
}

/** Validates the GET /api/jlpt payload instead of trusting an unchecked cast. */
export function readJlptSummaries(value: unknown): JlptLevelSummary[] {
  if (!Array.isArray(value) || value.length > 5) throw invalid()
  return value.map((row: unknown) => {
    if (!row || typeof row !== 'object') throw invalid()
    const v = row as Record<string, unknown>
    if (!isJlptLevel(v.level) || !isCount(v.vocabCount) || !isCount(v.kanjiCount) || !isCount(v.grammarCount)
      || !isOptionalId(v.courseId) || !isOptionalId(v.kanjiCourseId)) throw invalid()
    return {
      level: v.level,
      vocabCount: v.vocabCount,
      kanjiCount: v.kanjiCount,
      grammarCount: v.grammarCount,
      courseId: v.courseId,
      kanjiCourseId: v.kanjiCourseId,
    }
  })
}
