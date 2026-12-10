import { useEffect, useRef, useState } from 'react'
import type { VocabularyEntry } from '../curriculum/content-types'
import { Button } from '../../shared/ui/Button'
import { EmptyState, LoadingState } from '../../shared/ui/Feedback'
import { AnnotatedExample } from './AnnotatedExample'
import { LearningError } from './LearningFeedback'
import { readLearningEntry, useLearningRead } from './learning-api'
import { WordKanjiLinks } from '../kanji/WordKanjiLinks'

export function WordLookup({ id, opener, furigana, words, onClose }: {
  id: string; opener: HTMLElement; furigana: boolean; words: ReadonlyMap<string, VocabularyEntry>; onClose: () => void
}) {
  const dialog = useRef<HTMLDialogElement>(null)
  const heading = useRef<HTMLHeadingElement>(null)
  const [details, setDetails] = useState(false)
  const [nested, setNested] = useState<string | null>(null)
  const resource = useLearningRead(`vocabulary/${nested ?? id}`, readLearningEntry)
  useEffect(() => {
    const element = dialog.current
    element?.showModal()
    return () => {
      element?.close()
      if (opener.isConnected) opener.focus({ preventScroll: true })
      else document.getElementById('main')?.focus({ preventScroll: true })
    }
  }, [opener])
  useEffect(() => { if (nested) heading.current?.focus() }, [nested])
  const entry = resource.data
  return <dialog ref={dialog} className="word-lookup" aria-labelledby="lookup-heading" onCancel={event => { event.preventDefault(); onClose() }}>
    <div className="lookup-header"><h2 id="lookup-heading" ref={heading} tabIndex={-1}>Tra từ trong bài</h2><Button onClick={onClose} aria-label="Đóng thẻ tra từ">Đóng</Button></div>
    {resource.loading && <LoadingState>Đang tra từ…</LoadingState>}
    {resource.error && <LearningError error={resource.error} status={resource.status} retry={resource.reload} />}
    {entry && <>
      <p className="lookup-surface" lang="ja">{entry.surface}</p><p className="lookup-reading" lang="ja">{entry.reading}</p>
      <p className="lookup-meaning">{entry.meaningVi}</p><p className="learning-muted">{entry.partOfSpeech} · {entry.jlptLevel}</p>
      <Button variant="secondary" aria-expanded={details} aria-controls="lookup-details" onClick={() => setDetails(x => !x)}>{details ? 'Thu gọn chi tiết' : 'Xem chi tiết'}</Button>
      {details && <section id="lookup-details" className="lookup-details" aria-label="Chi tiết từ vựng">
        <WordKanjiLinks id={entry.id} onNavigate={onClose} />
        {entry.usageNote && <><h3>Cách dùng và ghi chú</h3><p className="learning-prose">{entry.usageNote}</p></>}
        <h3>Ví dụ</h3>
        {entry.examples.length ? entry.examples.map((example, index) => <AnnotatedExample key={example.id ?? index} example={example} furigana={furigana} words={words} onLookup={target => { setNested(target); setDetails(false) }} />)
          : <EmptyState title="Chưa có ví dụ cho từ này">Bạn có thể tiếp tục xem các ví dụ khác trong bài.</EmptyState>}
      </section>}
    </>}
    {nested && <Button onClick={() => { setNested(null); setDetails(false) }}>Về từ vừa tra</Button>}
  </dialog>
}
