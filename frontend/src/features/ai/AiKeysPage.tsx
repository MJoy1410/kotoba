import { useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { Button } from '../../shared/ui/Button'
import { EmptyState, Feedback, LoadingState } from '../../shared/ui/Feedback'
import { Input } from '../../shared/ui/Input'
import { readAiKeys, readAiStatus, revokeAiKey, saveAiKey, testAiKey, useAiRead } from './ai-api'
import type { AiKeyView, AiProviderName } from './types'
import './ai-keys.css'

const providerNames = ['Gemini', 'Ollama', 'OpenAiCompatible'] as const
const providerLabels: Record<AiProviderName, string> = {
  Gemini: 'Google Gemini',
  Ollama: 'Ollama (chạy trên máy bạn)',
  OpenAiCompatible: 'Dịch vụ tương thích OpenAI',
}
// A key test answers 200 with ok:false and a raw code, so the page maps those codes itself; codes
// that arrive as an HTTP problem are already turned into Vietnamese by features/auth/api.ts.
const testMessages: Record<string, string> = {
  'ai.key_invalid': 'Nhà cung cấp không nhận khóa này. Hãy kiểm tra lại khóa, model và địa chỉ máy chủ rồi lưu lại.',
  'ai.key_storage_unavailable': 'Máy chủ chưa bật khả năng lưu khóa an toàn nên chưa đọc được khóa này. Hãy thử lại sau.',
  'ai.quota': 'Nhà cung cấp đã hết lượt hoặc đang giới hạn tần suất. Hãy chờ ít phút rồi kiểm tra lại.',
  'ai.limit_reached': 'Bạn đã dùng hết lượt AI trong ngày. Hãy kiểm tra lại vào ngày mai.',
  'ai.timeout': 'Nhà cung cấp phản hồi quá lâu. Hãy kiểm tra lại sau một chút.',
  'ai.provider_error': 'Nhà cung cấp AI đang gặp sự cố. Hãy thử lại sau ít phút.',
  'ai.invalid_output': 'Nhà cung cấp trả về nội dung chưa đúng định dạng. Hãy thử một model khác.',
  'ai.not_configured': 'Khóa này chưa dùng được. Hãy kiểm tra lại model và địa chỉ máy chủ.',
}
const dateText = (value: string) => new Date(value).toLocaleDateString('vi-VN')
const messageFor = (error: unknown, fallback: string) => (error instanceof Error ? error.message : fallback)

interface FormErrors {
  label?: string
  apiKey?: string
  model?: string
  baseUrl?: string
}

function toProvider(value: string): AiProviderName {
  return providerNames.find(name => name === value) ?? 'Gemini'
}
// The server rejects whitespace and control characters in a key; checked without a control-character
// regex so the rule that forbids those patterns stays on.
function unprintable(value: string) {
  return [...value].some(character => {
    const code = character.charCodeAt(0)
    return code < 0x20 || code === 0x7f
  })
}
function httpUrl(value: string) {
  try {
    const url = new URL(value)
    return url.protocol === 'https:' || url.protocol === 'http:'
  } catch {
    return false
  }
}

export function AiKeysPage() {
  const status = useAiRead('ai/status', readAiStatus)
  const keys = useAiRead('ai/keys', readAiKeys)
  const [provider, setProvider] = useState<AiProviderName>('Gemini')
  const [label, setLabel] = useState('')
  const [apiKey, setApiKey] = useState('')
  const [model, setModel] = useState<string | null>(null)
  const [baseUrl, setBaseUrl] = useState('')
  const [errors, setErrors] = useState<FormErrors>({})
  const [saving, setSaving] = useState(false)
  const [notice, setNotice] = useState('')
  const [problem, setProblem] = useState('')
  const [testing, setTesting] = useState('')
  const [revoking, setRevoking] = useState('')
  const [confirming, setConfirming] = useState('')
  const [tested, setTested] = useState<{ id: string; ok: boolean; message: string } | null>(null)
  const result = useRef<HTMLDivElement>(null)

  useEffect(() => {
    document.title = 'Khóa API cho AI · Kotoba'
  }, [])
  useEffect(() => {
    if (notice || problem) result.current?.focus()
  }, [notice, problem])

  const current = status.data?.providers.find(row => row.provider === provider) ?? null
  // The model field shows the chosen provider's default until the learner types one; no effect needed.
  const modelValue = model ?? current?.defaultModel ?? ''

  if (!status.allowed)
    return (
      <section className="ai-keys">
        <h1>Bạn chưa được dùng tính năng AI</h1>
        <p>
          Trang này dành cho người học đã được bật trợ lý AI. Bạn vẫn có thể học bình thường với
          các bài học và từ vựng của mình.
        </p>
        <Link className="button secondary" to="/learn">
          Về góc học tập
        </Link>
      </section>
    )

  const storageReady = status.data ? status.data.keyStorageReady : true
  const needsBase = provider === 'OpenAiCompatible'
  const allowsBase = needsBase || provider === 'Ollama'
  const requiresKey = current ? current.requiresKey : provider !== 'Ollama'
  const canSave = !!status.data && storageReady

  function validate(): FormErrors {
    const found: FormErrors = {}
    const cleanLabel = label.trim()
    if (cleanLabel.length === 0 || cleanLabel.length > 60)
      found.label = 'Hãy nhập tên gợi nhớ cho khóa, từ 1 đến 60 ký tự.'
    // These bounds are the server's (8–400 characters, no whitespace or control characters), so a key
    // the form accepts is never rejected by the API afterwards.
    const cleanKey = apiKey.trim()
    if (requiresKey) {
      if (cleanKey.length === 0) found.apiKey = 'Hãy dán khóa API của bạn vào đây.'
      else if (cleanKey.length < 8 || cleanKey.length > 400)
        found.apiKey = 'Khóa API phải dài từ 8 đến 400 ký tự. Hãy kiểm tra lại phần bạn vừa dán.'
      else if (/\s/.test(cleanKey) || unprintable(cleanKey))
        found.apiKey = 'Khóa API không được chứa khoảng trắng, dấu xuống dòng hoặc ký tự điều khiển.'
    } else if (cleanKey.length > 400) {
      found.apiKey = 'Khóa API dài tối đa 400 ký tự.'
    }
    if (modelValue.trim().length > 120) found.model = 'Tên model dài tối đa 120 ký tự.'
    const cleanBase = baseUrl.trim()
    if (allowsBase) {
      if (needsBase && cleanBase.length === 0)
        found.baseUrl = 'Dịch vụ tương thích OpenAI cần địa chỉ máy chủ, ví dụ https://api.example.com/v1.'
      else if (cleanBase.length > 300) found.baseUrl = 'Địa chỉ máy chủ dài tối đa 300 ký tự.'
      else if (cleanBase.length > 0 && !httpUrl(cleanBase))
        found.baseUrl = 'Địa chỉ phải bắt đầu bằng https:// hoặc http://.'
    }
    return found
  }

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const found = validate()
    setErrors(found)
    if (Object.keys(found).length > 0) return
    setSaving(true)
    setNotice('')
    setProblem('')
    setTested(null)
    try {
      const saved = await saveAiKey({
        provider,
        label: label.trim(),
        apiKey: apiKey.trim(),
        model: modelValue.trim(),
        baseUrl: allowsBase ? baseUrl.trim() : null,
      })
      setNotice(
        `Đã lưu khóa “${saved.label}” cho ${providerLabels[saved.provider]} (kết thúc ••••${saved.hint}). ` +
          'Kotoba sẽ không hiển thị lại khóa này. Hãy bấm Kiểm tra để xem khóa đã chạy được chưa.',
      )
      // Cleared only once the key is safely stored server side.
      setApiKey('')
      setLabel('')
      setBaseUrl('')
      setModel(null)
      keys.reload()
      status.reload()
    } catch (failure) {
      // The pasted key stays in the box so a failed save does not force the learner to find it again.
      setProblem(messageFor(failure, 'Chưa lưu được khóa. Hãy thử lại.'))
    } finally {
      setSaving(false)
    }
  }

  async function test(key: AiKeyView) {
    setTesting(key.id)
    setTested(null)
    try {
      const outcome = await testAiKey(key.id)
      const sample = (outcome.sample ?? '').trim().slice(0, 240)
      setTested({
        id: key.id,
        ok: outcome.ok,
        message: outcome.ok
          ? `Khóa chạy được với model ${outcome.model || key.model || 'mặc định'} sau ${outcome.latencyMs} ms. ${sample ? `AI trả lời thử: “${sample}”` : 'Nhà cung cấp chưa gửi câu trả lời mẫu.'}`
          : (testMessages[outcome.errorCode ?? ''] ?? 'Khóa này chưa dùng được. Hãy kiểm tra lại khóa rồi lưu khóa mới.'),
      })
      // Only the key list changes after a test (lastUsedAt); reloading the status would reset the form.
      keys.reload()
    } catch (failure) {
      setTested({ id: key.id, ok: false, message: messageFor(failure, 'Chưa kiểm tra được khóa. Hãy thử lại.') })
    } finally {
      setTesting('')
    }
  }

  async function revoke(key: AiKeyView) {
    setRevoking(key.id)
    setNotice('')
    setProblem('')
    try {
      await revokeAiKey(key.id)
      setConfirming('')
      setTested(null)
      setNotice(`Đã thu hồi khóa “${key.label}”. Kotoba không dùng khóa này cho tài khoản của bạn nữa.`)
      keys.reload()
      status.reload()
    } catch (failure) {
      setProblem(messageFor(failure, 'Chưa thu hồi được khóa. Hãy tải lại danh sách rồi thử lại.'))
    } finally {
      setRevoking('')
    }
  }

  function refresh() {
    setNotice('')
    setProblem('')
    setTested(null)
    setConfirming('')
    keys.reload()
    status.reload()
  }

  return (
    <section className="ai-keys" aria-labelledby="ai-keys-heading">
      <div className="ai-keys-title">
        <div>
          <p className="form-greeting">Trợ lý AI của Kotoba</p>
          <h1 id="ai-keys-heading">Khóa API cho tính năng AI</h1>
          <p>
            Kotoba dùng khóa API của chính bạn để chữa câu, hỏi đáp bài học và luyện nói kaiwa. Bạn
            thêm khóa một lần, kiểm tra xem khóa chạy được chưa, và có thể thu hồi bất cứ lúc nào.
          </p>
        </div>
        <Button onClick={refresh} disabled={status.loading || keys.loading || saving}>
          Tải lại trạng thái
        </Button>
      </div>

      <div className="ai-keys-result" aria-live="polite" tabIndex={-1} ref={result}>
        {notice && <p className="form-notice">{notice}</p>}
        {problem && <p className="form-alert">{problem}</p>}
      </div>

      <section className="ai-keys-panel" aria-labelledby="ai-keys-status-heading">
        <h2 id="ai-keys-status-heading">Trạng thái AI của bạn</h2>
        {status.loading && <LoadingState>Đang kiểm tra trạng thái AI…</LoadingState>}
        {status.error && <Feedback kind="error">{status.error}</Feedback>}
        {status.data && (
          <>
            <p className="ai-keys-usage">
              Hôm nay bạn đã dùng {status.data.dailyUsed}/{status.data.dailyLimit} lượt AI.{' '}
              {status.data.knowledgeReady
                ? `Kho tri thức có ${status.data.knowledgeChunks} đoạn để AI tham khảo.`
                : 'Kho tri thức chưa có dữ liệu tri thức, nên AI sẽ dựa vào nội dung bài học và kiến thức chung.'}
            </p>
            <ul className="ai-keys-status">
              {status.data.providers.map(row => (
                <li key={row.provider}>
                  <strong>{providerLabels[row.provider]}</strong>
                  <small>Model mặc định: {row.defaultModel}</small>
                  <small>
                    {row.requiresKey
                      ? 'Cần khóa API của bạn.'
                      : 'Không cần khóa nếu bạn chạy dịch vụ này trên máy mình.'}
                  </small>
                  <span
                    className={`ai-keys-badge ${row.userConfigured || row.serverConfigured ? '' : 'ai-keys-badge-off'}`}
                  >
                    {row.userConfigured
                      ? 'Đang dùng khóa của bạn'
                      : row.serverConfigured
                        ? 'Máy chủ Kotoba đã cấu hình sẵn'
                        : 'Chưa dùng được'}
                  </span>
                </li>
              ))}
            </ul>
            {!status.data.anyUsable && (
              <p className="ai-keys-warning">
                Hiện chưa có nhà cung cấp nào dùng được. Hãy thêm khóa API của bạn ở phần dưới, hoặc
                chạy Ollama trên máy của bạn rồi tải lại trang.
              </p>
            )}
            {!status.data.keyStorageReady && (
              <p className="ai-keys-warning">
                Máy chủ Kotoba chưa được cấu hình khóa mã hóa, nên chưa thể lưu khóa API một cách an
                toàn. Form thêm khóa đang tạm tắt. Bạn có thể dùng Ollama trên máy mình nếu máy chủ
                đã bật sẵn, hoặc quay lại sau khi quản trị viên cấu hình xong.
              </p>
            )}
          </>
        )}
      </section>

      <section className="ai-keys-panel" aria-labelledby="ai-keys-add-heading">
        <h2 id="ai-keys-add-heading">Thêm khóa API</h2>
        <form className="ai-keys-form" onSubmit={save} aria-busy={saving}>
          <div className="field">
            <label htmlFor="ai-key-provider">Nhà cung cấp AI</label>
            <select
              id="ai-key-provider"
              value={provider}
              disabled={!canSave || saving}
              onChange={event => {
                setProvider(toProvider(event.target.value))
                setModel(null)
                setErrors({})
              }}
            >
              {providerNames.map(name => (
                <option key={name} value={name}>
                  {providerLabels[name]}
                </option>
              ))}
            </select>
            <p className="field-hint" id="ai-key-provider-help">
              Gemini và các dịch vụ tương thích OpenAI cần khóa riêng của bạn. Ollama chạy trên máy
              bạn nên thường không cần khóa.
            </p>
          </div>
          <Input
            id="ai-key-label"
            label="Tên gợi nhớ"
            value={label}
            maxLength={60}
            autoComplete="off"
            spellCheck={false}
            disabled={!canSave || saving}
            error={errors.label}
            hint="Ví dụ: Gemini cá nhân. Tên này chỉ để bạn nhận ra khóa."
            onChange={event => setLabel(event.target.value)}
          />
          <Input
            id="ai-key-secret"
            label={requiresKey ? 'Khóa API' : 'Khóa API (có thể để trống với Ollama)'}
            type="password"
            value={apiKey}
            maxLength={400}
            autoComplete="off"
            spellCheck={false}
            disabled={!canSave || saving}
            error={errors.apiKey}
            aria-describedby="ai-key-promise"
            onChange={event => setApiKey(event.target.value)}
          />
          <div className="ai-keys-promise" id="ai-key-promise">
            Khóa này sẽ được gửi tới máy chủ Kotoba và lưu ở dạng mã hóa.
            <ul>
              <li>Khóa chỉ được dùng cho các yêu cầu AI của chính tài khoản bạn.</li>
              <li>Sau khi lưu, Kotoba không hiển thị lại khóa; bạn chỉ còn thấy 4 ký tự cuối.</li>
              <li>Bạn có thể thu hồi khóa ở trang này bất cứ lúc nào.</li>
              <li>
                Khóa vẫn nằm trên máy chủ Kotoba, nên nếu bạn muốn chắc chắn hơn, hãy tạo một khóa
                riêng cho Kotoba và đặt giới hạn chi tiêu ở trang của nhà cung cấp.
              </li>
            </ul>
          </div>
          <Input
            id="ai-key-model"
            label="Model (tùy chọn)"
            value={modelValue}
            list="ai-key-models"
            maxLength={120}
            autoComplete="off"
            spellCheck={false}
            disabled={!canSave || saving}
            error={errors.model}
            hint="Để trống để dùng model mặc định của nhà cung cấp."
            onChange={event => setModel(event.target.value)}
          />
          <datalist id="ai-key-models">
            {(current?.suggestedModels ?? []).map(name => (
              <option key={name} value={name} />
            ))}
          </datalist>
          {allowsBase && (
            <Input
              id="ai-key-base"
              label={needsBase ? 'Địa chỉ máy chủ' : 'Địa chỉ máy chủ (tùy chọn)'}
              type="url"
              inputMode="url"
              value={baseUrl}
              maxLength={300}
              autoComplete="off"
              spellCheck={false}
              disabled={!canSave || saving}
              error={errors.baseUrl}
              hint={
                needsBase
                  ? 'Ví dụ: https://api.example.com/v1'
                  : 'Để trống nếu Ollama chạy ở địa chỉ mặc định http://127.0.0.1:11434.'
              }
              onChange={event => setBaseUrl(event.target.value)}
            />
          )}
          <div className="ai-keys-actions">
            <Button type="submit" variant="primary" busy={saving} disabled={!canSave}>
              Lưu khóa
            </Button>
          </div>
        </form>
      </section>

      <section className="ai-keys-panel" aria-labelledby="ai-keys-list-heading">
        <h2 id="ai-keys-list-heading">Khóa của bạn</h2>
        {keys.loading && <LoadingState>Đang tải danh sách khóa…</LoadingState>}
        {keys.error && <Feedback kind="error">{keys.error}</Feedback>}
        {keys.data &&
          (keys.data.length === 0 ? (
            <EmptyState title="Bạn chưa thêm khóa API nào">
              Hãy thêm khóa ở phần trên để bật chữa câu, hỏi đáp bài học và luyện nói kaiwa.
            </EmptyState>
          ) : (
            <ul className="ai-keys-list">
              {keys.data.map(key => (
                <li key={key.id}>
                  <div>
                    <h3>{key.label}</h3>
                    <span className="ai-keys-meta">
                      {providerLabels[key.provider]} · {key.model || 'model mặc định'}
                    </span>
                    <span className="ai-keys-meta">
                      Khóa kết thúc <span className="ai-keys-hint">••••{key.hint}</span>
                      {key.baseUrl ? ` · ${key.baseUrl}` : ''}
                    </span>
                    <span className="ai-keys-meta">
                      Thêm ngày {dateText(key.createdAt)} ·{' '}
                      {key.lastUsedAt ? `dùng lần cuối ${dateText(key.lastUsedAt)}` : 'chưa dùng lần nào'}
                    </span>
                    {!key.active && <span className="ai-keys-revoked">Đã thu hồi</span>}
                  </div>
                  <div className="ai-keys-actions">
                    <Button
                      busy={testing === key.id}
                      disabled={!key.active || revoking === key.id}
                      onClick={() => void test(key)}
                      aria-label={`Kiểm tra khóa ${key.label}`}
                    >
                      Kiểm tra
                    </Button>
                    <Button
                      disabled={!key.active || testing === key.id || revoking === key.id}
                      onClick={() => setConfirming(confirming === key.id ? '' : key.id)}
                      aria-expanded={confirming === key.id}
                      aria-label={`Thu hồi khóa ${key.label}`}
                    >
                      Thu hồi
                    </Button>
                  </div>
                  {confirming === key.id && (
                    <div className="ai-keys-confirm">
                      <p>
                        Thu hồi khóa “{key.label}”? Các tính năng AI đang dùng khóa này sẽ dừng hoạt
                        động cho đến khi bạn thêm khóa khác. Thao tác này không thể hoàn lại.
                      </p>
                      <div className="ai-keys-actions">
                        <Button
                          variant="primary"
                          busy={revoking === key.id}
                          onClick={() => void revoke(key)}
                        >
                          Xác nhận thu hồi
                        </Button>
                        <Button disabled={revoking === key.id} onClick={() => setConfirming('')}>
                          Giữ lại khóa
                        </Button>
                      </div>
                    </div>
                  )}
                  {tested && tested.id === key.id && (
                    <p
                      className={`ai-keys-test ${tested.ok ? 'ai-keys-test-ok' : 'ai-keys-test-bad'}`}
                      aria-live="polite"
                    >
                      {tested.message}
                    </p>
                  )}
                </li>
              ))}
            </ul>
          ))}
      </section>

      <nav className="ai-keys-links" aria-label="Liên kết AI">
        <Link className="text-link" to="/ai">
          Về trợ lý AI
        </Link>
        <Link className="text-link" to="/ai/kaiwa">
          Luyện nói kaiwa
        </Link>
        <Link className="text-link" to="/learn">
          Về góc học tập
        </Link>
      </nav>
    </section>
  )
}
