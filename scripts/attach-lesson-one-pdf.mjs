// Local-only, explicit lesson-1 source PDF attachment. No write without --apply.
import assert from 'node:assert/strict'
import { readFile, writeFile } from 'node:fs/promises'
import { createHash } from 'node:crypto'
const root = new URL('../', import.meta.url), api = 'https://localhost:7041/api/'
const kanji = process.argv.includes('--kanji'), folder = kanji ? 'kanji-one-pdf' : 'lesson-one-pdf', prefix = kanji ? 'kanji-lessons' : 'lessons'
const lessonId = kanji ? '9750a0b4-1c44-4c8d-8fb7-d6fe5a9760cc' : 'ce80744e-d9a3-4088-8251-8c0b2a2de83b', title = kanji ? 'PDF Kanji bài 1 · Số đếm (trang 1–5 sách nguồn)' : 'PDF bài 1 · Trang 12–24 sách Đa Giác Quan'
const prepared = JSON.parse(await readFile(new URL(`output/${folder}/prepared.json`, root), 'utf8'))
const bytes = await readFile(new URL(prepared.pdfPath, root))
assert.equal(createHash('sha256').update(bytes).digest('hex'), prepared.sha256)
assert.equal(prepared.pageCount, kanji ? 5 : 13); assert.ok(bytes.length < 50 * 1024 * 1024)
const credentials = await readFile(new URL('output/local-admin-credentials.txt', root), 'utf8')
const get = k => { const v = credentials.match(new RegExp(`^${k}\\s*[:=]\\s*(.+)$`, 'im'))?.[1].trim(); assert.ok(v); return v }
let token = '', cookie = ''
async function request(path, method = 'GET', body) {
  const form = body instanceof FormData
  const r = await fetch(api + path, { method, headers: { Origin: 'https://localhost:5173', ...(token ? { Authorization: `Bearer ${token}` } : {}), ...(body && !form ? { 'Content-Type': 'application/json' } : {}), ...(path === 'auth/logout' ? { Cookie: cookie } : {}) }, ...(body ? { body: form ? body : JSON.stringify(body) } : {}) })
  if (!r.ok) throw new Error(`Local request failed: HTTP ${r.status}. Re-read before retrying.`)
  if (path === 'auth/login') cookie = r.headers.get('set-cookie')?.split(';')[0] ?? ''
  return r.status === 204 ? null : r.json()
}
try {
  const auth = await request('auth/login', 'POST', { email: get('Email'), password: get('Password') }); token = auth.accessToken; assert.ok(auth.user.roles.includes('Admin'))
  const lesson = (await request(`admin/${prefix}/${lessonId}${kanji ? '' : '/content'}`)).lesson
  assert.equal(lesson.slug, kanji ? 'bai-01-so-dem-1' : 'bai-01-ten-cua-ban-la-gi'); assert.ok(!lesson.archivedAt)
  let current = await request(`admin/${prefix}/${lessonId}/media`)
  const library = []
  for (let page = 1; ; page++) { const data = await request(`admin/media?page=${page}&pageSize=100`); library.push(...data.items); if (page * 100 >= data.total) break }
  let asset = library.find(a => a.kind === 'Pdf' && a.sha256 === prepared.sha256 && a.byteSize === bytes.length)
  assert.ok(!current.documents.some(d => d.title === title && d.asset.sha256 !== prepared.sha256), 'Existing PDF title points to other source; no overwrite')
  if (!process.argv.includes('--apply')) console.log(JSON.stringify({ mode: 'preflight', lessonId, sourceBookPages: prepared.sourcePages, extractedPhysicalPages: [1, prepared.pageCount], byteSize: bytes.length, reuse: !!asset, preserveAudioTracks: current.audio.length }))
  else {
    if (!asset) { const form = new FormData(); form.set('kind', 'Pdf'); form.set('file', new Blob([bytes], { type: 'application/pdf' }), kanji ? 'N5-kanji-bai-01-so-dem.pdf' : 'N5-bai-01-ten-cua-ban-la-gi.pdf'); asset = await request('admin/media', 'POST', form) }
    assert.equal(asset.sha256, prepared.sha256)
    current = await request(`admin/${prefix}/${lessonId}/media`)
    const documents = current.documents.map(d => ({ assetId: d.asset.id, title: d.title, pageStart: d.pageStart, pageEnd: d.pageEnd, sortOrder: d.sortOrder }))
    const old = current.documents.find(d => d.asset.sha256 === prepared.sha256)
    if (!old) documents.push({ assetId: asset.id, title, pageStart: 1, pageEnd: prepared.pageCount, sortOrder: Math.max(-1, ...documents.map(d => d.sortOrder)) + 1 })
    else assert.ok(old.pageStart === 1 && old.pageEnd === prepared.pageCount, 'Existing PDF range differs; no overwrite')
    const audio = current.audio.map(a => ({ assetId: a.asset.id, title: a.title, transcriptJa: a.transcriptJa, translationVi: a.translationVi, sortOrder: a.sortOrder }))
    if (!old) await request(`admin/${prefix}/${lessonId}/media`, 'PUT', { version: current.version, documents, audio })
    const after = await request(`${prefix}/${lessonId}/media`)
    assert.deepEqual(after.audio.map(a => ({ assetId: a.asset.id, title: a.title, transcriptJa: a.transcriptJa, translationVi: a.translationVi, sortOrder: a.sortOrder })), audio)
    const attached = after.documents.filter(d => d.asset.sha256 === prepared.sha256); assert.equal(attached.length, 1)
    const report = { lessonId, documentId: attached[0].id, assetId: asset.id, title, sourceBookPages: prepared.sourcePages, extractedPhysicalPages: [1, prepared.pageCount], sha256: prepared.sha256, byteSize: bytes.length, audioTracksPreserved: after.audio.length, lessonStatusUnchanged: lesson.status }
    await writeFile(new URL(`output/${folder}/report.json`, root), JSON.stringify(report, null, 2) + '\n')
    console.log(JSON.stringify({ attachedPdf: title, pages: prepared.pageCount, audioTracksPreserved: after.audio.length }))
  }
} finally { if (token) await request('auth/logout', 'POST', {}).catch(() => {}) }
