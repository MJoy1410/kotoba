import { useEffect, useRef, useState } from 'react'
import { getDocument, GlobalWorkerOptions } from 'pdfjs-dist'
import type { PDFDocumentProxy, RenderTask } from 'pdfjs-dist'
import pdfWorker from 'pdfjs-dist/build/pdf.worker.min.mjs?url'
import { Button } from '../../shared/ui/Button'
import { Feedback, LoadingState } from '../../shared/ui/Feedback'
import { useMediaAccess } from './learning-media'
import type { LearningDocument } from './learning-media'

GlobalWorkerOptions.workerSrc = pdfWorker

export function LearningPdfViewer({ document: attachment, editorial = false }: { document: LearningDocument; editorial?: boolean }) {
  const access = useMediaAccess(attachment.asset.id, editorial)
  const [pdf, setPdf] = useState<PDFDocumentProxy | null>(null)
  const [pageNumber, setPageNumber] = useState(attachment.pageStart ?? 1)
  const [error, setError] = useState('')
  const [pageText, setPageText] = useState('')
  const [rendering, setRendering] = useState(false)
  const [width, setWidth] = useState(0)
  const frame = useRef<HTMLDivElement>(null)
  const canvas = useRef<HTMLCanvasElement>(null)
  const start = attachment.pageStart ?? 1, end = attachment.pageEnd ?? pdf?.numPages ?? 1
  const pageEnd = attachment.pageEnd
  useEffect(() => {
    const node = frame.current
    if (!node) return
    const observer = new ResizeObserver(entries => setWidth(Math.floor(entries[0].contentRect.width)))
    observer.observe(node); return () => observer.disconnect()
  }, [])
  useEffect(() => {
    if (!access.ready) return
    let active = true
    const base = `${import.meta.env.BASE_URL}pdfjs/`
    const loading = getDocument({ url: access.url, withCredentials: true, disableStream: true, disableAutoFetch: true, rangeChunkSize: 65536, enableXfa: false, cMapUrl: `${base}cmaps/`, cMapPacked: true, standardFontDataUrl: `${base}standard_fonts/`, wasmUrl: `${base}wasm/` })
    void loading.promise.then(doc => {
      if (!active) return
      const requestedEnd = pageEnd ?? doc.numPages
      if (start > doc.numPages || requestedEnd > doc.numPages) { setError(`Khoảng trang ${start}–${requestedEnd} vượt quá ${doc.numPages} trang PDF. Hãy báo người biên soạn kiểm tra.`); return }
      setPdf(doc)
    }).catch(() => { if (active) setError('Chưa đọc được PDF. File có thể bị lỗi, có mật khẩu hoặc bạn không còn quyền truy cập.') })
    return () => { active = false; void loading.destroy() }
  }, [access.ready, access.url, start, pageEnd])
  useEffect(() => {
    if (!pdf || !access.ready || !canvas.current || !width || error) return
    let active = true; let render: RenderTask | undefined
    setRendering(true); setPageText('')
    void pdf.getPage(pageNumber).then(async page => {
      if (!active || !canvas.current) return
      const normal = page.getViewport({ scale: 1 })
      const scale = Math.min(width / normal.width, 8192 / normal.height, 8192 / normal.width)
      const viewport = page.getViewport({ scale })
      const dpr = Math.min(window.devicePixelRatio || 1, 2, Math.sqrt(16000000 / (viewport.width * viewport.height)))
      const node = canvas.current; node.width = Math.ceil(viewport.width * dpr); node.height = Math.ceil(viewport.height * dpr)
      node.style.width = `${viewport.width}px`; node.style.height = 'auto'
      render = page.render({ canvas: node, viewport, transform: dpr === 1 ? undefined : [dpr, 0, 0, dpr, 0, 0] })
      const text = await page.getTextContent()
      if (active) setPageText(text.items.map(i => 'str' in i ? i.str : '').join(' '))
      await render.promise
      if (active) setRendering(false)
    }).catch(() => { if (active) { setError('Chưa hiển thị được trang PDF. Hãy tải lại tài liệu.'); setRendering(false) } })
    return () => { active = false; render?.cancel() }
  }, [pdf, pageNumber, width, access.ready, error])
  return <section className="learning-pdf-viewer" aria-label={`PDF ${attachment.title}`}>
    <h3>{attachment.title}</h3><p className="learning-muted">{attachment.pageStart ? `Phạm vi trang PDF ${start}–${end}` : 'Toàn bộ tài liệu'} · Dùng số trang vật lý của file PDF.</p>
    {(access.error || error) && <Feedback kind="error">{access.error || error}</Feedback>}
    {(access.error || error) && <Button onClick={() => { setError(''); setPdf(null); access.retry() }}>Tải lại PDF</Button>}
    {!access.error && !error && (!access.ready || !pdf) && <LoadingState>Đang mở PDF…</LoadingState>}
    {access.ready && pdf && !error && <nav className="learning-pdf-controls" aria-label="Chuyển trang PDF"><Button disabled={pageNumber <= start || rendering} onClick={() => setPageNumber(p => p - 1)}>Trang PDF trước</Button><span role="status">Trang PDF {pageNumber} / {pdf.numPages}</span><Button disabled={pageNumber >= end || rendering} onClick={() => setPageNumber(p => p + 1)}>Trang PDF sau</Button></nav>}
    <div ref={frame} className="learning-pdf-frame" aria-busy={rendering}>{access.ready && !access.error && !error && <canvas key={`${pageNumber}:${width}`} ref={canvas} role="img" aria-label={`Trang PDF ${pageNumber} của ${attachment.title}`} />}</div>
    {access.ready && !error && pdf && <details className="learning-pdf-text"><summary>Văn bản trang PDF {pageNumber}</summary><p>{pageText || 'Trang này chưa có văn bản có thể trích xuất.'}</p></details>}
  </section>
}
