import { useEffect, type CSSProperties } from 'react'
import { Link } from 'react-router-dom'
import { LoadingState } from '../../shared/ui/Feedback'
import { LearningDenied, LearningError } from '../lessons/LearningFeedback'
import { useLearningRead } from '../lessons/learning-api'
import { readJlptSummaries, type JlptLevelSummary } from './jlpt-api'
import '../lessons/learning.css'
import './jlpt.css'

const levelInfo: Record<string, { name: string; color: string; description: string }> = {
  N5: { name: 'Sơ cấp 1', color: '#a7e8c3', description: 'Những kiến thức cơ bản nhất, dành cho người mới bắt đầu.' },
  N4: { name: 'Sơ cấp 2', color: '#a5e4ef', description: 'Mở rộng vốn từ và ngữ pháp cơ bản trong giao tiếp hằng ngày.' },
  N3: { name: 'Trung cấp 1', color: '#bcd5fb', description: 'Hiểu tiếng Nhật trong nhiều tình huống hằng ngày đa dạng hơn.' },
  N2: { name: 'Trung cấp 2', color: '#d6cafc', description: 'Hiểu tiếng Nhật trong nhiều ngữ cảnh, kể cả báo chí và bài giảng.' },
  N1: { name: 'Cao cấp', color: '#f9c6de', description: 'Hiểu tiếng Nhật sâu rộng trong mọi ngữ cảnh xã hội và học thuật.' },
}

function JlptLevelCard({ summary }: { summary: JlptLevelSummary }) {
  const info = levelInfo[summary.level] ?? { name: summary.level, color: '#d7dee3', description: '' }
  const empty = !summary.courseId && !summary.kanjiCourseId

  return (
    <article className="jlpt-level-card" aria-labelledby={`jlpt-${summary.level}`} style={{ '--jlpt-color': info.color } as CSSProperties}>
      <div className="jlpt-level-header">
        <span className="jlpt-level-badge">{summary.level}</span>
        <h2 className="jlpt-level-name" id={`jlpt-${summary.level}`}>{info.name}</h2>
      </div>
      <p className="jlpt-level-desc">{info.description}</p>
      <dl className="jlpt-stats">
        <div className="jlpt-stat"><dt className="jlpt-stat-label">Từ vựng</dt><dd className="jlpt-stat-value">{summary.vocabCount}</dd></div>
        <div className="jlpt-stat"><dt className="jlpt-stat-label">Kanji</dt><dd className="jlpt-stat-value">{summary.kanjiCount}</dd></div>
        <div className="jlpt-stat"><dt className="jlpt-stat-label">Ngữ pháp</dt><dd className="jlpt-stat-value">{summary.grammarCount}</dd></div>
      </dl>
      <div className="jlpt-actions">
        {summary.courseId && (
          <Link className="button primary" to={`/learn/courses/${summary.courseId}`}>
            Học từ vựng & ngữ pháp <span aria-hidden="true">→</span>
          </Link>
        )}
        {summary.kanjiCourseId && (
          <Link className="button secondary" to={`/learn/kanji/courses/${summary.kanjiCourseId}`}>
            Học kanji <span aria-hidden="true">→</span>
          </Link>
        )}
        {empty && <p className="jlpt-level-desc">Nội dung cấp độ này đang được chuẩn bị.</p>}
      </div>
    </article>
  )
}

export function JlptPage() {
  const r = useLearningRead('jlpt', readJlptSummaries)

  useEffect(() => {
    document.title = 'Luyện thi JLPT · Kotoba'
  }, [])

  if (!r.allowed) return <LearningDenied />

  const data = r.data ?? []
  const total = (pick: (s: JlptLevelSummary) => number) => data.reduce((sum, s) => sum + pick(s), 0)
  const hasContent = data.some((s) => s.courseId || s.kanjiCourseId)

  return (
    <section className="jlpt-page" aria-labelledby="jlpt-heading">
      <div className="jlpt-hero">
        <p className="jlpt-kicker" lang="ja">日本語能力試験</p>
        <h1 id="jlpt-heading">Luyện thi JLPT</h1>
        <p>
          Ôn luyện toàn diện từ vựng, kanji và ngữ pháp cho kỳ thi
          Năng lực Nhật ngữ (JLPT) từ cấp độ N5 đến N1.
        </p>
      </div>

      {r.loading && <LoadingState>Đang tải dữ liệu JLPT...</LoadingState>}
      {r.error && <LearningError error={r.error} status={r.status} retry={r.reload} />}

      {r.data && !hasContent && (
        <p className="jlpt-empty">Dữ liệu JLPT đang được chuẩn bị. Vui lòng quay lại sau.</p>
      )}

      {r.data && hasContent && (
        <>
          <div className="jlpt-levels">
            {data.map((summary) => <JlptLevelCard key={summary.level} summary={summary} />)}
          </div>

          <section className="jlpt-about" aria-labelledby="jlpt-about-heading">
            <h2 id="jlpt-about-heading">Về bộ dữ liệu</h2>
            <div className="jlpt-about-grid">
              <div className="jlpt-about-card">
                <h3>Từ vựng</h3>
                <p>Tổng cộng <strong>{total((s) => s.vocabCount)}</strong> từ vựng theo 5 cấp độ, mỗi từ có cách đọc, nghĩa và câu ví dụ kèm furigana.</p>
              </div>
              <div className="jlpt-about-card">
                <h3>Kanji</h3>
                <p>Tổng cộng <strong>{total((s) => s.kanjiCount)}</strong> chữ Hán với âm On, âm Kun, nghĩa và các từ ghép thông dụng.</p>
              </div>
              <div className="jlpt-about-card">
                <h3>Ngữ pháp</h3>
                <p>Tổng cộng <strong>{total((s) => s.grammarCount)}</strong> điểm ngữ pháp kèm cấu trúc, giải thích và ví dụ minh họa.</p>
              </div>
            </div>
            <p className="jlpt-source">
              Dữ liệu được cung cấp bởi{' '}
              <a href="https://github.com/evanclan/OpenJLPT" target="_blank" rel="noopener noreferrer">OpenJLPT</a>
              {' '}— bộ dữ liệu JLPT mã nguồn mở theo giấy phép CC BY-SA 4.0. Nghĩa và giải thích hiện bằng tiếng Anh.
            </p>
          </section>
        </>
      )}
    </section>
  )
}
