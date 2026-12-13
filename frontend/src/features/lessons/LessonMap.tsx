import { Link } from 'react-router-dom'
import shiba from '../../assets/shiba-head.webp'
import './lesson-map.css'

function Landscape() {
  return <svg className="journey-landscape" viewBox="0 0 1200 400" preserveAspectRatio="xMidYMax slice" aria-hidden="true">
    <circle className="journey-sun" cx="960" cy="90" r="36" fill="#f8ce7b" />
    <g className="journey-clouds" fill="#fffefa"><path d="M760 80h100a25 25 0 0 0-48-12 28 28 0 0 0-52 12ZM1030 145h100a25 25 0 0 0-48-12 28 28 0 0 0-52 12Z" /></g>
    <path d="M0 320Q160 210 340 310T680 300T1020 280T1300 300V400H0Z" fill="#dcebdc" />
    <path d="m780 320 100-150 110 150" fill="#a5cfc0" /><path d="m853 211 27-41 30 41-16-7-14 10-13-11Z" fill="#fffefa" />
    <path d="M0 365Q200 290 410 360T820 350T1250 335V400H0Z" fill="#c9dfcf" />
    <g fill="#efb0a3"><ellipse cx="1100" cy="255" rx="5" ry="11" transform="rotate(30 1100 255)" /><ellipse cx="740" cy="135" rx="4" ry="9" transform="rotate(-35 740 135)" /></g>
  </svg>
}
export function LessonMap({ lessons, offset, lessonBasePath = '/learn/lessons' }: { lessons: { id: string; title: string; summary?: string | null }[]; offset: number; lessonBasePath?: string }) {
  const solo = lessons.length === 1
  const rows = Math.ceil(lessons.length / 3)
  const centers = lessons.map((_, i) => ({ x: (Math.floor(i / 3) % 2 ? 2 - i % 3 : i % 3) * 333 + 166, y: Math.floor(i / 3) * 240 + 98 }))
  const trail = centers.map((p, i) => !i ? `M${p.x} ${p.y}` : p.y === centers[i - 1].y ? `L${p.x} ${p.y}` : `C${p.x > 500 ? 990 : 10} ${centers[i - 1].y + 75} ${p.x > 500 ? 990 : 10} ${p.y - 75} ${p.x} ${p.y}`).join(' ')
  return <div className={`journey-map${solo ? ' journey-solo' : ''}`} aria-label="Bản đồ các bài học">
    <Landscape />
    <svg className="journey-trail" viewBox={`0 0 ${solo ? 1200 : 1000} ${solo ? 400 : rows * 240 + 20}`} preserveAspectRatio="none" aria-hidden="true"><path className="journey-trail-base" d={solo ? 'M500 420C510 270 750 360 820 250S1120 230 1220 120' : trail} /><path className="journey-trail-line" d={solo ? 'M500 420C510 270 750 360 820 250S1120 230 1220 120' : trail} /></svg>
    <ol className="journey-stops" start={offset + 1}>
      {lessons.map((lesson, index) => <li key={lesson.id} style={solo ? undefined : { gridColumn: Math.floor(index / 3) % 2 ? 3 - index % 3 : index % 3 + 1, gridRow: Math.floor(index / 3) + 1 }}>
        <Link className="lesson-station journey-station" to={`${lessonBasePath}/${lesson.id}`} aria-label={`Học ${lesson.title}`}>
          <div className="journey-marker" aria-hidden="true"><span className="journey-platform">{String(offset + index + 1).padStart(2, '0')}</span>{index === 0 && <img className="journey-guide" src={shiba} alt="" width="96" height="96" />}</div>
          <div className="journey-copy">{solo && <span className="journey-eyebrow">Bài {String(offset + 1).padStart(2, '0')}</span>}<h2>{lesson.title}</h2>{solo && lesson.summary && <p>{lesson.summary}</p>}<span className="journey-enter">Vào học <span aria-hidden="true">↗</span></span></div>
        </Link>
      </li>)}
    </ol>
  </div>
}
