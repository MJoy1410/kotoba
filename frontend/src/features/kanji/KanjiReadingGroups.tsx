import type { ReactNode } from 'react'
import type { VocabularyLink } from '../curriculum/content-types'
import type { Kanji } from './types'
import one from './assets/one.png'
import two from './assets/two.png'
import three from './assets/three.png'
import four from './assets/four.png'
import five from './assets/five.png'

const illustrations: Record<string, { src: string; description: string; page: number }> = {
  一: { src: one, description: 'Một ngón tay', page: 1 },
  二: { src: two, description: 'Hai ngón tay', page: 1 },
  三: { src: three, description: 'Ba ngón tay', page: 2 },
  四: { src: four, description: 'Cửa sổ bốn góc có rèm', page: 2 },
  五: { src: five, description: 'Ngồi vắt chân chữ ngũ', page: 2 },
}

export function KanjiMemoryIllustration({ character }: { character: string }) {
  const image = illustrations[character]
  if (!image) return null
  return <figure className="kanji-memory"><img src={image.src} alt={`Gợi nhớ chữ ${character}: ${image.description}`} width={210} height={280} loading="lazy" /><figcaption>Riki Nihongo · PDF trang {image.page}</figcaption></figure>
}

export function KanjiReadingGroups({ entry, vocabulary, renderWord }: { entry?: Kanji; vocabulary: VocabularyLink[]; renderWord: (word: VocabularyLink) => ReactNode }) {
  const on = vocabulary.filter(v => /^on(?:$|[\s,;])/i.test(v.category?.trim() ?? ''))
  const kun = vocabulary.filter(v => /^kun(?:$|[\s,;])/i.test(v.category?.trim() ?? ''))
  const other = vocabulary.filter(v => !on.includes(v) && !kun.includes(v))
  return <div className="kanji-reading-groups">
    <div className="kanji-reading-columns">{([{ name: 'On', readings: entry?.onReadings, words: on }, { name: 'Kun', readings: entry?.kunReadings, words: kun }]).map(g => <section className={`kanji-reading-panel kanji-reading-${g.name.toLowerCase()}`} key={g.name} aria-label={`Âm ${g.name}`}>
      <header><h3>Âm {g.name}</h3>{g.readings && <p lang="ja">{g.readings.join('・') || 'Chưa có cách đọc'}</p>}</header>
      <ul className="content-list kanji-reading-words">{g.words.map(v => <li key={v.entry.id}>{renderWord(v)}</li>)}</ul>
      {!g.words.length && <p className="kanji-reading-empty">Chưa có từ ghép nhóm {g.name}.</p>}
    </section>)}</div>
    {other.length > 0 && <section aria-label="Từ chưa phân nhóm âm"><h3>Từ chưa phân nhóm On/Kun</h3><ul className="content-list kanji-reading-words">{other.map(v => <li key={v.entry.id}>{renderWord(v)}</li>)}</ul></section>}
  </div>
}
