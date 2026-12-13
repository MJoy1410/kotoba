import { useCallback, useEffect, useMemo, useRef, useState } from 'react'

// Minimal Web Speech API declarations. TypeScript's DOM lib ships the result and
// error event shapes but not SpeechRecognition itself, and never the webkit alias,
// so the recognizer surface we touch is declared here instead of adding a package.
interface SpeechAlternative {
  readonly transcript: string
  readonly confidence: number
}
interface SpeechResult {
  readonly isFinal: boolean
  readonly length: number
  readonly [index: number]: SpeechAlternative
}
interface SpeechResultList {
  readonly length: number
  readonly [index: number]: SpeechResult
}
interface SpeechResultEvent extends Event {
  readonly resultIndex: number
  readonly results: SpeechResultList
}
interface SpeechErrorEvent extends Event {
  readonly error: string
}
interface SpeechRecognizer extends EventTarget {
  lang: string
  continuous: boolean
  interimResults: boolean
  maxAlternatives: number
  start(): void
  stop(): void
  abort(): void
  onstart: ((event: Event) => void) | null
  onend: ((event: Event) => void) | null
  onerror: ((event: SpeechErrorEvent) => void) | null
  onresult: ((event: SpeechResultEvent) => void) | null
}
interface SpeechRecognizerConstructor {
  new (): SpeechRecognizer
}

// Spoken audio is handled by the browser, but Chrome forwards it to a Google
// service, so the learner is told before the microphone is ever opened.
export const speechPrivacyNotice =
  'Nhận dạng giọng nói do trình duyệt thực hiện. Trên Chrome, đoạn ghi âm có thể được gửi tới dịch vụ nhận dạng giọng nói của Google. Kotoba chỉ nhận phần chữ sau khi bạn bấm gửi.'

export const speechUnsupportedNotice =
  'Trình duyệt này chưa hỗ trợ nhận dạng giọng nói. Bạn vẫn luyện nói được bằng cách tự gõ câu tiếng Nhật rồi đọc to theo câu trả lời.'

function recognitionMessage(code: string) {
  if (code === 'not-allowed' || code === 'service-not-allowed')
    return 'Trình duyệt chưa được phép dùng micro. Hãy cho phép quyền micro cho trang này rồi thử lại.'
  if (code === 'no-speech') return 'Chưa nghe thấy giọng nói nào. Hãy thử nói to và rõ hơn.'
  if (code === 'audio-capture') return 'Không tìm thấy micro nào. Hãy kiểm tra lại thiết bị thu âm.'
  if (code === 'network')
    return 'Không kết nối được dịch vụ nhận dạng giọng nói của trình duyệt. Hãy kiểm tra mạng rồi thử lại.'
  if (code === 'language-not-supported')
    return 'Trình duyệt này chưa nhận dạng được tiếng Nhật. Hãy gõ câu thay cho nói.'
  return 'Chưa nhận dạng được giọng nói. Hãy thử lại hoặc gõ câu bằng bàn phím.'
}

function readRecognizer(): SpeechRecognizerConstructor | null {
  if (typeof window === 'undefined') return null
  const scope = window as unknown as Record<string, unknown>
  const candidate = scope.SpeechRecognition ?? scope.webkitSpeechRecognition
  return typeof candidate === 'function' ? (candidate as SpeechRecognizerConstructor) : null
}

