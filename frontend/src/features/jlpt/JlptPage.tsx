import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { useAuth } from '../auth/use-auth'
import { LoadingState } from '../../shared/ui/Feedback'
import { LearningDenied, LearningError } from '../lessons/LearningFeedback'
import { authSession } from '../auth/auth-session'
import '../lessons/learning.css'
import './jlpt.css'

interface JlptLevelSummary {
  level: string
  vocabCount: number
  kanjiCount: number
  grammarCount: number
  courseId: string | null
  kanjiCourseId: string | null
}

const levelInfo: Record<string, { name: string; color: string; description: string }> = {
  N5: { name: 'So cap 1', color: '#4ade80', description: 'Nhung kien thuc co ban nhat, danh cho nguoi moi bat dau.' },
  N4: { name: 'So cap 2', color: '#22d3ee', description: 'Mo rong von tu va ngu phap co ban trong giao tiep hang ngay.' },
  N3: { name: 'Trung cap 1', color: '#60a5fa', description: 'Hieu tieng Nhat trong nhieu tinh huong hang ngay da dang hon.' },
  N2: { name: 'Trung cap 2', color: '#a78bfa', description: 'Hieu tieng Nhat trong nhieu ngu canh, ke ca bao chi va bai giang.' },
  N1: { name: 'Cao cap', color: '#f472b6', description: 'Hieu tieng Nhat sau rong trong moi ngu canh xa hoi va hoc thuat.' },
}

function JlptLevelCard({ summary }: { summary: JlptLevelSummary }) {
  const info = levelInfo[summary.level] ?? { name: summary.level, color: '#94a3b8', description: '' }

  return (
    <article className="jlpt-level-card" style={{ '--jlpt-color': info.color } as React.CSSProperties}>
      <div className="jlpt-level-header">
        <span className="jlpt-level-badge" style={{ background: info.color }}>{summary.level}</span>
        <span className="jlpt-level-name">{info.name}</span>
      </div>
      <p className="jlpt-level-desc">{info.description}</p>
      <div className="jlpt-stats">
        <div className="jlpt-stat">
          <span className="jlpt-stat-value">{summary.vocabCount}</span>
          <span className="jlpt-stat-label">Tu vung</span>
        </div>
        <div className="jlpt-stat">
          <span className="jlpt-stat-value">{summary.kanjiCount}</span>
          <span className="jlpt-stat-label">Kanji</span>
        </div>
        <div className="jlpt-stat">
          <span className="jlpt-stat-value">{summary.grammarCount}</span>
          <span className="jlpt-stat-label">Ngu phap</span>
        </div>
      </div>
      <div className="jlpt-actions">
        {summary.courseId && (
          <Link className="button primary" to={`/learn/courses/${summary.courseId}`}>
            Hoc tu vung & ngu phap <span aria-hidden="true">{'→'}</span>
          </Link>
        )}
        {summary.kanjiCourseId && (
          <Link className="button secondary" to={`/learn/kanji/courses/${summary.kanjiCourseId}`}>
            Hoc kanji <span aria-hidden="true">{'→'}</span>
          </Link>
        )}
      </div>
    </article>
  )
}

export function JlptPage() {
  const { user } = useAuth()
  const [data, setData] = useState<JlptLevelSummary[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    document.title = 'Luyen thi JLPT · Kotoba'
  }, [])

  useEffect(() => {
    let current = true
    setLoading(true)
    setError(null)

    authSession.curriculumRequest('jlpt')
      .then((result) => {
        if (current) {
          const items = result as JlptLevelSummary[]
          if (Array.isArray(items)) {
            setData(items)
          } else {
            setError('Du lieu khong hop le.')
          }
        }
      })
      .catch((err) => {
        if (current) {
          setError(err instanceof Error ? err.message : 'Chua tai duoc du lieu.')
        }
      })
      .finally(() => {
        if (current) setLoading(false)
      })

    return () => { current = false }
  }, [])

  if (!user?.permissions.includes('learning.use')) return <LearningDenied />

  return (
    <section className="jlpt-page" aria-labelledby="jlpt-heading">
      <div className="jlpt-hero">
        <div className="jlpt-hero-copy">
          <p className="jlpt-kicker" lang="ja">Nihongo Noryoku Shiken</p>
          <h1 id="jlpt-heading">Luyen thi JLPT</h1>
          <p>
            On luyen toan dien tu vung, kanji va ngu phap cho ky thi
            Nang luc Nhat ngu (JLPT) tu cap do N5 den N1.
          </p>
        </div>
      </div>

      {loading && <LoadingState>Dang tai du lieu JLPT...</LoadingState>}
      {error && <LearningError error={error} retry={() => window.location.reload()} />}

      {data && (
        <div className="jlpt-levels">
          {data.length === 0 && (
            <p className="jlpt-empty">
              Du lieu JLPT dang duoc chuan bi. Vui long chay lenh seed:
              <code className="jlpt-code">--SeedJlptData</code>
            </p>
          )}
          {data.map((summary) => (
            <JlptLevelCard key={summary.level} summary={summary} />
          ))}
        </div>
      )}

      {data && data.length > 0 && (
        <section className="jlpt-about">
          <h2>Ve ky thi JLPT</h2>
          <div className="jlpt-about-grid">
            <div className="jlpt-about-card">
              <h3>Tu vung</h3>
              <p>Tong cong <strong>{data.reduce((s, d) => s + d.vocabCount, 0)}</strong> tu vung duoc phan bo theo 5 cap do, moi tu co cach doc, nghia va vi du kem furigana.</p>
            </div>
            <div className="jlpt-about-card">
              <h3>Kanji</h3>
              <p>Tong cong <strong>{data.reduce((s, d) => s + d.kanjiCount, 0)}</strong> chu Han voi am On, am Kun, nghia va cac tu ghep thong dung.</p>
            </div>
            <div className="jlpt-about-card">
              <h3>Ngu phap</h3>
              <p>Tong cong <strong>{data.reduce((s, d) => s + d.grammarCount, 0)}</strong> diem ngu phap kem cau truc, giai thich va vi du minh hoa.</p>
            </div>
          </div>
          <p className="jlpt-source">
            Du lieu duoc cung cap boi <a href="https://github.com/evanclan/OpenJLPT" target="_blank" rel="noopener noreferrer">OpenJLPT</a> &
            mdash; bo du lieu JLPT ma nguon mo voi giay phep CC BY-SA 4.0.
          </p>
        </section>
      )}
    </section>
  )
}