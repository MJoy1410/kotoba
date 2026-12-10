import { useState } from 'react'
import type { FormEvent } from 'react'
import { Button } from '../../shared/ui/Button'
import { Feedback, LoadingState } from '../../shared/ui/Feedback'
import { readKanjiPage } from './types'
import type { Kanji } from './types'
import { useEditorialRead } from './use-editorial-read'

export function KanjiPicker({ selected, onChange, surface }: { selected: Kanji[]; onChange: (items: Kanji[]) => void; surface?: string }) {
  const [query, setQuery] = useState('')
  const [page, setPage] = useState(1)
  const resource = useEditorialRead(`admin/kanji?${new URLSearchParams({ query, page: String(page), pageSize: '20' })}`, readKanjiPage)
  function search(e: FormEvent) { e.preventDefault() }
  return <div className="kanji-picker">
    <h3>Chữ đã chọn ({selected.length})</h3>
    <ol className="kanji-selected">{selected.map((k, i) => <li key={k.id}><span lang="ja">{k.character}</span><span>{k.hanViet}</span>
      {surface === undefined && <><Button disabled={i === 0} onClick={() => { const next = [...selected]; [next[i - 1], next[i]] = [next[i], next[i - 1]]; onChange(next) }} aria-label={`Đưa ${k.character} lên`}>Lên</Button>
        <Button disabled={i === selected.length - 1} onClick={() => { const next = [...selected]; [next[i + 1], next[i]] = [next[i], next[i + 1]]; onChange(next) }} aria-label={`Đưa ${k.character} xuống`}>Xuống</Button></>}
      <Button onClick={() => onChange(selected.filter(x => x.id !== k.id))} aria-label={`Bỏ ${k.character}`}>Bỏ</Button></li>)}</ol>
    {!selected.length && <p>Chưa chọn chữ nào.{surface !== undefined ? ' Từ chỉ có kana có thể để trống.' : ''}</p>}
    <div className="field"><label htmlFor="kanji-picker-search">Tìm chữ để thêm</label><input id="kanji-picker-search" name="kanjiSearch" type="search" autoComplete="off" maxLength={100}
      value={query} onChange={e => { setQuery(e.target.value); setPage(1) }} onKeyDown={e => { if (e.key === 'Enter') search(e) }} placeholder="Ví dụ: 日 hoặc nhật…" /></div>
    {resource.loading && <LoadingState />}{resource.error && <Feedback kind="error">{resource.error}</Feedback>}
    <ul className="kanji-picker-results">{resource.data?.items.filter(k => !selected.some(s => s.id === k.id) && (surface === undefined || surface.includes(k.character))).map(k => <li key={k.id}>
      <Button disabled={selected.length >= (surface === undefined ? 200 : 120)} onClick={() => onChange([...selected, k])}>Thêm {k.character} — {k.hanViet}</Button></li>)}</ul>
    {resource.data && <div className="content-actions"><Button disabled={page === 1} onClick={() => setPage(x => x - 1)}>Trước</Button><span>Trang {page}</span><Button disabled={page * resource.data.pageSize >= resource.data.total} onClick={() => setPage(x => x + 1)}>Sau</Button></div>}
    <p className="content-meta">Chỉ thêm chữ đã kiểm tra; không suy ra cách đọc cả từ từ âm On/Kun.</p>
  </div>
}
