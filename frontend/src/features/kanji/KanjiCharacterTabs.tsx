import { useRef } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import type { KanjiContent } from './types'
import { KanjiMemoryIllustration } from './KanjiReadingGroups'
import { KanjiGroupView } from './KanjiGroupView'

export function KanjiCharacterTabs({ content, onLookup }: { content: KanjiContent; onLookup: (id: string, opener: HTMLElement) => void }) {
  const [params, setParams] = useSearchParams()
  const buttons = useRef<(HTMLButtonElement | null)[]>([])
  const index = Math.max(0, content.items.findIndex(v => v.entry.id === params.get('kanji')))
  const entry = content.items[index]?.entry
  if (!entry) return <p>Bài chưa có chữ kanji.</p>
  const group = content.groups.find(g => g.kanjiId === entry.id)
  function select(n: number) { setParams(p => { p.set('kanji', content.items[n].entry.id); return p }, { preventScrollReset: true }) }
  return <div className="kanji-character-reader">
    <div className="kanji-character-tabs" role="tablist" aria-label="Chọn chữ kanji" onKeyDown={e => {
      const n = e.key === 'Home' ? 0 : e.key === 'End' ? content.items.length - 1 : e.key === 'ArrowRight' ? (index + 1) % content.items.length : e.key === 'ArrowLeft' ? (index + content.items.length - 1) % content.items.length : null
      if (n === null) return
      e.preventDefault(); select(n); buttons.current[n]?.focus()
    }}>{content.items.map(({ entry: k }, i) => <button key={k.id} ref={el => { buttons.current[i] = el }} type="button" role="tab" aria-label={`Chữ ${k.character} · ${k.hanViet}`} id={`character-tab-${k.id}`} aria-selected={i === index} aria-controls="kanji-character-panel" tabIndex={i === index ? 0 : -1} onClick={() => select(i)}><span lang="ja">{k.character}</span><span>{k.hanViet}</span></button>)}</div>
    <section id="kanji-character-panel" role="tabpanel" aria-labelledby={`character-tab-${entry.id}`} tabIndex={0}>
      <div className="kanji-character-sheet" key={entry.id}>
        <div className="kanji-character-hero">
          <div className="kanji-letter-tile"><span lang="ja" className="kanji-display-letter">{entry.character}</span><h2>{entry.hanViet}</h2></div>
          <div className="kanji-character-meaning"><p className="kanji-primary-meaning">{entry.meaningVi}</p><span className="kanji-stroke-badge">{entry.jlptLevel}{entry.strokeCount ? ` · ${entry.strokeCount} nét` : ''}</span>{entry.mnemonic && <p>{entry.mnemonic}</p>}<Link to={`/learn/kanji/${entry.id}`}>Tra chữ và từ liên quan ↗</Link></div>
          <KanjiMemoryIllustration character={entry.character} />
        </div>
        {!group?.vocabulary.length && <dl className="kanji-readings"><div><dt>Âm On</dt><dd lang="ja">{entry.onReadings.join('、') || 'Chưa có âm On'}</dd></div><div><dt>Âm Kun</dt><dd lang="ja">{entry.kunReadings.join('、') || 'Chưa có âm Kun'}</dd></div></dl>}
        <KanjiGroupView entry={entry} group={group} onLookup={onLookup} />
      </div>
    </section>
  </div>
}
