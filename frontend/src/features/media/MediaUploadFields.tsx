import { useRef, useState } from 'react'

const formats = {
  Pdf: { accept: '.pdf', hint: 'Tài liệu PDF · Tối đa 50 MB' },
  Audio: { accept: '.mp3,.wav,.m4a', hint: 'Audio MP3, WAV hoặc M4A · Tối đa 50 MB' },
  ImportFile: { accept: '.csv', hint: 'Bảng CSV UTF-8 · Tối đa 2 MB' },
}

export function MediaUploadFields() {
  const [kind, setKind] = useState<keyof typeof formats>('Pdf')
  const [file, setFile] = useState<File | null>(null)
  const input = useRef<HTMLInputElement>(null)
  const size = file ? file.size < 1024 ? `${file.size} B` : file.size < 1024 * 1024 ? `${(file.size / 1024).toLocaleString('vi-VN', { maximumFractionDigits: 1 })} KB` : `${(file.size / 1024 / 1024).toLocaleString('vi-VN', { maximumFractionDigits: 1 })} MB` : ''
  return <>
    <div className="field"><label htmlFor="media-kind">Loại file</label><select id="media-kind" name="kind" value={kind} onChange={e => { setKind(e.target.value as keyof typeof formats); setFile(null); if (input.current) input.current.value = '' }}><option value="Pdf">Tài liệu PDF</option><option value="Audio">Audio MP3 / WAV / M4A</option><option value="ImportFile">Nguồn CSV UTF-8</option></select></div>
    <div className="field"><label htmlFor="media-file">Chọn file</label>
      <div className={`media-upload-picker${file ? ' has-file' : ''}`}>
        <svg className="media-upload-icon" width="36" height="36" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M12 16V3m-4 4 4-4 4 4M4 15v4a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-4" /></svg>
        <span className="media-upload-cta">{file ? 'Chọn file khác' : 'Chọn file từ máy'}</span>
        <span className="media-upload-hint" id="media-file-hint">{formats[kind].hint}</span>
        <input ref={input} className="media-upload-input" id="media-file" name="file" type="file" accept={formats[kind].accept} required aria-describedby="media-file-hint media-file-selection" onChange={e => setFile(e.currentTarget.files?.[0] ?? null)} />
      </div>
      <p className={`media-upload-selection${file ? ' has-file' : ''}`} id="media-file-selection" role="status">{file ? <><strong>{file.name}</strong><span>{size}</span></> : 'Chưa chọn file. File chỉ được tải lên khi bạn bấm “Tải file”.'}</p>
    </div>
  </>
}
