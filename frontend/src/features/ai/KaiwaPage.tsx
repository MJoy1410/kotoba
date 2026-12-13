import { useEffect, useMemo, useRef, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { Button } from '../../shared/ui/Button'
import { Feedback, LoadingState } from '../../shared/ui/Feedback'
import { useAuth } from '../auth/use-auth'
import { aiRequestId, closeAiSession, readAiSessionById, sendAiTurn, startAiSession } from './ai-api'
import type { AiSessionDetailView, AiTurnCoaching } from './types'
import { speechPrivacyNotice, speechUnsupportedNotice, useSpeechRecognition, useSpeechSynthesis } from './use-speech'
import './ai.css'

const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i
const levels = ['N5', 'N4', 'N3', 'N2', 'N1']
const suggestedTopics = ['自己紹介', '買い物', '道を聞く', 'レストラン', '学校生活']
const mutedKey = 'kotoba.kaiwa.muted'
// A turn is one LLM call: slow but bounded, so the wait bar is paced against this estimate.
const typicalWaitSeconds = 25

function failureMessage(failure: unknown) {
  return failure instanceof Error && failure.message
    ? failure.message
    : 'Trợ lý AI chưa trả lời được. Hãy thử lại sau một chút.'
}

function readMuted() {
  try {
    return window.localStorage.getItem(mutedKey) === 'on'
  } catch {
    // Private windows and blocked storage simply fall back to sound on.
    return false
  }
}

function storeMuted(value: boolean) {
  try {
    window.localStorage.setItem(mutedKey, value ? 'on' : 'off')
  } catch {
    // The preference then lasts for this page view only.
  }
}

function Coaching({ note, onSuggestion }: { note: AiTurnCoaching; onSuggestion: (text: string) => void }) {
  return (
    <details className="kaiwa-coaching">
      <summary>Góp ý cho lượt này</summary>
      {note.correctedJa && (
        <p className="kaiwa-coaching-line">
          <span className="ai-label">Câu nên nói</span>
          <span className="ai-japanese" lang="ja">{note.correctedJa}</span>
        </p>
      )}
      {note.reading && (
        <p className="kaiwa-coaching-line">
          <span className="ai-label">Cách đọc</span>
          <span lang="ja">{note.reading}</span>
        </p>
      )}
      <p className="ai-prose">{note.explanationVi}</p>
      {note.suggestions.length > 0 && (
        <>
          <p className="ai-label">Câu gợi ý — bấm để đưa vào ô nhập</p>
          <ul className="kaiwa-chips">
            {note.suggestions.map((suggestion, index) => (
              <li key={`${suggestion}-${index}`}>
                <Button variant="secondary" lang="ja" onClick={() => onSuggestion(suggestion)}>{suggestion}</Button>
              </li>
            ))}
          </ul>
        </>
      )}
    </details>
  )
}

export function KaiwaPage() {
  const { user } = useAuth()
  const allowed = !!user?.permissions.includes('ai.use')
  const [params, setParams] = useSearchParams()
  const sessionParam = params.get('session') ?? ''
  const sessionId = uuid.test(sessionParam) ? sessionParam : ''
  const speech = useSpeechRecognition({ lang: 'ja-JP' })
  const voice = useSpeechSynthesis()
  const [topic, setTopic] = useState('')
  const [level, setLevel] = useState('N5')
  const [mode, setMode] = useState<'voice' | 'text'>(speech.supported ? 'voice' : 'text')
  const [starting, setStarting] = useState(false)
  const [setupError, setSetupError] = useState<string | null>(null)
  const [attempt, setAttempt] = useState(0)
  // The open session is identified by the URL, so a reload keeps the conversation.
  const [result, setResult] = useState<{ key: string; data?: AiSessionDetailView; error?: string }>({ key: '' })
  const [coaching, setCoaching] = useState<Record<string, AiTurnCoaching>>({})
  const [limits, setLimits] = useState<Record<string, number | undefined>>({})
  const [draft, setDraft] = useState('')
  const [confidence, setConfidence] = useState<number | null>(null)
  const [sending, setSending] = useState(false)
  const [waited, setWaited] = useState(0)
  const [turnError, setTurnError] = useState<string | null>(null)
  const [closing, setClosing] = useState(false)
  const [muted, setMuted] = useState(readMuted)
  const feedbackPanel = useRef<HTMLElement>(null)
  const resultKey = `${sessionId}#${attempt}`
  useEffect(() => {
    document.title = 'Luyện nói kaiwa · Kotoba'
  }, [])
  useEffect(() => {
    if (!allowed || !sessionId) return
    let current = true
    readAiSessionById(sessionId)
      .then(value => {
        if (current) setResult({ key: resultKey, data: value })
      })
      .catch((failure: unknown) => {
        if (current) setResult({ key: resultKey, error: failureMessage(failure) })
      })
    return () => {
      current = false
    }
  }, [allowed, sessionId, resultKey])
  useEffect(() => {
    if (!sending) return
    const started = Date.now()
    const timer = window.setInterval(() => {
      setWaited(Math.round((Date.now() - started) / 1000))
    }, 1000)
    return () => {
      window.clearInterval(timer)
    }
  }, [sending])
  const loaded = result.key === resultKey ? result : null
  const detail = loaded?.data ?? null
  const detailError = loaded?.error ?? null
  const loading = sessionId !== '' && loaded === null
  const session = detail?.session ?? null
  const feedback = session?.feedback ?? null
  useEffect(() => {
    if (feedback) feedbackPanel.current?.focus()
  }, [feedback])
  const messages = useMemo(
    () => [...(detail?.messages ?? [])].sort((left, right) => left.sortOrder - right.sortOrder),
    [detail],
  )
  if (!allowed)
    return (
      <section className="ai-page">
        <h1>Bạn chưa có quyền dùng trợ lý AI</h1>
        <p className="ai-muted">Hãy kiểm tra lại tài khoản hoặc nhờ người quản trị mở quyền này.</p>
        <Link className="text-link" to="/account">Xem tài khoản</Link>
      </section>
    )
  // What recognition just heard is held by the hook until the learner edits or sends it.
  const dictated = speech.transcript
  const text = dictated ? `${draft}${dictated}` : draft
  const heard = dictated ? speech.confidence : confidence
  const turnLimit = limits[sessionId] ?? null
  const voiceMode = session ? session.voice : mode === 'voice'
  const closed = session?.status === 'Closed'
  const limitReached = turnLimit !== null && session !== null && session.turnCount >= turnLimit
  const stopReason = closed
    ? 'Buổi học này đã kết thúc. Hãy bắt đầu một buổi mới để nói tiếp.'
    : limitReached
      ? `Buổi này đã dùng hết ${turnLimit} lượt. Hãy kết thúc buổi học để nhận nhận xét.`
      : null
  const inputDisabled = sending || stopReason !== null
  const progress = Math.min(95, Math.round((waited / typicalWaitSeconds) * 100))
  function changeMute(next: boolean) {
    setMuted(next)
    storeMuted(next)
    if (next) voice.cancel()
  }
  function applyDraft(value: string) {
    setDraft(value)
    speech.reset()
  }
  function clearDraft() {
    setDraft('')
    setConfidence(null)
    speech.reset()
  }
  function updateDetail(change: (current: AiSessionDetailView) => AiSessionDetailView) {
    setResult(previous => (previous.key === resultKey && previous.data ? { key: previous.key, data: change(previous.data) } : previous))
  }
  async function beginSession() {
    if (starting) return
    setStarting(true)
    setSetupError(null)
    try {
      const created = await startAiSession({
        kind: mode === 'voice' ? 'Kaiwa' : 'Conversation',
        topic: topic.trim() || null,
        jlptLevel: level,
        voice: mode === 'voice',
      })
      clearDraft()
      setTurnError(null)
      const next = new URLSearchParams(params)
      next.set('session', created.id)
      setParams(next, { replace: true })
    } catch (failure: unknown) {
      setSetupError(failureMessage(failure))
    } finally {
      setStarting(false)
    }
  }
  async function sendTurn() {
    const body = text.trim()
    if (!body || !session || inputDisabled) return
    const spoken = heard
    speech.stop()
    setWaited(0)
    setSending(true)
    setTurnError(null)
    try {
      // A fresh request id every attempt: the backend reads a repeated one as a duplicate submit.
      const turn = await sendAiTurn(session.id, {
        text: body,
        clientRequestId: aiRequestId(),
        transcriptConfidence: spoken,
      })
      const note = turn.coaching
      updateDetail(current => ({
        ...current,
        session: { ...current.session, turnCount: turn.turnCount },
        messages: [...current.messages, turn.user, turn.assistant],
      }))
      if (note) setCoaching(previous => ({ ...previous, [turn.user.id]: note }))
      setLimits(previous => ({ ...previous, [session.id]: turn.turnLimit }))
      clearDraft()
      if (voiceMode && !muted && voice.supported) voice.speak(turn.assistant.content, 'ja-JP')
    } catch (failure: unknown) {
      // The draft stays in the box so a failed turn never loses what the learner said.
      setTurnError(failureMessage(failure))
    } finally {
      setSending(false)
    }
  }
  async function endSession() {
    if (!session || closing) return
    setClosing(true)
    setTurnError(null)
    voice.cancel()
    try {
      const closedSession = await closeAiSession(session.id)
      updateDetail(current => ({ ...current, session: closedSession }))
    } catch (failure: unknown) {
      setTurnError(failureMessage(failure))
    } finally {
      setClosing(false)
    }
  }
  function leaveSession() {
    voice.cancel()
    speech.stop()
    clearDraft()
    setTurnError(null)
    const next = new URLSearchParams(params)
    next.delete('session')
    setParams(next, { replace: true })
  }
  return (
    <article className="ai-page kaiwa-page" aria-labelledby="kaiwa-heading">
      <div className="ai-heading">
        <p className="ai-kicker">Luyện nói cùng trợ lý</p>
        <h1 id="kaiwa-heading">Kaiwa — luyện nói tiếng Nhật</h1>
        <p className="ai-muted">
          Bạn nói hoặc gõ một câu tiếng Nhật, trợ lý đáp lại bằng tiếng Nhật và góp ý sau từng lượt.
          Kết thúc buổi học sẽ có một bản nhận xét ngắn.
        </p>
      </div>
      {!sessionId && (
        <section className="kaiwa-setup" aria-labelledby="kaiwa-setup-heading">
          <h2 id="kaiwa-setup-heading">Chuẩn bị buổi nói</h2>
          {setupError && <Feedback kind="error">{setupError}</Feedback>}
          <form
            aria-busy={starting}
            onSubmit={event => {
              event.preventDefault()
              void beginSession()
            }}
          >
            <div className="field">
              <label htmlFor="kaiwa-topic">Chủ đề muốn nói (tùy chọn)</label>
              <input
                id="kaiwa-topic"
                value={topic}
                maxLength={120}
                autoComplete="off"
                disabled={starting}
                aria-describedby="kaiwa-topic-hint"
                onChange={event => setTopic(event.target.value)}
              />
              <p className="field-hint" id="kaiwa-topic-hint">{topic.length}/120 ký tự. Bỏ trống thì trợ lý tự chọn chủ đề nhẹ nhàng.</p>
            </div>
            <p className="ai-label" id="kaiwa-topic-suggestions">Chủ đề gợi ý</p>
            <ul className="kaiwa-chips" aria-labelledby="kaiwa-topic-suggestions">
              {suggestedTopics.map(name => (
                <li key={name}>
                  <Button
                    variant="secondary"
                    lang="ja"
                    aria-pressed={topic === name}
                    disabled={starting}
                    onClick={() => setTopic(name)}
                  >
                    {name}
                  </Button>
                </li>
              ))}
            </ul>
            <div className="field">
              <label htmlFor="kaiwa-level">Trình độ</label>
              <select id="kaiwa-level" value={level} disabled={starting} onChange={event => setLevel(event.target.value)}>
                {levels.map(name => (
                  <option key={name} value={name}>{name}</option>
                ))}
              </select>
            </div>
            <fieldset className="kaiwa-mode">
              <legend>Cách luyện</legend>
              <label htmlFor="kaiwa-mode-voice">
                <input
                  id="kaiwa-mode-voice"
                  type="radio"
                  name="kaiwa-mode"
                  value="voice"
                  checked={mode === 'voice'}
                  disabled={starting || !speech.supported}
                  onChange={() => setMode('voice')}
                />
                Nói — dùng micro, trợ lý đọc câu trả lời
              </label>
              <label htmlFor="kaiwa-mode-text">
                <input
                  id="kaiwa-mode-text"
                  type="radio"
                  name="kaiwa-mode"
                  value="text"
                  checked={mode === 'text'}
                  disabled={starting}
                  onChange={() => setMode('text')}
                />
                Viết — gõ câu tiếng Nhật, không bật tiếng
              </label>
            </fieldset>
            <p className="ai-notice">{speech.supported ? speechPrivacyNotice : speechUnsupportedNotice}</p>
            <Button variant="primary" type="submit" busy={starting}>Bắt đầu buổi nói</Button>
          </form>
          <p className="ai-footnote">
            Cần sửa câu hay hỏi đáp theo bài? <Link className="text-link" to="/ai">Mở trợ lý AI</Link>.
          </p>
        </section>
      )}
      {sessionId && (
        <>
          {loading && <LoadingState>Đang mở lại buổi nói…</LoadingState>}
          {detailError && (
            <div className="kaiwa-error">
              <Feedback kind="error">{detailError}</Feedback>
              <div className="ai-form-row">
                <Button variant="secondary" onClick={() => setAttempt(value => value + 1)}>Thử tải lại</Button>
                <Button onClick={leaveSession}>Bắt đầu buổi mới</Button>
              </div>
            </div>
          )}
          {session && (
            <>
              <div className="kaiwa-bar">
                <p className="kaiwa-meta">
                  {session.topic ? <span lang="ja">{session.topic}</span> : <span>Chủ đề tự do</span>}
                  {session.jlptLevel && <span className="ai-tag">{session.jlptLevel}</span>}
                  <span className="ai-tag">{session.voice ? 'Nói' : 'Viết'}</span>
                  <span className="kaiwa-count">
                    Lượt {session.turnCount}
                    {turnLimit !== null ? ` / ${turnLimit}` : ''}
                  </span>
                </p>
                <div className="ai-form-row">
                  {voice.supported && (
                    <Button variant="secondary" aria-pressed={muted} onClick={() => changeMute(!muted)}>
                      {muted ? 'Bật tiếng đọc' : 'Tắt tiếng đọc'}
                    </Button>
                  )}
                  {closed ? (
                    <Button variant="secondary" onClick={leaveSession}>Bắt đầu buổi mới</Button>
                  ) : (
                    <Button variant="secondary" busy={closing} onClick={() => void endSession()}>
                      Kết thúc buổi học
                    </Button>
                  )}
                </div>
              </div>
              <ol className="kaiwa-messages">
                {messages.map(message => (
                  <li key={message.id} className={message.role === 'User' ? 'kaiwa-turn kaiwa-mine' : 'kaiwa-turn kaiwa-partner'}>
                    <p className="ai-label">{message.role === 'User' ? 'Bạn' : 'Trợ lý'}</p>
                    <p className="ai-japanese" lang="ja">{message.content}</p>
                    {message.role === 'Assistant' && voice.supported && (
                      <Button variant="secondary" onClick={() => voice.speak(message.content, 'ja-JP')}>
                        Nghe lại
                      </Button>
                    )}
                    {message.role === 'User' && coaching[message.id] && (
                      <Coaching note={coaching[message.id]} onSuggestion={applyDraft} />
                    )}
                  </li>
                ))}
              </ol>
              {messages.length === 0 && !sending && (
                <p className="ai-muted">Hãy mở lời trước bằng một câu tiếng Nhật, ví dụ こんにちは。</p>
              )}
              {sending && (
                <div className="kaiwa-progress">
                  <p role="status">AI đang soạn câu trả lời…</p>
                  <div
                    className="kaiwa-progress-bar"
                    role="progressbar"
                    aria-valuemin={0}
                    aria-valuemax={100}
                    aria-valuenow={progress}
                    aria-valuetext={`Đã chờ ${waited} giây, một lượt thường mất 10–30 giây`}
                  >
                    <span style={{ width: `${progress}%` }} />
                  </div>
                  <p className="ai-muted" aria-hidden="true">Đã chờ {waited} giây. Một lượt thường mất 10–30 giây.</p>
                  <p className="ai-muted">
                    Lượt đã gửi không hủy được giữa đường, nhưng bạn có thể để đó rồi quay lại — tải lại trang vẫn giữ nguyên hội thoại.
                  </p>
                </div>
              )}
              {turnError && (
                <div className="kaiwa-error">
                  <Feedback kind="error">{turnError}</Feedback>
                  <Button variant="secondary" disabled={!text.trim() || sending} onClick={() => void sendTurn()}>
                    Thử lại
                  </Button>
                </div>
              )}
              {stopReason && <Feedback>{stopReason}</Feedback>}
              {feedback && (
                <section className="kaiwa-feedback" aria-labelledby="kaiwa-feedback-heading" tabIndex={-1} ref={feedbackPanel}>
                  <h2 id="kaiwa-feedback-heading">Nhận xét sau buổi nói</h2>
                  <p className="ai-prose">{feedback.summaryVi}</p>
                  <h3>Bạn làm tốt</h3>
                  {feedback.strengths.length ? (
                    <ul className="ai-notes">
                      {feedback.strengths.map((item, index) => <li key={`strength-${index}`}>{item}</li>)}
                    </ul>
                  ) : (
                    <p className="ai-muted">Trợ lý chưa ghi điểm nào.</p>
                  )}
                  <h3>Nên luyện thêm</h3>
                  {feedback.improvements.length ? (
                    <ul className="ai-notes">
                      {feedback.improvements.map((item, index) => <li key={`improve-${index}`}>{item}</li>)}
                    </ul>
                  ) : (
                    <p className="ai-muted">Trợ lý chưa ghi điểm nào.</p>
                  )}
                  {feedback.vocabulary.length > 0 && (
                    <>
                      <h3>Từ nên nhớ</h3>
                      <ul className="kaiwa-chips">
                        {feedback.vocabulary.map((word, index) => (
                          <li key={`word-${index}`}><span className="ai-tag" lang="ja">{word}</span></li>
                        ))}
                      </ul>
                    </>
                  )}
                  {feedback.score !== null && <p className="kaiwa-score">Cảm nhận chung của trợ lý: {feedback.score} điểm</p>}
                  <p className="ai-muted">
                    Đây chỉ là cảm nhận của trợ lý về buổi nói hôm nay, không phải kết quả JLPT chính thức.
                  </p>
                  <div className="ai-form-row">
                    <Button variant="primary" onClick={leaveSession}>Bắt đầu buổi mới</Button>
                    <Link className="text-link" to="/ai">Về trợ lý AI</Link>
                  </div>
                </section>
              )}
              {!closed && (
                <section className="kaiwa-composer" aria-labelledby="kaiwa-composer-heading">
                  <h2 id="kaiwa-composer-heading">Lượt nói của bạn</h2>
                  {voiceMode && speech.supported && (
                    <div className="kaiwa-mic">
                      <Button
                        className="kaiwa-talk"
                        variant="primary"
                        aria-pressed={speech.listening}
                        disabled={inputDisabled}
                        onClick={() => {
                          if (speech.listening) speech.stop()
                          else speech.start()
                        }}
                      >
                        {speech.listening ? 'Đang nghe — nhấn để dừng' : 'Nhấn để nói'}
                      </Button>
                      <p className="kaiwa-interim" aria-live="polite" lang="ja">
                        {speech.listening ? speech.interim || '…' : ''}
                      </p>
                      {speech.error && <Feedback kind="error">{speech.error}</Feedback>}
                      <p className="ai-muted">
                        Bấm một lần để bật micro, bấm lại để tắt. Phần chữ nhận được sẽ xuống ô bên dưới để bạn sửa trước khi gửi.
                      </p>
                      <p className="ai-notice">{speechPrivacyNotice}</p>
                    </div>
                  )}
                  {voiceMode && !speech.supported && <p className="ai-notice">{speechUnsupportedNotice}</p>}
                  <form
                    aria-busy={sending}
                    onSubmit={event => {
                      event.preventDefault()
                      void sendTurn()
                    }}
                  >
                    <div className="field">
                      <label htmlFor="kaiwa-draft">Câu tiếng Nhật của bạn</label>
                      <textarea
                        id="kaiwa-draft"
                        lang="ja"
                        rows={3}
                        maxLength={400}
                        autoComplete="off"
                        value={text}
                        disabled={inputDisabled}
                        aria-describedby="kaiwa-draft-hint"
                        onChange={event => {
                          if (dictated) setConfidence(speech.confidence)
                          applyDraft(event.target.value)
                        }}
                        onKeyDown={event => {
                          if (event.key !== 'Enter' || !(event.ctrlKey || event.metaKey)) return
                          event.preventDefault()
                          void sendTurn()
                        }}
                      />
                      <p className="field-hint" id="kaiwa-draft-hint">
                        {text.length}/400 ký tự · Nhấn Ctrl + Enter (hoặc ⌘ + Enter) để gửi.
                        {heard !== null && ` · Độ chắc chắn khi nhận dạng: ${Math.round(heard * 100)}%.`}
                      </p>
                    </div>
                    <div className="ai-form-row">
                      <Button variant="primary" type="submit" busy={sending} disabled={inputDisabled || !text.trim()}>
                        Gửi lượt này
                      </Button>
                    </div>
                  </form>
                </section>
              )}
            </>
          )}
        </>
      )}
    </article>
  )
}
