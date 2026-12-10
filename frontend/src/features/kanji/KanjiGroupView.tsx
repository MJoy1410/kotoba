import { Button } from '../../shared/ui/Button'
import type { KanjiGroup } from './types'
import type { Kanji } from './types'
import { KanjiReadingGroups } from './KanjiReadingGroups'

export function KanjiGroupView({ group, entry, onLookup }: { group?: KanjiGroup; entry?: Kanji; onLookup: (id: string, opener: HTMLElement) => void }) {
  if (!group || !group.vocabulary.length && !group.examples.length) return null
  return <div className="kanji-study-group">
    {group.vocabulary.length > 0 && <><h3>Từ ghép</h3><KanjiReadingGroups entry={entry} vocabulary={group.vocabulary} renderWord={v => <div>
      <Button onClick={e => onLookup(v.entry.id, e.currentTarget)} aria-label={`Tra từ ${v.entry.surface}`}><span lang="ja">{v.entry.surface}</span><span className="kanji-compound-reading" lang="ja">{v.entry.reading}</span></Button>
      <p>{v.entry.meaningVi}</p>{v.category && <small>{v.category}</small>}
    </div>} /></>}
    {group.examples.length > 0 && <><h3>Ví dụ</h3>{group.examples.map((e, i) => <figure className="learning-example" key={e.id ?? i}>
      <p className="example-japanese" lang="ja">{e.sentenceJa}</p><figcaption>{e.translationVi}</figcaption>
      <details className="example-full-reading"><summary>Xem cách đọc cả câu</summary><p lang="ja">{e.reading}</p></details>
    </figure>)}</>}
  </div>
}
