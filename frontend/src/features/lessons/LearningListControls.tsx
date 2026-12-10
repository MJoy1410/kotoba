import type { FormEvent } from 'react'
import { Button } from '../../shared/ui/Button'

export function LearningSearch({ query, label, onSearch }: { query: string; label: string; onSearch: (value: string) => void }) {
  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    onSearch(String(new FormData(event.currentTarget).get('query') ?? '').trim().slice(0, 100))
  }
  return <form className="learning-search" role="search" onSubmit={submit}>
    <div className="field"><label htmlFor="learning-query">{label}</label><input id="learning-query" name="query" type="search" maxLength={100} autoComplete="off" key={query} defaultValue={query} /></div>
    <Button variant="secondary" type="submit">Tìm kiếm</Button>
  </form>
}
export function LearningPagination({ page, pageSize, total, loading, onPage }: {
  page: number; pageSize: number; total: number; loading: boolean; onPage: (page: number) => void
}) {
  if (total === 0) return null
  return <nav className="learning-pagination" aria-label="Phân trang học liệu">
    <Button disabled={loading || page <= 1} onClick={() => onPage(page - 1)}>Trang trước</Button>
    <span>Trang {page} / {Math.max(1, Math.ceil(total / pageSize))} · {total} mục</span>
    <Button disabled={loading || page * pageSize >= total} onClick={() => onPage(page + 1)}>Trang sau</Button>
  </nav>
}
