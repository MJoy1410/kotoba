import { Link } from 'react-router-dom'
import { readLearningContent, readPublishedPage, useLearningRead } from './learning-api'
import { StudyIcon } from '../../shared/layout/StudyIcon'

export function StudyPreview({ courseId }: { courseId: string }) {
  const lessons = useLearningRead(`courses/${courseId}/lessons?page=1&pageSize=1`, readPublishedPage)
  const first = lessons.data?.items[0]
  return first ? <LessonPreview lessonId={first.id} /> : null
}
function LessonPreview({ lessonId }: { lessonId: string }) {
  const resource = useLearningRead(`lessons/${lessonId}/content`, readLearningContent)
  const data = resource.data
  if (!data) return null
  const word = data.vocabulary[0]?.entry
  return <section className="study-preview" aria-label="Khám phá một bài học">
    <div className="study-first-lesson"><p className="study-kicker"><StudyIcon name="book" />Một bài để bắt đầu</p><h2>{data.lesson.title}</h2>
      {data.lesson.summary && <p>{data.lesson.summary}</p>}<div className="study-lesson-counts"><span>{data.vocabulary.length} từ vựng</span><span>{data.grammar.length} mẫu ngữ pháp</span></div>
      <Link className="button primary" to={`/learn/lessons/${lessonId}`}>Khám phá bài này <span aria-hidden="true">→</span></Link></div>
    {word && <div className="study-word-preview"><p className="study-kicker">Gặp một từ mới</p><p className="study-word-surface" lang="ja">{word.surface}</p><p lang="ja">{word.reading}</p><p className="study-word-meaning">{word.meaningVi}</p><Link to={`/learn/lessons/${lessonId}`}>Học từ này trong bài</Link></div>}
  </section>
}
