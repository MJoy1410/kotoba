import { useEffect, useRef, useState } from 'react'
import { Button } from '../../shared/ui/Button'
import { Feedback, LoadingState } from '../../shared/ui/Feedback'
import { useMediaAccess } from './learning-media'
import type { LearningAudio } from './learning-media'

export function LearningAudioPlayer({ track, editorial = false }: { track: LearningAudio; editorial?: boolean }) {
  const access = useMediaAccess(track.asset.id, editorial)
  const audio = useRef<HTMLAudioElement>(null)
  const [rate, setRate] = useState('1')
  const [loop, setLoop] = useState(false)
  const [failed, setFailed] = useState(false)
  useEffect(() => {
    const element = audio.current
    return () => { if (element) { element.pause(); element.removeAttribute('src'); element.load() } }
  }, [access.ready])
  return <section className="learning-audio-player" aria-label={`Audio ${track.title}`}>
    <h3>{track.title}</h3>
    {access.error && <Feedback kind="error">{access.error}</Feedback>}
    {!access.ready && !access.error && <LoadingState>Đang mở audio…</LoadingState>}
    {failed && <Feedback kind="error">Chưa phát được audio. Hãy kiểm tra kết nối hoặc tải lại quyền truy cập.</Feedback>}
    {(failed || access.error) && <Button onClick={() => { setFailed(false); access.retry() }}>Tải lại audio</Button>}
    {access.ready && !failed && <>
      <audio ref={audio} controls preload="metadata" crossOrigin="use-credentials" src={access.url} loop={loop} aria-label={`Phát ${track.title}`} onLoadedMetadata={e => { e.currentTarget.playbackRate = Number(rate) }} onError={() => setFailed(true)} />
      <div className="learning-playback-controls"><div><label htmlFor="learning-playback-rate">Tốc độ phát</label><select id="learning-playback-rate" value={rate} onChange={e => { setRate(e.target.value); if (audio.current) audio.current.playbackRate = Number(e.target.value) }}>{['0.75', '1', '1.25', '1.5', '2'].map(r => <option key={r} value={r}>{r}×</option>)}</select></div><label className="learning-loop"><input type="checkbox" checked={loop} onChange={e => setLoop(e.target.checked)} />Lặp lại track</label></div>
    </>}
    {track.transcriptJa?.trim() && <details className="learning-transcript"><summary>Xem transcript</summary><p lang="ja">{track.transcriptJa}</p>{track.translationVi?.trim() && <p>{track.translationVi}</p>}</details>}
  </section>
}
