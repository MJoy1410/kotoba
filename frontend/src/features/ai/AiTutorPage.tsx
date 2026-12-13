import { useEffect, useRef, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { Button } from '../../shared/ui/Button'
import { Feedback, LoadingState } from '../../shared/ui/Feedback'
import { useAuth } from '../auth/use-auth'
import { aiRequestId, aiStatus, askLesson, correctSentence } from './ai-api'
import type { AiCorrectionView, AiLessonQaView, AiStatusView } from './types'
import './ai.css'

const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i
const levels = ['N5', 'N4', 'N3', 'N2', 'N1']

function failureMessage(failure: unknown) {
  return failure instanceof Error && failure.message
    ? failure.message
    : 'Trợ lý AI chưa trả lời được. Hãy thử lại sau một chút.'
}

function submitShortcut(event: { key: string; ctrlKey: boolean; metaKey: boolean; preventDefault: () => void }, run: () => void) {
  if (event.key !== 'Enter' || !(event.ctrlKey || event.metaKey)) return
  event.preventDefault()
  run()
}

function Citations({ id, title, items, empty }: { id: string; title: string; items: { label: string; snippet: string }[]; empty: string }) {
  return (
    <section className="ai-citations" aria-labelledby={`${id}-heading`}>
      <h3 id={`${id}-heading`}>{title}</h3>
      {items.length ? (
        <ul>
          {items.map((item, index) => (
            <li key={`${item.label}-${index}`}>
              <p className="ai-citation-label">{item.label}</p>
              <p className="ai-citation-snippet" lang="ja">{item.snippet}</p>
            </li>
          ))}
        </ul>
      ) : (
        <p className="ai-muted">{empty}</p>
      )}
    </section>
  )
}

export function AiTutorPage() {
  const { user } = useAuth()
  const allowed = !!user?.permissions.includes('ai.use')
  const [params, setParams] = useSearchParams()
  const qa = params.get('tab') === 'qa'
  const lessonParam = params.get('lessonId') ?? ''
  const [attempt, setAttempt] = useState(0)
  const [status, setStatus] = useState<AiStatusView | null>(null)
  const [statusError, setStatusError] = useState<string | null>(null)
  const [statusLoading, setStatusLoading] = useState(true)
  const [sentence, setSentence] = useState('')
  const [level, setLevel] = useState('')
  const [correction, setCorrection] = useState<AiCorrectionView | null>(null)
  const [correctionError, setCorrectionError] = useState<string | null>(null)
  const [correcting, setCorrecting] = useState(false)
  const [question, setQuestion] = useState('')
  const [answer, setAnswer] = useState<AiLessonQaView | null>(null)
  const [answerError, setAnswerError] = useState<string | null>(null)
  const [asking, setAsking] = useState(false)
  const tabs = useRef<(HTMLButtonElement | null)[]>([])
  const correctionResult = useRef<HTMLDivElement>(null)
  const answerResult = useRef<HTMLDivElement>(null)
  useEffect(() => {
    document.title = 'Trợ lý AI · Kotoba'
  }, [])
  useEffect(() => {
    if (!allowed) return
    let current = true
    aiStatus()
      .then(value => {
        if (!current) return
        setStatus(value)
        setStatusError(null)
        setStatusLoading(false)
      })
      .catch((failure: unknown) => {
        if (!current) return
        setStatus(null)
        setStatusError(failureMessage(failure))
        setStatusLoading(false)
      })
    return () => {
      current = false
    }
  }, [allowed, attempt])
  if (!allowed)
    return (
      <section className="ai-page">
        <h1>Bạn chưa có quyền dùng trợ lý AI</h1>
        <p className="ai-muted">Hãy kiểm tra lại tài khoản hoặc nhờ người quản trị mở quyền này.</p>
        <Link className="text-link" to="/account">Xem tài khoản</Link>
      </section>
    )
  const unusable = status !== null && !status.anyUsable
  const blocked = statusLoading || unusable
  function changeLesson(value: string) {
    const nextParams = new URLSearchParams(params)
    const trimmed = value.trim()
    if (trimmed) nextParams.set('lessonId', trimmed)
    else nextParams.delete('lessonId')
    nextParams.set('tab', 'qa')
    setParams(nextParams, { replace: true, preventScrollReset: true })
  }
  function pickTab(next: boolean) {
    const nextParams = new URLSearchParams(params)
    if (next) nextParams.set('tab', 'qa')
    else nextParams.delete('tab')
    setParams(nextParams, { preventScrollReset: true })
  }
  async function runCorrection() {
    const text = sentence.trim()
    if (!text || correcting) return
    setCorrecting(true)
    setCorrectionError(null)
    try {
      const result = await correctSentence({
        sentenceJa: text,
        jlptLevel: level || null,
        clientRequestId: aiRequestId(),
      })
      setCorrection(result)
      correctionResult.current?.focus()
    } catch (failure: unknown) {
      // The sentence stays in the textarea so nothing the learner typed is lost.
      setCorrectionError(failureMessage(failure))
    } finally {
      setCorrecting(false)
    }
  }
  async function runQuestion() {
    const text = question.trim()
    const lessonId = lessonParam.trim()
    if (!text || asking || !uuid.test(lessonId)) return
    setAsking(true)
    setAnswerError(null)
    try {
      const result = await askLesson(lessonId, { question: text, clientRequestId: aiRequestId() })
      setAnswer(result)
      answerResult.current?.focus()
    } catch (failure: unknown) {
      setAnswerError(failureMessage(failure))
    } finally {
      setAsking(false)
    }
  }
  const lessonReady = uuid.test(lessonParam.trim())
  return (
    <article className="ai-page" aria-labelledby="ai-heading">
      <div className="ai-heading">
        <p className="ai-kicker">Trợ lý học tiếng Nhật</p>
        <h1 id="ai-heading">Trợ lý AI</h1>
        <p className="ai-muted">
          Nhờ trợ lý sửa câu tiếng Nhật bạn vừa viết, hoặc hỏi lại những điều chưa rõ trong bài đang học.
          Trợ lý có thể nhầm, nên hãy đối chiếu với nội dung bài học.
        </p>
      </div>
      {statusLoading && <LoadingState>Đang kiểm tra trợ lý AI…</LoadingState>}
      {statusError && (
        <div className="ai-status-error">
          <Feedback kind="error">{statusError}</Feedback>
          <Button variant="secondary" onClick={() => { setStatusLoading(true); setAttempt(value => value + 1) }}>Thử kiểm tra lại</Button>
        </div>
      )}
      {unusable && (
        <section className="ai-setup-panel" aria-labelledby="ai-setup-heading">
          <h2 id="ai-setup-heading">Trợ lý chưa sẵn sàng</h2>
          <p>
            Trợ lý cần một khóa API của riêng bạn (ví dụ Gemini) hoặc một bản Ollama chạy ngay trên máy bạn.
            Khóa được lưu mã hóa và chỉ dùng cho tài khoản của bạn.
          </p>
          <p className="ai-muted">Các ô bên dưới vẫn hiển thị để bạn xem trước, nhưng tạm thời chưa gửi được.</p>
          <Link className="button primary" to="/ai/keys">Thêm khóa AI</Link>
        </section>
      )}
      {status && status.anyUsable && (
        <p className="ai-quota" role="status">
          Hôm nay đã dùng {status.dailyUsed}/{status.dailyLimit} lượt hỏi.
          {status.knowledgeReady ? ` Kho tri thức có ${status.knowledgeChunks} đoạn.` : ' Kho tri thức chung chưa có nội dung nào.'}
        </p>
      )}
      <div
        className="ai-tabs"
        role="tablist"
        aria-label="Hai cách nhờ trợ lý"
        onKeyDown={event => {
          const current = qa ? 1 : 0
          const next =
            event.key === 'Home' ? 0
            : event.key === 'End' ? 1
            : event.key === 'ArrowRight' || event.key === 'ArrowLeft' ? 1 - current
            : null
          if (next === null) return
          event.preventDefault()
          pickTab(next === 1)
          tabs.current[next]?.focus()
        }}
      >
        <button
          id="ai-correct-tab"
          ref={element => {
            tabs.current[0] = element
          }}
          role="tab"
          type="button"
          aria-selected={!qa}
          aria-controls="ai-correct-panel"
          tabIndex={qa ? -1 : 0}
          onClick={() => pickTab(false)}
        >
          Sửa câu
        </button>
        <button
          id="ai-qa-tab"
          ref={element => {
            tabs.current[1] = element
          }}
          role="tab"
          type="button"
          aria-selected={qa}
          aria-controls="ai-qa-panel"
          tabIndex={qa ? 0 : -1}
          onClick={() => pickTab(true)}
        >
          Hỏi đáp theo bài
        </button>
      </div>
      <section id="ai-correct-panel" role="tabpanel" aria-labelledby="ai-correct-tab" tabIndex={0} hidden={qa}>
        <form
          className="ai-form"
          aria-busy={correcting}
          onSubmit={event => {
            event.preventDefault()
            void runCorrection()
          }}
        >
          <div className="field">
            <label htmlFor="ai-sentence">Câu tiếng Nhật bạn muốn trợ lý sửa</label>
            <textarea
              id="ai-sentence"
              lang="ja"
              rows={4}
              maxLength={600}
              autoComplete="off"
              value={sentence}
              disabled={blocked || correcting}
              aria-describedby="ai-sentence-hint"
              onChange={event => setSentence(event.target.value)}
              onKeyDown={event => submitShortcut(event, () => void runCorrection())}
            />
            <p className="field-hint" id="ai-sentence-hint">
              {sentence.length}/600 ký tự · Nhấn Ctrl + Enter (hoặc ⌘ + Enter) để gửi.
            </p>
          </div>
          <div className="ai-form-row">
            <div className="field">
              <label htmlFor="ai-level">Trình độ (tùy chọn)</label>
              <select
                id="ai-level"
                value={level}
                disabled={blocked || correcting}
                onChange={event => setLevel(event.target.value)}
              >
                <option value="">Không chọn</option>
                {levels.map(name => (
                  <option key={name} value={name}>{name}</option>
                ))}
              </select>
            </div>
            <Button variant="primary" type="submit" busy={correcting} disabled={blocked || !sentence.trim()}>
              Sửa câu này
            </Button>
          </div>
        </form>
        {correctionError && <Feedback kind="error">{correctionError}</Feedback>}
        <div className="ai-result" aria-live="polite" tabIndex={-1} ref={correctionResult}>
          {correcting && <LoadingState>AI đang trả lời…</LoadingState>}
          {!correcting && correction && (
            <>
              <h2>Kết quả sửa câu</h2>
              <div className="ai-compare">
                <div>
                  <p className="ai-label">Câu bạn viết</p>
                  <p className="ai-japanese" lang="ja">{correction.original}</p>
                </div>
                <div>
                  <p className="ai-label">Câu sau khi sửa</p>
                  <p className="ai-japanese ai-corrected" lang="ja">{correction.corrected}</p>
                  {correction.alreadyCorrect && (
                    <p className="ai-badge-ok">Câu của bạn đã đúng, trợ lý giữ nguyên.</p>
                  )}
                </div>
              </div>
              <h3>Giải thích</h3>
              <p className="ai-prose">{correction.explanationVi}</p>
              <h3>Những điểm cần chú ý ({correction.notes.length})</h3>
              {correction.notes.length ? (
                <ul className="ai-notes">
                  {correction.notes.map((note, index) => (
                    <li key={`${note.issue}-${index}`}>
                      <p className="ai-note-issue">{note.issue}</p>
                      <p className="ai-note-fix">→ {note.fix}</p>
                      {note.grammar && <span className="ai-tag" lang="ja">{note.grammar}</span>}
                    </li>
                  ))}
                </ul>
              ) : (
                <p className="ai-muted">Trợ lý không ghi thêm điểm nào cần chú ý.</p>
              )}
              <p className="ai-muted">Trả lời bởi {correction.provider} · {correction.model}</p>
            </>
          )}
        </div>
      </section>
      <section id="ai-qa-panel" role="tabpanel" aria-labelledby="ai-qa-tab" tabIndex={0} hidden={!qa}>
        <form
          className="ai-form"
          aria-busy={asking}
          onSubmit={event => {
            event.preventDefault()
            void runQuestion()
          }}
        >
          <div className="field">
            <label htmlFor="ai-lesson">Mã bài học</label>
            <input
              id="ai-lesson"
              value={lessonParam}
              disabled={blocked || asking}
              autoComplete="off"
              spellCheck={false}
              aria-invalid={lessonParam.trim().length > 0 && !lessonReady}
              aria-describedby="ai-lesson-hint"
              onChange={event => changeLesson(event.target.value)}
            />
            <p className="field-hint" id="ai-lesson-hint">
              Dán mã bài lấy từ địa chỉ trang bài học, là phần đứng sau /learn/lessons/.
              Nếu bạn mở trang này kèm ?lessonId=… thì mã bài sẽ tự điền sẵn.
            </p>
          </div>
          <div className="field">
            <label htmlFor="ai-question">Câu hỏi của bạn về bài này</label>
            <textarea
              id="ai-question"
              rows={4}
              maxLength={500}
              autoComplete="off"
              value={question}
              disabled={blocked || asking}
              aria-describedby="ai-question-hint"
              onChange={event => setQuestion(event.target.value)}
              onKeyDown={event => submitShortcut(event, () => void runQuestion())}
            />
            <p className="field-hint" id="ai-question-hint">
              {question.length}/500 ký tự · Nhấn Ctrl + Enter (hoặc ⌘ + Enter) để gửi.
            </p>
          </div>
          <div className="ai-form-row">
            <Button variant="primary" type="submit" busy={asking} disabled={blocked || !question.trim() || !lessonReady}>
              Hỏi trợ lý
            </Button>
            {!lessonReady && <p className="ai-muted">Cần mã bài học hợp lệ trước khi hỏi.</p>}
          </div>
        </form>
        {answerError && <Feedback kind="error">{answerError}</Feedback>}
        <div className="ai-result" aria-live="polite" tabIndex={-1} ref={answerResult}>
          {asking && <LoadingState>AI đang trả lời…</LoadingState>}
          {!asking && answer && (
            <>
              <h2>Trả lời cho câu hỏi của bạn</h2>
              <p className="ai-question-echo">{answer.question}</p>
              <p className="ai-prose">{answer.answerVi}</p>
              <Citations id="ai-cite-lesson" title="Nguồn trong bài" items={answer.lesson} empty="Trợ lý không dẫn được phần nào trong bài." />
              <Citations
                id="ai-cite-knowledge"
                title="Nguồn tri thức"
                items={answer.knowledge}
                empty="Kho tri thức chung hiện chưa có nội dung nào, nên phần này để trống. Đây là chuyện bình thường."
              />
              {answer.extra.trim() && (
                <section className="ai-extra" aria-labelledby="ai-extra-heading">
                  <h3 id="ai-extra-heading">Giải thích thêm, ngoài phạm vi bài học</h3>
                  <p className="ai-prose">{answer.extra}</p>
                </section>
              )}
              <p className="ai-muted">Trả lời bởi {answer.provider} · {answer.model}</p>
            </>
          )}
        </div>
      </section>
      <p className="ai-footnote">
        Muốn luyện nói? <Link className="text-link" to="/ai/kaiwa">Mở phòng luyện nói kaiwa</Link>.
      </p>
    </article>
  )
}
