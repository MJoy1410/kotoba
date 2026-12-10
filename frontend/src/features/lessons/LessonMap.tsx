import type { CSSProperties } from 'react'
import { Link } from 'react-router-dom'
import type { PublishedLesson } from './learning-api'
import shiba from '../../assets/shiba-head.webp'

const positions = [0.32, 0.68, 0.5, 0.28, 0.65]
export function LessonMap({ lessons, offset }: { lessons: PublishedLesson[]; offset: number }) {
  const height = lessons.length * 185 + 45
  const centers = lessons.map((_, i) => ({ x: positions[i % positions.length] * 640, y: i * 185 + 48 }))
  const path = centers.map((p, i) => i === 0 ? `M${p.x},${p.y}` : `C${centers[i - 1].x},${p.y - 90} ${p.x},${p.y - 90} ${p.x},${p.y}`).join(' ')
  return <div className="lesson-map">
    <svg className="lesson-map-trail" viewBox={`0 0 640 ${height}`} preserveAspectRatio="none" aria-hidden="true"><path d={path} /></svg>
    <ol className="lesson-stations" start={offset + 1}>
      {lessons.map((lesson, index) => <li key={lesson.id} style={{ '--station-x': `${positions[index % positions.length] * 100}%` } as CSSProperties}>
        <Link className="lesson-station" to={`/learn/lessons/${lesson.id}`}>
          <span className="station-platform" aria-hidden="true">{offset + index + 1}</span>
          {index === 0 && <img className="station-shiba" src={shiba} alt="" width="58" height="58" />}
          <span className="station-title">{lesson.title}</span><span className="station-available">Có thể học</span>
        </Link>
      </li>)}
    </ol>
  </div>
}
