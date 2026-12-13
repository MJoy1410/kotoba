import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { useAuth } from '../auth/use-auth'
import { Button } from '../../shared/ui/Button'
import { EmptyState, Feedback, LoadingState } from '../../shared/ui/Feedback'
import { Input } from '../../shared/ui/Input'
import {
  createAiKnowledge,
  embedAiKnowledge,
  importAiKnowledgeResource,
  importAiKnowledgeWeb,
  importAiKnowledgeYouTube,
  listAiKnowledge,
  readAiKnowledge,
  transitionAiKnowledge,
  updateAiKnowledge,
} from './ai-api'
import type {
  AiImportResult,
  AiKnowledgeDetailView,
  AiKnowledgeKindName,
  AiKnowledgeOriginName,
  AiKnowledgePage,
  AiKnowledgeStatusName,
  AiKnowledgeView,
} from './types'
import './ai.css'

const kindOptions: { value: AiKnowledgeKindName; label: string }[] = [
  { value: 'Grammar', label: 'Ngữ pháp' },
  { value: 'Vocabulary', label: 'Từ vựng' },
  { value: 'Kanji', label: 'Kanji' },
  { value: 'Listening', label: 'Nghe' },
  { value: 'ExamStrategy', label: 'Chiến lược thi' },
  { value: 'Other', label: 'Khác' },
]
const originLabels: Record<AiKnowledgeOriginName, string> = {
  Manual: 'Thủ công',
  Resource: 'Resource từ máy',
  Web: 'Web',
  YouTube: 'YouTube',
}
const statusLabels: Record<AiKnowledgeStatusName, string> = {
  Draft: 'Nháp',
  Published: 'Đã xuất bản',
  Archived: 'Lưu trữ',
}
const importStatusLabels: Record<AiImportResult['items'][number]['status'], string> = {
  imported: 'Đã nhập',
  duplicate: 'Trùng',
  failed: 'Lỗi',
}
const levels = ['', 'N5', 'N4', 'N3', 'N2', 'N1']
const maxBody = 200000

const dateText = (value: string) => new Date(value).toLocaleString('vi-VN')
const messageFor = (error: unknown, fallback: string) => (error instanceof Error ? error.message : fallback)
const parseUrls = (text: string) => text.split(/\r?\n/).map(line => line.trim()).filter(Boolean)
const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

function safeHttpUrl(value: string | null): string | null {
  if (!value) return null
  try {
    const url = new URL(value)
    return url.protocol === 'https:' || url.protocol === 'http:' ? url.href : null
  } catch {
    return null
  }
}

interface DocForm {
  title: string
  source: string
  kind: AiKnowledgeKindName
  jlptLevel: string
  lessonId: string
  body: string
  version: string | null
}
const emptyForm: DocForm = { title: '', source: '', kind: 'Grammar', jlptLevel: '', lessonId: '', body: '', version: null }

