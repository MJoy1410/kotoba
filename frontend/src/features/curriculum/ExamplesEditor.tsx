import { useState } from 'react'
import { authSession } from '../auth/auth-session'
import { readVocabularyPage } from './content-types'
import { Button } from '../../shared/ui/Button'
import type { ContentExample, SentenceSegment, VocabularyEntry } from './content-types'

export function ExamplesEditor({ examples, onChange, vocabulary }: { examples: ContentExample[]; onChange: (value: ContentExample[]) => void; vocabulary: VocabularyEntry[] }) {
  const [query, setQuery] = useState('')
  const [found, setFound] = useState<VocabularyEntry[]>([])
  const [searchError, setSearchError] = useState('')
  const [searching, setSearching] = useState(false)
  const options = [...new Map([...vocabulary, ...found].map(v => [v.id, v])).values()]
  async function search() {
    if (searching) return
    setSearching(true); setSearchError('')
    try { const page = readVocabularyPage(await authSession.curriculumRequest(`admin/vocabulary?${new URLSearchParams({ query: query.trim(), pageSize: '100' })}`)); setFound(page.items) }
    catch (failure) { setSearchError(failure instanceof Error ? failure.message : 'Chưa tìm được từ.') }
    finally { setSearching(false) }
  }
  function change(index: number, patch: Partial<ContentExample>) { onChange(examples.map((e, i) => i === index ? { ...e, ...patch } : e)) }
  function segment(index: number, at: number, patch: Partial<SentenceSegment>) {
    change(index, { segments: examples[index].segments.map((s, i) => i === at ? { ...s, ...patch } : s) })
  }
  return <section className="examples-editor" aria-label="Biên soạn ví dụ">
    <h3>Ví dụ và cách đọc</h3><p className="field-hint">Giữ nguyên câu Nhật. Nếu chia đoạn, nối các đoạn phải ra đúng câu. Có thể để chưa chia đoạn.</p>
    <div className="field"><label htmlFor="annotation-word-search">Tìm từ để gắn trong câu</label><input id="annotation-word-search" type="search" value={query} maxLength={100} onChange={e => setQuery(e.target.value)} /></div>
    <Button type="button" disabled={searching} onClick={search}>{searching ? 'Đang tìm từ…' : 'Tìm từ để gắn'}</Button>
    {searchError && <p role="alert">{searchError}</p>}
    {examples.map((e, index) => <details key={index} open className="example-editor">
      <summary>Ví dụ {index + 1}</summary>
      <div className="field"><label htmlFor={`example-${index}-sentence`}>Câu Nhật {index + 1}</label><textarea id={`example-${index}-sentence`} required maxLength={2000} value={e.sentenceJa} onChange={event => change(index, { sentenceJa: event.target.value })} lang="ja" /></div>
      <div className="field"><label htmlFor={`example-${index}-reading`}>Cách đọc câu {index + 1}</label><textarea id={`example-${index}-reading`} required maxLength={2000} value={e.reading} onChange={event => change(index, { reading: event.target.value })} lang="ja" /></div>
      <div className="field"><label htmlFor={`example-${index}-translation`}>Bản dịch ví dụ {index + 1}</label><textarea id={`example-${index}-translation`} required maxLength={2000} value={e.translationVi} onChange={event => change(index, { translationVi: event.target.value })} /></div>
      {e.segments.map((s, at) => <fieldset key={at} className="segment-editor"><legend>Đoạn {at + 1} · ví dụ {index + 1}</legend>
        <div className="field"><label htmlFor={`segment-${index}-${at}-text`}>Chữ gốc</label><input id={`segment-${index}-${at}-text`} required value={s.text} onChange={event => segment(index, at, { text: event.target.value })} maxLength={2000} lang="ja" /></div>
        <div className="field"><label htmlFor={`segment-${index}-${at}-reading`}>Furigana (tùy chọn)</label><input id={`segment-${index}-${at}-reading`} value={s.reading ?? ''} onChange={event => segment(index, at, { reading: event.target.value || null })} maxLength={2000} lang="ja" /></div>
        <div className="field"><label htmlFor={`segment-${index}-${at}-word`}>Từ để tra nhanh</label><select id={`segment-${index}-${at}-word`} value={s.vocabularyId ?? ''} onChange={event => segment(index, at, { vocabularyId: event.target.value || null })}>
          <option value="">Không gắn từ</option>{s.vocabularyId && !options.some(v => v.id === s.vocabularyId) && <option value={s.vocabularyId}>Từ đã gắn (giữ nguyên)</option>}
          {options.map(v => <option key={v.id} value={v.id}>{v.surface} · {v.reading} · {v.meaningVi}</option>)}</select></div>
        <Button type="button" onClick={() => change(index, { segments: e.segments.filter((_, i) => i !== at) })}>Bỏ đoạn {at + 1}</Button>
      </fieldset>)}
      {e.segments.length > 0 && <p className={e.segments.map(s => s.text).join('') === e.sentenceJa ? 'field-hint' : 'field-error'} role="status">{e.segments.map(s => s.text).join('') === e.sentenceJa ? 'Các đoạn khớp câu gốc.' : 'Các đoạn chưa khớp câu gốc. Hãy sửa trước khi lưu.'}</p>}
      <div className="annotation-preview" lang="ja" aria-label={`Xem trước ví dụ ${index + 1}`}>{e.segments.length ? e.segments.map((s, at) => s.reading ? <ruby key={at}>{s.text}<rt>{s.reading}</rt></ruby> : <span key={at}>{s.text}</span>) : e.sentenceJa}</div>
      <div className="content-actions"><Button type="button" disabled={e.segments.length >= 200} onClick={() => change(index, { segments: [...e.segments, { text: '', reading: null, vocabularyId: null }] })}>Thêm đoạn</Button><Button type="button" onClick={() => onChange(examples.filter((_, i) => i !== index))}>Bỏ ví dụ {index + 1}</Button></div>
    </details>)}
    <Button type="button" disabled={examples.length >= 20} onClick={() => onChange([...examples, { sentenceJa: '', reading: '', translationVi: '', sortOrder: examples.length, segments: [] }])}>Thêm ví dụ</Button>
  </section>
}
