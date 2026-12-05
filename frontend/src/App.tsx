import './App.css'

export default function App() {
  return (
    <>
      <a className="skip-link" href="#main">Đến nội dung chính</a>
      <header className="site-header">
        <a className="wordmark" href="/" translate="no">Kotoba<span lang="ja">ことば</span></a>
        <span className="preview-label">Bản phát triển</span>
      </header>
      <main id="main" tabIndex={-1}>
        <p className="greeting" lang="ja">こんにちは。</p>
        <h1>Mỗi ngày, thêm một chút tiếng Nhật.</h1>
        <p className="intro">Một nơi dành cho bài học, từ vựng và những lần ôn tập của bạn.</p>
        <section className="notice" aria-labelledby="notice-title">
          <h2 id="notice-title">Kotoba đang được xây dựng</h2>
          <p>Đây là trang khởi đầu. Chức năng đăng nhập và nội dung học chưa khả dụng; hãy quay lại khi phiên bản học tập sẵn sàng.</p>
        </section>
      </main>
      <footer>Học từng chút, hiểu thêm mỗi ngày.</footer>
    </>
  )
}
