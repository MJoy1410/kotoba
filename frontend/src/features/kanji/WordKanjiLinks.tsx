import { Link } from 'react-router-dom'
import { LoadingState } from '../../shared/ui/Feedback'
import { LearningError } from '../lessons/LearningFeedback'
import { useLearningRead } from '../lessons/learning-api'
import { readWordKanji } from './types'
import './kanji.css'

export function WordKanjiLinks({ id, onNavigate }: { id: string; onNavigate?: () => void }) {
  const r = useLearningRead(`vocabulary/${id}/kanji`, readWordKanji)
  return <section aria-label="Kanji trong từ"><h3>Kanji trong từ</h3>
    {r.loading && <LoadingState>Đang tìm kanji…</LoadingState>}{r.error && <LearningError error={r.error} status={r.status} retry={r.reload} />}
    {r.data && (r.data.items.length ? <div className="kanji-links">{r.data.items.map(k => <Link className="text-link" key={k.id} to={`/learn/kanji/${k.id}`} onClick={onNavigate}><span lang="ja">{k.character}</span> {k.hanViet}</Link>)}</div> : <p>Chưa có kanji liên kết được xuất bản cho từ này.</p>)}
  </section>
}