export function AiKnowledgeAdminPage() {
  const { user } = useAuth()
  const allowed = !!user?.permissions.includes('ai.knowledge.write')

  const [page, setPage] = useState(1)
  const [query, setQuery] = useState('')
  const [searchText, setSearchText] = useState('')
  const [reload, setReload] = useState(0)
  const [result, setResult] = useState<{ key: string; data?: AiKnowledgePage; error?: string }>({ key: '' })

  const [notice, setNotice] = useState('')
  const [problem, setProblem] = useState('')
  const [busyAction, setBusyAction] = useState('')

  const [detail, setDetail] = useState<AiKnowledgeDetailView | null>(null)
  const [detailLoading, setDetailLoading] = useState(false)

  const [formOpen, setFormOpen] = useState(false)
  const [editingId, setEditingId] = useState<string | null>(null)
  const [form, setForm] = useState<DocForm>(emptyForm)
  const [formError, setFormError] = useState('')
  const [saving, setSaving] = useState(false)

  // Import panels.
  const [resourceLevel, setResourceLevel] = useState('')
  const [webUrls, setWebUrls] = useState('')
  const [webKind, setWebKind] = useState('')
  const [webLevel, setWebLevel] = useState('')
  const [youtubeUrls, setYoutubeUrls] = useState('')
  const [youtubeKind, setYoutubeKind] = useState('')
  const [youtubeLevel, setYoutubeLevel] = useState('')
  const [youtubeTranscript, setYoutubeTranscript] = useState('')
  const [importBusy, setImportBusy] = useState('')
  const [importResult, setImportResult] = useState<AiImportResult | null>(null)

  useEffect(() => {
    document.title = 'Kho tri thức AI · Kotoba'
  }, [])

  const listKey = JSON.stringify([page, query, reload, user?.id])
  const listLoading = allowed && result.key !== listKey
  const list = result.key === listKey ? (result.data ?? null) : null
  const listError = result.key === listKey ? (result.error ?? '') : ''

  useEffect(() => {
    if (!allowed) return
    let current = true
    listAiKnowledge(page, query)
      .then(data => { if (current) setResult({ key: listKey, data }) })
      .catch(failure => { if (current) setResult({ key: listKey, error: messageFor(failure, 'Chưa tải được danh sách kho tri thức. Hãy thử lại.') }) })
    return () => { current = false }
  }, [allowed, page, query, listKey])

  if (!allowed) {
    return (
      <section className="ai-page ai-knowledge">
        <h1>Bạn không có quyền quản lý kho tri thức.</h1>
        <p>Trang này dành cho biên soạn viên đã được cấp quyền quản lý kho tri thức AI.</p>
        <Link className="button secondary" to="/learn">Về góc học tập</Link>
      </section>
    )
  }

  const bump = () => setReload(x => x + 1)
  const fail = (error: unknown, fallback: string) => {
    setProblem(messageFor(error, fallback))
    setNotice('')
  }

  function onSearch(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setPage(1)
    setQuery(searchText.trim().slice(0, 100))
  }

  async function view(doc: AiKnowledgeView) {
    setDetailLoading(true)
    setProblem('')
    try {
      setDetail(await readAiKnowledge(doc.id))
    } catch (failure) {
      fail(failure, 'Chưa tải được chi tiết tài liệu. Hãy thử lại.')
    } finally {
      setDetailLoading(false)
    }
  }

  async function startEdit(doc: AiKnowledgeView) {
    setFormError('')
    setProblem('')
    try {
      // The detail view carries chunks rather than the raw body, so editing starts from the
      // joined chunk text (best available source) and keeps the current version for the PUT.
      const loaded = detail?.document.id === doc.id ? detail : await readAiKnowledge(doc.id)
      setEditingId(doc.id)
      setForm({
        title: doc.title,
        source: doc.source ?? '',
        kind: doc.kind,
        jlptLevel: doc.jlptLevel ?? '',
        lessonId: doc.lessonId ?? '',
        body: loaded.chunks.map(chunk => chunk.content).join('\n\n').slice(0, maxBody),
        version: doc.version,
      })
      setFormOpen(true)
    } catch (failure) {
      fail(failure, 'Chưa tải được nội dung để chỉnh sửa. Hãy thử lại.')
    }
  }

  function openCreate() {
    setEditingId(null)
    setForm(emptyForm)
    setFormError('')
    setFormOpen(true)
  }

  async function submitForm(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (form.title.trim().length === 0) { setFormError('Hãy nhập tiêu đề cho tài liệu.'); return }
    if (form.title.trim().length > 300) { setFormError('Tiêu đề dài tối đa 300 ký tự.'); return }
    if (form.body.trim().length === 0) { setFormError('Hãy nhập nội dung tài liệu.'); return }
    if (form.body.length > maxBody) { setFormError(`Nội dung dài tối đa ${maxBody} ký tự.`); return }
    const lessonId = form.lessonId.trim()
    if (lessonId.length > 0 && !uuid.test(lessonId)) { setFormError('Mã bài học phải là một UUID hợp lệ, hoặc để trống.'); return }
    setSaving(true)
    setFormError('')
    setProblem('')
    try {
      const input = {
        title: form.title.trim(),
        source: form.source.trim() || null,
        kind: form.kind,
        jlptLevel: form.jlptLevel || null,
        lessonId: lessonId || null,
        body: form.body,
        version: editingId ? form.version : null,
      }
      if (editingId) {
        await updateAiKnowledge(editingId, input)
        setNotice(`Đã cập nhật tài liệu “${input.title}”.`)
      } else {
        await createAiKnowledge(input)
        setNotice(`Đã tạo tài liệu “${input.title}” ở trạng thái nháp.`)
      }
      setFormOpen(false)
      setEditingId(null)
      setForm(emptyForm)
      bump()
    } catch (failure) {
      setFormError(messageFor(failure, 'Chưa lưu được tài liệu. Hãy thử lại.'))
    } finally {
      setSaving(false)
    }
  }

  async function runTransition(doc: AiKnowledgeView, action: 'publish' | 'unpublish' | 'archive') {
    setBusyAction(`${action}:${doc.id}`)
    setProblem('')
    setNotice('')
    try {
      const updated = await transitionAiKnowledge(doc.id, action, doc.version)
      setNotice(action === 'publish' ? `Đã xuất bản “${updated.title}”.`
        : action === 'unpublish' ? `Đã gỡ xuất bản “${updated.title}”.`
        : `Đã lưu trữ “${updated.title}”.`)
      if (detail?.document.id === doc.id) setDetail({ ...detail, document: updated })
      bump()
    } catch (failure) {
      fail(failure, 'Chưa đổi được trạng thái tài liệu. Hãy tải lại danh sách rồi thử lại.')
    } finally {
      setBusyAction('')
    }
  }

  async function runEmbed(doc: AiKnowledgeView) {
    setBusyAction(`embed:${doc.id}`)
    setProblem('')
    setNotice('')
    try {
      const loaded = await embedAiKnowledge(doc.id)
      setDetail(loaded)
      setNotice(`Đã tạo embedding cho “${loaded.document.title}”: ${loaded.document.embeddedCount}/${loaded.document.chunkCount} đoạn đã có embedding.`)
      bump()
    } catch (failure) {
      fail(failure, 'Chưa tạo được embedding. Hãy kiểm tra cấu hình AI rồi thử lại.')
    } finally {
      setBusyAction('')
    }
  }

  async function runImport(key: string, run: () => Promise<AiImportResult>, doneMessage: string) {
    setImportBusy(key)
    setImportResult(null)
    setProblem('')
    setNotice('')
    try {
      const result = await run()
      setImportResult(result)
      setNotice(doneMessage)
      bump()
    } catch (failure) {
      fail(failure, 'Nhập dữ liệu thất bại. Hãy thử lại.')
    } finally {
      setImportBusy('')
    }
  }

  const totalPages = list ? Math.max(1, Math.ceil(list.total / list.pageSize)) : 1

  return (
    <section className="ai-page ai-knowledge" aria-labelledby="ai-knowledge-heading">
      <div className="ai-heading">
        <p className="ai-kicker">Quản trị trợ lý AI</p>
        <h1 id="ai-knowledge-heading">Kho tri thức AI</h1>
        <p className="ai-muted">
          Quản lý các tài liệu mà trợ lý AI tham khảo khi trả lời. Tạo tài liệu thủ công, nhập từ
          thư mục resource trên máy, từ website hoặc từ video YouTube, rồi xuất bản và tạo embedding
          để tài liệu được dùng khi hỏi đáp.
        </p>
      </div>

      {notice && <Feedback>{notice}</Feedback>}
      {problem && <Feedback kind="error">{problem}</Feedback>}

      <section aria-labelledby="ai-knowledge-list-heading">
        <h2 id="ai-knowledge-list-heading">Danh sách tài liệu</h2>
        <form className="ai-form-row ai-knowledge-search" onSubmit={onSearch}>
          <div className="field">
            <label htmlFor="ai-knowledge-query">Tìm theo tiêu đề</label>
            <input
              id="ai-knowledge-query"
              type="search"
              value={searchText}
              maxLength={100}
              autoComplete="off"
              placeholder="Ví dụ: Ngữ pháp N5…"
              onChange={event => setSearchText(event.target.value)}
            />
          </div>
          <Button type="submit" variant="secondary" disabled={listLoading}>Tìm kiếm</Button>
          <Button onClick={() => { setSearchText(''); setQuery(''); setPage(1); bump() }} disabled={listLoading}>Tải lại danh sách</Button>
          <Button variant="primary" onClick={openCreate}>Tạo tài liệu thủ công</Button>
        </form>

        {listLoading && <LoadingState>Đang tải danh sách kho tri thức…</LoadingState>}
        {listError && <Feedback kind="error">{listError}</Feedback>}
        {list && !listLoading && list.items.length === 0 && (
          <EmptyState title="Chưa có tài liệu nào trong kho tri thức">
            {query ? 'Hãy thử từ khóa khác, hoặc tạo tài liệu thủ công ở trên.' : 'Tạo tài liệu thủ công hoặc dùng một trong các cách nhập bên dưới để bắt đầu.'}
          </EmptyState>
        )}

        {list && list.items.length > 0 && (
          <>
            <p className="ai-quota" role="status">
              {list.total} tài liệu{query ? ` khớp với “${query}”` : ''}
            </p>
            <ul className="ai-knowledge-list">
              {list.items.map(doc => {
                const sourceUrl = safeHttpUrl(doc.sourceUrl)
                return (
                  <li key={doc.id} className="ai-knowledge-row">
                    <div className="ai-knowledge-main">
                      <h3>{doc.title}</h3>
                      <p className="ai-knowledge-meta">
                        <span className="ai-tag">{originLabels[doc.origin]}</span>{' '}
                        <span className="ai-tag">{kindOptions.find(k => k.value === doc.kind)?.label ?? doc.kind}</span>{' '}
                        <span className="ai-tag">{statusLabels[doc.status]}</span>
                        {doc.jlptLevel && <> · {doc.jlptLevel}</>}
                      </p>
                      <p className="ai-knowledge-meta">
                        {doc.chunkCount} đoạn · {doc.embeddedCount} đã embedding ·{' '}
                        {doc.fetchedAt ? `Lấy lúc ${dateText(doc.fetchedAt)}` : `Cập nhật ${dateText(doc.updatedAt)}`}
                        {doc.source ? ` · Nguồn: ${doc.source}` : ''}
                      </p>
                      {sourceUrl && (
                        <p className="ai-knowledge-meta">
                          <a className="text-link" href={sourceUrl} target="_blank" rel="noreferrer noopener">
                            {sourceUrl}
                          </a>
                        </p>
                      )}
                    </div>
                    <div className="ai-knowledge-actions">
                      <Button disabled={busyAction !== '' || detailLoading} onClick={() => void view(doc)}>Xem</Button>
                      <Button disabled={busyAction !== ''} onClick={() => void startEdit(doc)}>Sửa</Button>
                      {doc.status === 'Draft' && (
                        <Button variant="primary" busy={busyAction === `publish:${doc.id}`} disabled={busyAction !== ''} onClick={() => void runTransition(doc, 'publish')}>Xuất bản</Button>
                      )}
                      {doc.status === 'Published' && (
                        <Button busy={busyAction === `unpublish:${doc.id}`} disabled={busyAction !== ''} onClick={() => void runTransition(doc, 'unpublish')}>Hủy xuất bản</Button>
                      )}
                      {doc.status !== 'Archived' && (
                        <Button busy={busyAction === `archive:${doc.id}`} disabled={busyAction !== ''} onClick={() => void runTransition(doc, 'archive')}>Lưu trữ</Button>
                      )}
                      <Button busy={busyAction === `embed:${doc.id}`} disabled={busyAction !== ''} onClick={() => void runEmbed(doc)}>Tạo embedding</Button>
                    </div>
                  </li>
                )
              })}
            </ul>
            <nav className="ai-knowledge-pagination" aria-label="Phân trang kho tri thức">
              <Button disabled={page <= 1 || listLoading} onClick={() => setPage(p => Math.max(1, p - 1))}>Trang trước</Button>
              <span>Trang {page} / {totalPages} · {list.total} tài liệu</span>
              <Button disabled={page >= totalPages || listLoading} onClick={() => setPage(p => p + 1)}>Trang sau</Button>
            </nav>
          </>
        )}
      </section>

      {detailLoading && <LoadingState>Đang tải chi tiết tài liệu…</LoadingState>}
      {detail && (
        <section className="ai-knowledge-detail" aria-labelledby="ai-knowledge-detail-heading">
          <h2 id="ai-knowledge-detail-heading">{detail.document.title}</h2>
          <p className="ai-knowledge-meta">
            {originLabels[detail.document.origin]} · {statusLabels[detail.document.status]} ·{' '}
            {detail.document.embeddedCount}/{detail.document.chunkCount} đoạn đã embedding
          </p>
          {detail.chunks.length === 0 ? (
            <p className="ai-muted">Tài liệu chưa có đoạn nội dung nào. Hãy tạo embedding sau khi xuất bản để chia đoạn.</p>
          ) : (
            <ol className="ai-knowledge-chunks">
              {detail.chunks.map(chunk => (
                <li key={chunk.id}>
                  <p className="ai-knowledge-meta">
                    Đoạn {chunk.ordinal + 1} · khoảng {chunk.tokenEstimate} token · {chunk.embedded ? 'Đã embedding' : 'Chưa embedding'}
                  </p>
                  <p className="ai-prose">{chunk.content}</p>
                </li>
              ))}
            </ol>
          )}
          <Button onClick={() => setDetail(null)}>Đóng chi tiết</Button>
        </section>
      )}

      {formOpen && (
        <section aria-labelledby="ai-knowledge-form-heading">
          <h2 id="ai-knowledge-form-heading">{editingId ? 'Chỉnh sửa tài liệu' : 'Tạo tài liệu thủ công'}</h2>
          <form className="ai-form" onSubmit={submitForm} aria-busy={saving}>
            {formError && <Feedback kind="error">{formError}</Feedback>}
            <Input
              id="ai-knowledge-title"
              label="Tiêu đề"
              value={form.title}
              maxLength={300}
              autoComplete="off"
              disabled={saving}
              onChange={event => setForm({ ...form, title: event.target.value })}
            />
            <Input
              id="ai-knowledge-source"
              label="Nguồn (tùy chọn)"
              value={form.source}
              maxLength={300}
              autoComplete="off"
              spellCheck={false}
              disabled={saving}
              hint="Ví dụ: Sách bài tập N5, trang 42."
              onChange={event => setForm({ ...form, source: event.target.value })}
            />
            <div className="ai-form-row">
              <div className="field">
                <label htmlFor="ai-knowledge-kind">Loại tài liệu</label>
                <select
                  id="ai-knowledge-kind"
                  value={form.kind}
                  disabled={saving}
                  onChange={event => setForm({ ...form, kind: (kindOptions.find(k => k.value === event.target.value)?.value ?? 'Other') })}
                >
                  {kindOptions.map(option => <option key={option.value} value={option.value}>{option.label}</option>)}
                </select>
              </div>
              <div className="field">
                <label htmlFor="ai-knowledge-level">Cấp độ JLPT</label>
                <select
                  id="ai-knowledge-level"
                  value={form.jlptLevel}
                  disabled={saving}
                  onChange={event => setForm({ ...form, jlptLevel: event.target.value })}
                >
                  <option value="">Không gắn cấp độ</option>
                  {levels.slice(1).map(level => <option key={level} value={level}>{level}</option>)}
                </select>
              </div>
              <div className="field">
                <label htmlFor="ai-knowledge-lesson">Mã bài học (tùy chọn)</label>
                <input
                  id="ai-knowledge-lesson"
                  type="text"
                  value={form.lessonId}
                  maxLength={36}
                  autoComplete="off"
                  spellCheck={false}
                  disabled={saving}
                  onChange={event => setForm({ ...form, lessonId: event.target.value })}
                />
              </div>
            </div>
            <div className="field">
              <label htmlFor="ai-knowledge-body">Nội dung tài liệu</label>
              <textarea
                id="ai-knowledge-body"
                value={form.body}
                maxLength={maxBody}
                rows={12}
                required
                disabled={saving}
                aria-describedby="ai-knowledge-body-count"
                onChange={event => setForm({ ...form, body: event.target.value })}
              />
              <p className="field-hint" id="ai-knowledge-body-count">{form.body.length} / {maxBody} ký tự</p>
            </div>
            <div className="ai-knowledge-actions">
              <Button type="submit" variant="primary" busy={saving}>{editingId ? 'Lưu thay đổi' : 'Tạo tài liệu'}</Button>
              <Button disabled={saving} onClick={() => { setFormOpen(false); setEditingId(null) }}>Hủy</Button>
            </div>
          </form>
        </section>
      )}

      <section aria-labelledby="ai-knowledge-import-heading">
        <h2 id="ai-knowledge-import-heading">Nhập tài liệu</h2>

        <div className="ai-knowledge-panel">
          <h3>Nhập từ resource trên máy</h3>
          <p className="ai-muted">Đọc các tệp tài liệu đã sẵn có trong thư mục resource của máy chủ và đưa vào kho tri thức.</p>
          <div className="ai-form-row">
            <div className="field">
              <label htmlFor="ai-knowledge-resource-level">Cấp độ JLPT (tùy chọn)</label>
              <select id="ai-knowledge-resource-level" value={resourceLevel} disabled={importBusy !== ''} onChange={event => setResourceLevel(event.target.value)}>
                <option value="">Tất cả cấp độ</option>
                {levels.slice(1).map(level => <option key={level} value={level}>{level}</option>)}
              </select>
            </div>
            <Button
              variant="primary"
              busy={importBusy === 'resource'}
              disabled={importBusy !== ''}
              onClick={() => void runImport('resource', () => importAiKnowledgeResource(resourceLevel || null), 'Đã nhập xong từ thư mục resource.')}
            >
              Nhập từ resource
            </Button>
          </div>
        </div>

        <div className="ai-knowledge-panel">
          <h3>Nhập từ website</h3>
          <p className="ai-muted">Nhập mỗi địa chỉ một dòng. Nội dung trang sẽ được lấy về, chia đoạn và đưa vào kho ở trạng thái nháp.</p>
          <form
            className="ai-form"
            onSubmit={event => {
              event.preventDefault()
              const urls = parseUrls(webUrls)
              if (urls.length === 0) { setProblem('Hãy nhập ít nhất một địa chỉ website.'); return }
              void runImport('web', () => importAiKnowledgeWeb(urls, (kindOptions.find(k => k.value === webKind)?.value ?? null), webLevel || null), 'Đã nhập xong từ website.')
            }}
          >
            <div className="field">
              <label htmlFor="ai-knowledge-web-urls">Địa chỉ website</label>
              <textarea
                id="ai-knowledge-web-urls"
                value={webUrls}
                rows={5}
                spellCheck={false}
                placeholder={'https://example.com/ngu-phap-n5\nhttps://example.com/tu-vung-n5'}
                disabled={importBusy !== ''}
                onChange={event => setWebUrls(event.target.value)}
              />
            </div>
            <div className="ai-form-row">
              <div className="field">
                <label htmlFor="ai-knowledge-web-kind">Loại tài liệu (tùy chọn)</label>
                <select id="ai-knowledge-web-kind" value={webKind} disabled={importBusy !== ''} onChange={event => setWebKind(event.target.value)}>
                  <option value="">Tự suy đoán từ nội dung</option>
                  {kindOptions.map(option => <option key={option.value} value={option.value}>{option.label}</option>)}
                </select>
              </div>
              <div className="field">
                <label htmlFor="ai-knowledge-web-level">Cấp độ JLPT (tùy chọn)</label>
                <select id="ai-knowledge-web-level" value={webLevel} disabled={importBusy !== ''} onChange={event => setWebLevel(event.target.value)}>
                  <option value="">Không gắn cấp độ</option>
                  {levels.slice(1).map(level => <option key={level} value={level}>{level}</option>)}
                </select>
              </div>
              <Button type="submit" variant="primary" busy={importBusy === 'web'} disabled={importBusy !== ''}>Nhập từ website</Button>
            </div>
          </form>
        </div>

        <div className="ai-knowledge-panel">
          <h3>Nhập từ YouTube</h3>
          <p className="ai-muted">
            Nhập mỗi địa chỉ video một dòng. Hệ thống ưu tiên phụ đề của video; nếu video không có
            phụ đề, bạn có thể dán bản chép lời vào ô bên dưới (chỉ dùng cho một video).
          </p>
          <form
            className="ai-form"
            onSubmit={event => {
              event.preventDefault()
              const urls = parseUrls(youtubeUrls)
              if (urls.length === 0) { setProblem('Hãy nhập ít nhất một địa chỉ video YouTube.'); return }
              void runImport('youtube', () => importAiKnowledgeYouTube(urls, (kindOptions.find(k => k.value === youtubeKind)?.value ?? null), youtubeLevel || null, youtubeTranscript.trim() ? youtubeTranscript : null), 'Đã nhập xong từ YouTube.')
            }}
          >
            <div className="field">
              <label htmlFor="ai-knowledge-youtube-urls">Địa chỉ video YouTube</label>
              <textarea
                id="ai-knowledge-youtube-urls"
                value={youtubeUrls}
                rows={4}
                spellCheck={false}
                placeholder="https://www.youtube.com/watch?v=…"
                disabled={importBusy !== ''}
                onChange={event => setYoutubeUrls(event.target.value)}
              />
            </div>
            <div className="ai-form-row">
              <div className="field">
                <label htmlFor="ai-knowledge-youtube-kind">Loại tài liệu (tùy chọn)</label>
                <select id="ai-knowledge-youtube-kind" value={youtubeKind} disabled={importBusy !== ''} onChange={event => setYoutubeKind(event.target.value)}>
                  <option value="">Tự suy đoán từ nội dung</option>
                  {kindOptions.map(option => <option key={option.value} value={option.value}>{option.label}</option>)}
                </select>
              </div>
              <div className="field">
                <label htmlFor="ai-knowledge-youtube-level">Cấp độ JLPT (tùy chọn)</label>
                <select id="ai-knowledge-youtube-level" value={youtubeLevel} disabled={importBusy !== ''} onChange={event => setYoutubeLevel(event.target.value)}>
                  <option value="">Không gắn cấp độ</option>
                  {levels.slice(1).map(level => <option key={level} value={level}>{level}</option>)}
                </select>
              </div>
            </div>
            <div className="field">
              <label htmlFor="ai-knowledge-youtube-transcript">Bản chép lời (tùy chọn, chỉ cho một video)</label>
              <textarea
                id="ai-knowledge-youtube-transcript"
                value={youtubeTranscript}
                rows={6}
                maxLength={maxBody}
                disabled={importBusy !== ''}
                aria-describedby="ai-knowledge-youtube-transcript-count"
                onChange={event => setYoutubeTranscript(event.target.value)}
              />
              <p className="field-hint" id="ai-knowledge-youtube-transcript-count">{youtubeTranscript.length} / {maxBody} ký tự</p>
            </div>
            <Button type="submit" variant="primary" busy={importBusy === 'youtube'} disabled={importBusy !== ''}>Nhập từ YouTube</Button>
          </form>
        </div>
      </section>

      {importBusy && <LoadingState>Đang nhập tài liệu, có thể mất tới hai phút…</LoadingState>}
      {importResult && (
        <section className="ai-knowledge-panel" aria-labelledby="ai-knowledge-import-result-heading">
          <h2 id="ai-knowledge-import-result-heading">Kết quả nhập</h2>
          <p>
            Đã nhập {importResult.imported} · Trùng {importResult.duplicates} · Lỗi {importResult.failed}
          </p>
          {importResult.items.length > 0 && (
            <ul className="ai-knowledge-import-items">
              {importResult.items.map((item, index) => (
                <li key={`${item.source}-${index}`}>
                  <strong>{importStatusLabels[item.status]}</strong>{' '}
                  {item.title ? `“${item.title}” · ` : ''}{item.source}
                  {item.chunkCount > 0 ? ` · ${item.chunkCount} đoạn` : ''}
                  {item.message ? <span className="ai-knowledge-meta">{item.message}</span> : null}
                </li>
              ))}
            </ul>
          )}
        </section>
      )}
    </section>
  )
}