export function useSpeechRecognition({ lang = 'ja-JP' }: { lang?: string } = {}) {
  const Recognizer = useMemo(() => readRecognizer(), [])
  const recognizer = useRef<SpeechRecognizer | null>(null)
  const [listening, setListening] = useState(false)
  const [transcript, setTranscript] = useState('')
  const [interim, setInterim] = useState('')
  const [confidence, setConfidence] = useState<number | null>(null)
  const [error, setError] = useState<string | null>(null)
  // One recognizer per mount: a remount builds a fresh one and the old one is aborted.
  useEffect(() => {
    if (!Recognizer) return
    const instance = new Recognizer()
    instance.lang = lang
    instance.continuous = false
    instance.interimResults = true
    instance.maxAlternatives = 1
    instance.onstart = () => {
      setListening(true)
    }
    instance.onend = () => {
      setListening(false)
      setInterim('')
    }
    instance.onerror = event => {
      setListening(false)
      setInterim('')
      // `aborted` is what our own cleanup and stop() raise, never a learner-facing problem.
      if (event.error !== 'aborted') setError(recognitionMessage(event.error))
    }
    instance.onresult = event => {
      let settled = ''
      let pending = ''
      for (let index = event.resultIndex; index < event.results.length; index += 1) {
        const result = event.results[index]
        const alternative = result?.[0]
        if (!alternative) continue
        if (result.isFinal) {
          settled += alternative.transcript
          const score = alternative.confidence
          setConfidence(Number.isFinite(score) && score > 0 ? score : null)
        } else pending += alternative.transcript
      }
      setInterim(pending)
      if (settled) setTranscript(previous => previous + settled)
    }
    recognizer.current = instance
    return () => {
      recognizer.current = null
      instance.onstart = null
      instance.onend = null
      instance.onerror = null
      instance.onresult = null
      try {
        instance.abort()
      } catch {
        // Aborting a recognizer that never started throws in some browsers.
      }
      setListening(false)
      setInterim('')
    }
  }, [Recognizer, lang])
  const start = useCallback(() => {
    const instance = recognizer.current
    if (!instance) return
    setError(null)
    setInterim('')
    setTranscript('')
    setConfidence(null)
    try {
      instance.start()
    } catch {
      // start() throws when a session is already running; the running one stands.
    }
  }, [])
  const stop = useCallback(() => {
    const instance = recognizer.current
    if (!instance) return
    try {
      instance.stop()
    } catch {
      // stop() throws when nothing is running, which is already the wanted state.
    }
  }, [])
  const reset = useCallback(() => {
    setTranscript('')
    setInterim('')
    setConfidence(null)
    setError(null)
  }, [])
  return { supported: Recognizer !== null, listening, transcript, interim, confidence, error, start, stop, reset }
}

function readSynthesis(): SpeechSynthesis | null {
  if (typeof window === 'undefined') return null
  if (typeof window.speechSynthesis === 'undefined') return null
  if (typeof SpeechSynthesisUtterance === 'undefined') return null
  return window.speechSynthesis
}

function pickVoice(voices: SpeechSynthesisVoice[], lang: string) {
  const tag = lang.toLowerCase()
  const prefix = tag.slice(0, 2)
  return (
    voices.find(voice => voice.lang.toLowerCase().replace('_', '-') === tag) ??
    voices.find(voice => voice.lang.toLowerCase().startsWith(prefix)) ??
    null
  )
}

export function useSpeechSynthesis() {
  const synthesis = useMemo(() => readSynthesis(), [])
  const [voices, setVoices] = useState<SpeechSynthesisVoice[]>([])
  const [speaking, setSpeaking] = useState(false)
  useEffect(() => {
    if (!synthesis) return
    const load = () => {
      setVoices(synthesis.getVoices())
    }
    load()
    synthesis.addEventListener('voiceschanged', load)
    return () => {
      synthesis.removeEventListener('voiceschanged', load)
      try {
        synthesis.cancel()
      } catch {
        // Cancelling an empty queue is harmless but not guaranteed to be silent.
      }
      setSpeaking(false)
    }
  }, [synthesis])
  const speak = useCallback(
    (text: string, lang = 'ja-JP') => {
      if (!synthesis || !text.trim()) return
      try {
        synthesis.cancel()
        const utterance = new SpeechSynthesisUtterance(text)
        utterance.lang = lang
        const voice = pickVoice(synthesis.getVoices(), lang)
        if (voice) utterance.voice = voice
        utterance.rate = 0.95
        utterance.onstart = () => {
          setSpeaking(true)
        }
        utterance.onend = () => {
          setSpeaking(false)
        }
        utterance.onerror = () => {
          setSpeaking(false)
        }
        synthesis.speak(utterance)
      } catch {
        setSpeaking(false)
      }
    },
    [synthesis],
  )
  const cancel = useCallback(() => {
    if (!synthesis) return
    try {
      synthesis.cancel()
    } catch {
      // Nothing queued: the learner already has silence.
    }
    setSpeaking(false)
  }, [synthesis])
  return { supported: synthesis !== null, speaking, voices, speak, cancel }
}
