// Local source conversion only; no API, database mutation, media upload or quiz import.
import assert from 'node:assert/strict'
import { readFile, writeFile } from 'node:fs/promises'
import { createHash } from 'node:crypto'

const root = new URL('../', import.meta.url)
const sourcePath = 'resource/knowledge/JLPT-N5/kanji/lesson-01.md'
const bytes = await readFile(new URL(sourcePath, root))
const text = bytes.toString('utf8').replace(/\r\n/g, '\n')
const overview = text.split('## 2. Tổng quan')[1]?.split('## 3.')[0]
assert.ok(overview, 'Missing overview table')
const rows = overview.split('\n').filter(line => /^\| n5-k01-\d{2} \|/.test(line)).map(line => line.split('|').slice(1, -1).map(c => c.trim()))
assert.equal(rows.length, 5)
const sections = text.split(/(?=^### 3\.\d+\. )/m).slice(1)
const characters = rows.map((row, i) => {
  const [key, character, hanViet, meaningVi, strokes, on, kun, pages] = row
  const detail = sections[i].split(/^## 4\./m)[0]
  const get = regex => { const value = detail.match(regex)?.[1]; assert.ok(value, `Missing source field for ${key}`); return value }
  const mnemonic = get(/\*\*Mẹo nhớ trong nguồn:\*\* “([^”]+)”/)
  const writing = get(/\*\*Luyện viết:\*\* ([^\n]+)/)
  const note = get(/\*\*Điểm cần nhớ:\*\* ([^\n]+)/).replace(/`/g, '')
  const compounds = detail.split('\n').filter(l => /^\| [^|]+ \| [^|]+ \| [^|]+ \| (?:On|Kun)/.test(l)).map(l => {
    const [surface, reading, meaningVi, group] = l.split('|').slice(1, -1).map(s => s.trim())
    return { surface, reading, meaningVi, group }
  })
  const example = {
    sentenceJa: get(/- Nguyên văn: `([^`]+)`/),
    reading: get(/- Cách đọc cả câu \(biên tập\): `([^`]+)`/),
    translationVi: get(/- Dịch nghĩa \(biên tập\): ([^\n]+)/),
    provenance: 'editorial-derived',
  }
  assert.equal(character, ['一', '二', '三', '四', '五'][i])
  return { key, input: { character, hanViet, meaningVi, onReadings: on.split('・'), kunReadings: kun.split('・'), strokeCount: Number(strokes),
    mnemonic: `${mnemonic}\n\nLuyện viết: ${writing}\n\nĐiểm cần nhớ: ${note}\n\nNguồn: Riki Nihongo, Kanji N5, PDF/trang sách ${pages}.`, jlptLevel: 'N5' }, compounds, example }
})
assert.equal(characters.reduce((sum, k) => sum + k.compounds.length, 0), 24)
assert.deepEqual(characters.map(k => k.input.strokeCount), [1, 2, 3, 5, 4])
const output = {
  source: { path: sourcePath, sha256: createHash('sha256').update(bytes).digest('hex'), pdfPages: [1, 5], printedPages: [3, 7], editorialReadingsAndTranslations: true },
  lesson: { slug: 'bai-01-so-dem-1', title: 'Bài 1: Số đếm (1)', sortOrder: 1,
    description: 'Học 一・二・三・四・五: âm On/Kun, nghĩa, mẹo nhớ và cách dùng. Nguồn: Riki Nihongo, Kanji N5, trang sách 3–7 (PDF 1–5).' },
  characters,
  deferred: { exercises: 'KOT-18–21; not imported as playable quizzes', sourceImagesAndPdf: 'KOT-15–16; no public asset URLs created' },
}
const destination = new URL('resource/knowledge/JLPT-N5/kanji/lesson-01.kanji-draft.json', root)
await writeFile(destination, JSON.stringify(output, null, 2) + '\n')
console.log(JSON.stringify({ characters: characters.length, compoundRows: 24, examples: 5, databaseChanged: false, sourceSha256: output.source.sha256 }))
