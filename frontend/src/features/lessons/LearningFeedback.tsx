import { Link } from 'react-router-dom'
import { Button } from '../../shared/ui/Button'
import { Feedback } from '../../shared/ui/Feedback'

export function LearningError({ error, status, retry }: { error: string; status?: number; retry: () => void }) {
  return <div className="learning-error">
    <Feedback kind="error">{status === 404 ? 'Nội dung chưa được xuất bản, đã được gỡ hoặc không còn khả dụng.' : error}</Feedback>
    <div className="learning-actions"><Button variant="secondary" onClick={retry}>Thử tải lại</Button><Link className="text-link" to="/learn">Về khóa học</Link></div>
  </div>
}
export function LearningDenied() {
  return <section><h1>Bạn chưa có quyền học nội dung này</h1><p>Hãy kiểm tra lại tài khoản hoặc liên hệ người quản trị.</p><Link className="text-link" to="/account">Xem tài khoản</Link></section>
}
