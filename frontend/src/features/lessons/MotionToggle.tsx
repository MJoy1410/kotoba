import { useOutletContext } from 'react-router-dom'
import { Button } from '../../shared/ui/Button'

export interface StudyMotion { enabled: boolean; reduced: boolean; toggle: () => void }
export function MotionToggle() {
  const { enabled, reduced, toggle } = useOutletContext<StudyMotion>()
  const label = reduced ? 'Đã giảm chuyển động' : `Hiệu ứng: ${enabled ? 'bật' : 'tắt'}`
  return <Button className="banner-motion-toggle" aria-label={label} title={label} aria-pressed={enabled} disabled={reduced} onClick={toggle}>
    <svg viewBox="0 0 24 24" width="21" height="21" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" aria-hidden="true"><path d="M12 3v8m-5-6a8 8 0 1 0 10 0" /></svg>
  </Button>
}
