import { useEffect, useState } from 'react'
import shibaStudy from '../../assets/shiba-study.webp'

// Local wall-clock time: this is a greeting, never an authentication clock.
function greetingAt(hour: number) {
  if (hour >= 5 && hour < 11)
    return {
      text: 'おはようございます',
      period: 'morning',
      label: 'Chào buổi sáng',
    }
  if (hour >= 11 && hour < 14)
    return { text: 'こんにちは', period: 'noon', label: 'Chào buổi trưa' }
  if (hour >= 14 && hour < 18)
    return { text: 'こんにちは', period: 'afternoon', label: 'Chào buổi chiều' }
  if (hour >= 18 && hour < 22)
    return { text: 'こんばんは', period: 'evening', label: 'Chào buổi tối' }
  return {
    text: '夜更かししすぎないでね',
    period: 'night',
    label: 'Khuya rồi, đừng thức quá muộn nhé',
  }
}

export function StudyControls({
  paused,
  onToggle,
}: {
  paused: boolean
  onToggle: () => void
}) {
  const [hour, setHour] = useState(() => new Date().getHours())
  const [reduced, setReduced] = useState(
    () => window.matchMedia('(prefers-reduced-motion: reduce)').matches,
  )
  useEffect(() => {
    const update = () => setHour(new Date().getHours())
    const media = window.matchMedia('(prefers-reduced-motion: reduce)')
    const change = () => setReduced(media.matches)
    const interval = window.setInterval(update, 30_000)
    document.addEventListener('visibilitychange', update)
    window.addEventListener('focus', update)
    media.addEventListener('change', change)
    return () => {
      window.clearInterval(interval)
      document.removeEventListener('visibilitychange', update)
      window.removeEventListener('focus', update)
      media.removeEventListener('change', change)
    }
  }, [])
  const greeting = greetingAt(hour)
  return (
    <div className="study-controls">
      <p className="time-greeting" data-period={greeting.period}>
        <svg
          viewBox="0 0 24 24"
          width="22"
          height="22"
          fill="none"
          stroke="currentColor"
          strokeWidth="1.7"
          aria-hidden="true"
        >
          {hour >= 5 && hour < 18 ? (
            <>
              <circle cx="12" cy="12" r="4" />
              <path d="M12 1v3m0 16v3M1 12h3m16 0h3M4 4l2 2m12 12 2 2M4 20l2-2M18 6l2-2" />
            </>
          ) : (
            <path d="M20 15A8.5 8.5 0 0 1 9 4a8.5 8.5 0 1 0 11 11Z" />
          )}
        </svg>
        <span lang="ja" title={greeting.label}>
          {greeting.text}
        </span>
      </p>
      <button
        className="motion-control"
        type="button"
        onClick={onToggle}
        aria-pressed={paused || reduced}
        disabled={reduced}
        aria-label={
          reduced
            ? 'Hiệu ứng đã tắt theo cài đặt giảm chuyển động'
            : paused
              ? 'Bật hiệu ứng gió'
              : 'Tắt hiệu ứng gió'
        }
      >
        <svg
          viewBox="0 0 24 24"
          width="19"
          height="19"
          fill="none"
          stroke="currentColor"
          strokeWidth="1.7"
          strokeLinecap="round"
          aria-hidden="true"
        >
          <path d="M3 8h12a3 3 0 1 0-3-3M3 12h16a3 3 0 1 1-3 3M3 16h5a2 2 0 1 1-2 2" />
        </svg>
        <span>
          {reduced ? 'Giảm chuyển động' : paused ? 'Gió: tắt' : 'Gió: bật'}
        </span>
      </button>
    </div>
  )
}

function Blossom({ x, y, size = 1 }: { x: number; y: number; size?: number }) {
  return (
    <g transform={`translate(${x} ${y}) scale(${size})`}>
      {[0, 72, 144, 216, 288].map((angle) => (
        <path
          key={angle}
          transform={`rotate(${angle})`}
          d="M0 1C-16-4-17-19-7-22L0-18 7-22C17-19 16-4 0 1Z"
          fill="#ffad9e"
        />
      ))}
      <circle r="4" fill="#ffdc9c" />
      {[0, 72, 144, 216, 288].map((angle) => (
        <path
          key={angle}
          transform={`rotate(${angle})`}
          d="M0-4V-11"
          stroke="#eb806f"
          strokeWidth="1.5"
        />
      ))}
    </g>
  )
}

