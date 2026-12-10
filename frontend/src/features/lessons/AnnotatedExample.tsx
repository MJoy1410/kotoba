import type { ContentExample, VocabularyEntry } from '../curriculum/content-types'
import { safeSegments } from './learning-api'

export function AnnotatedExample({ example, furigana, words, onLookup }: {
  example: ContentExample; furigana: boolean; words: ReadonlyMap<string, VocabularyEntry>; onLookup: (id: string, opener: HTMLButtonElement) => void
}) {
  const segments = safeSegments(example)
  return <figure className="learning-example">
    <p className="example-japanese" lang="ja">{segments.length ? segments.map((s, index) => {
      const glyph = furigana && s.reading ? <ruby>{s.text}<rp>（</rp><rt>{s.reading}</rt><rp>）</rp></ruby> : s.text
      const entry = s.vocabularyId ? words.get(s.vocabularyId) : undefined
      return entry && entry.surface === s.text
        ? <button key={index} type="button" className="sentence-word" aria-label={`Tra từ ${s.text}`} aria-haspopup="dialog" lang="vi" onClick={e => onLookup(entry.id, e.currentTarget)}><span lang="ja">{glyph}</span></button>
        : <span key={index}>{glyph}</span>
    }) : example.sentenceJa}</p>
    <figcaption>{example.translationVi}</figcaption>
    <details className="example-full-reading"><summary>Xem cách đọc cả câu</summary><p lang="ja">{example.reading}</p></details>
  </figure>
}
