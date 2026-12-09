import { Link } from 'react-router-dom'
import shibaHead from '../../assets/shiba-head.webp'

export function Brand() {
  return (
    <Link className="wordmark" to="/" aria-label="Kotoba, trang chủ">
      <img
        className="brand-shiba"
        src={shibaHead}
        width="48"
        height="48"
        alt=""
      />
      <span translate="no">
        kotoba
        <span className="brand-kana" lang="ja">
          ことば
        </span>
      </span>
    </Link>
  )
}