export function StudyAmbience() {
  return (
    <div className="study-ambience" aria-hidden="true">
      <svg className="sakura-branch breeze" viewBox="0 0 420 220" fill="none">
        <path
          d="M430-10C350 64 240 48 165 100S44 128 2 171M279 51 247 4M181 91 136 42M107 129 100 199M340 32 366 100"
          stroke="#955d45"
          strokeWidth="9"
          strokeLinecap="round"
        />
        <path
          d="M196 82Q172 41 150 60Q164 83 196 82M321 45Q337 82 355 69Q344 44 321 45M96 134Q59 113 58 139Q75 150 96 134"
          fill="#9da876"
        />
        <Blossom x={350} y={32} size={0.95} />
        <Blossom x={271} y={47} size={1.2} />
        <Blossom x={193} y={88} />
        <Blossom x={132} y={47} size={0.7} />
        <Blossom x={107} y={143} size={1.1} />
        <Blossom x={41} y={158} size={0.8} />
        <Blossom x={365} y={100} size={0.75} />
      </svg>
      <svg className="wind-chime breeze" viewBox="0 0 120 290" fill="none">
        <path d="M60 0V51" stroke="#b95f4c" strokeWidth="4" />
        <g className="bell-swing breeze">
          <path
            d="M60 50C12 61 12 111 20 125Q60 138 100 125C108 111 108 61 60 50Z"
            fill="#fdfcfa"
            fillOpacity="0.85"
            stroke="#a9b0bd"
            strokeWidth="3"
          />
          <path
            d="M32 91Q30 75 46 67"
            stroke="white"
            strokeWidth="5"
            strokeLinecap="round"
          />
          <Blossom x={60} y={103} size={0.65} />
          <path
            d="M21 126Q60 139 100 126M60 134V161"
            stroke="#b98e74"
            strokeWidth="3"
          />
          <g className="bell-paper breeze">
            <path
              d="M40 159H80L75 267H35Z"
              fill="#fff5df"
              stroke="#9daab1"
              strokeWidth="3"
            />
            <path
              d="M38 244Q49 220 60 244Q70 220 77 237M38 255Q49 231 60 255Q70 231 76 248"
              stroke="#7eb9b2"
              strokeWidth="3"
            />
            <path d="M60 174V213" stroke="#df8e77" strokeWidth="2" />
          </g>
        </g>
      </svg>
      <span className="drifting-petal petal-one breeze" />
      <span className="drifting-petal petal-two breeze" />
      <span className="drifting-petal petal-three breeze" />
    </div>
  )
}

export function StudyScene() {
  return (
    <div className="study-scene" aria-hidden="true">
      <svg className="study-window" viewBox="0 0 560 620" fill="none">
        <defs>
          <clipPath id="study-window-clip">
            <path d="M28 600V271a252 252 0 0 1 504 0v329Z" />
          </clipPath>
        </defs>
        <g clipPath="url(#study-window-clip)">
          <path fill="#ffe2ca" d="M0 0h560v620H0z" />
          <circle cx="384" cy="254" r="72" fill="#ffc2a0" />
          <path
            d="M-30 440 168 289l143 140 109-127 190 176v170H-30Z"
            fill="#a8ced2"
          />
          <path
            d="m98 342 70-53 68 67-50-13-18-27-19 27-22-6Z"
            fill="#fffaf3"
          />
          <path
            d="M0 506Q80 459 138 508Q230 443 307 505Q410 450 560 506V620H0Z"
            fill="#f1b5aa"
          />
          <path
            d="M5 380h551M5 506h551M156 35v580M302 0v615M448 30v585"
            stroke="#e8ac89"
            strokeWidth="8"
          />
        </g>
        <path
          d="M28 600V271a252 252 0 0 1 504 0v329Z"
          stroke="#edb595"
          strokeWidth="16"
        />
        <path
          d="M18 608h524"
          stroke="#c99270"
          strokeWidth="14"
          strokeLinecap="round"
        />
      </svg>
      <div className="kana-scroll">
        <span lang="ja">あ</span>
        <span className="scroll-flower">✿</span>
      </div>
      <div className="study-desk" />
      <img
        className="study-shiba"
        src={shibaStudy}
        alt=""
        width="1100"
        height="825"
        fetchPriority="high"
      />
      <div className="tea-steam">
        <i className="breeze" />
        <i className="breeze" />
      </div>
      <svg className="desk-plant" viewBox="0 0 140 210" fill="none">
        <g className="plant-leaves breeze">
          <path
            d="M71 144V35M71 104 33 63M72 80l35-32"
            stroke="#5e8964"
            strokeWidth="5"
            strokeLinecap="round"
          />
          <path
            d="M70 65Q27 54 34 23Q72 23 70 65ZM72 83Q74 41 115 35Q116 71 72 83ZM67 113Q22 106 17 75Q54 70 67 113ZM76 127Q84 89 125 95Q118 129 76 127Z"
            fill="#93b87b"
            stroke="#5e8964"
            strokeWidth="3"
          />
        </g>
        <path
          d="M34 140H108L100 198Q70 212 43 198Z"
          fill="#fff3d9"
          stroke="#b68b6e"
          strokeWidth="4"
        />
        <path
          d="M39 165Q50 147 63 166Q76 147 89 166Q100 150 105 163M42 181Q54 163 67 182Q80 163 93 182Q102 171 104 177"
          stroke="#6ca9a6"
          strokeWidth="3"
        />
        <ellipse
          cx="71"
          cy="140"
          rx="36"
          ry="9"
          fill="#715445"
          stroke="#b68b6e"
          strokeWidth="4"
        />
      </svg>
    </div>
  )
}
