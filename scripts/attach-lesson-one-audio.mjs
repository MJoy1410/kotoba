// Explicit local lesson-1 maintenance. Read-only plan unless --apply is supplied.
// Never logs credentials, bearer tokens, cookies or private storage keys.
import assert from 'node:assert/strict'
import { readFile, readdir, mkdir, writeFile } from 'node:fs/promises'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { createHash } from 'node:crypto'

const root = fileURLToPath(new URL('../', import.meta.url))
const api = 'https://localhost:7041/api/'
const origin = 'https://localhost:5173'
const lessonId = 'ce80744e-d9a3-4088-8251-8c0b2a2de83b'
const apply = process.argv.includes('--apply')
const credentialText = await readFile(path.join(root, 'output/local-admin-credentials.txt'), 'utf8')
const credential = key => { const v = credentialText.match(new RegExp(`^${key}\\s*[:=]\\s*(.+)$`, 'im'))?.[1].trim(); assert.ok(v); return v }
let token = '', cookie = ''
async function request(endpoint, method = 'GET', body) {
  const multipart = body instanceof FormData
  const response = await fetch(api + endpoint, { method, headers: { Origin: origin, ...(token ? { Authorization: `Bearer ${token}` } : {}), ...(body && !multipart ? { 'Content-Type': 'application/json' } : {}), ...(endpoint === 'auth/logout' ? { Cookie: cookie } : {}) }, ...(body ? { body: multipart ? body : JSON.stringify(body) } : {}) })
  if (!response.ok) throw new Error(`Local request stopped: HTTP ${response.status}. Re-read before retrying.`)
  if (endpoint === 'auth/login') cookie = response.headers.get('set-cookie')?.split(';')[0] ?? ''
  return response.status === 204 ? null : response.json()
}
const sourceRoot = path.join(root, 'resource/JLPT-N5/listening')
const paths = await readdir(sourceRoot, { recursive: true })
const sources = []
for (const title of ['CD1.1', 'CD1.2', 'CD1.3']) {
  const matches = paths.filter(p => path.basename(p) === `${title}.mp3`)
  assert.equal(matches.length, 1, `Expected one source for ${title}`)
  const bytes = await readFile(path.join(sourceRoot, matches[0]))
  assert.ok(bytes.length > 1000 && bytes.length <= 50 * 1024 * 1024, 'Expected actual bounded audio, not an LFS pointer')
  sources.push({ title, bytes, sha256: createHash('sha256').update(bytes).digest('hex'), relativePath: path.relative(root, path.join(sourceRoot, matches[0])).replaceAll('\\', '/') })
}
try {
  const auth = await request('auth/login', 'POST', { email: credential('Email'), password: credential('Password') })
  token = auth.accessToken; assert.ok(auth.user.roles.includes('Admin'))
  const content = await request(`admin/lessons/${lessonId}/content`)
  assert.equal(content.lesson.slug, 'bai-01-ten-cua-ban-la-gi'); assert.ok(!content.lesson.archivedAt)
  const course = await request(`admin/courses/${content.lesson.courseId}`)
  assert.equal(course.kind, 'Japanese'); assert.equal(course.jlptLevel, 'N5'); assert.ok(!course.archivedAt)
  let current = await request(`admin/lessons/${lessonId}/media`)
  const library = []
  for (let page = 1; ; page++) { const result = await request(`admin/media?page=${page}&pageSize=100`); library.push(...result.items); if (page * 100 >= result.total) break }
  for (const s of sources) {
    const clash = current.audio.find(a => a.title === s.title && a.asset.sha256 !== s.sha256)
    assert.ok(!clash, `Existing ${s.title} uses another source; no overwrite`)
    s.asset = library.find(a => a.kind === 'Audio' && a.sha256 === s.sha256 && a.byteSize === s.bytes.length)
  }
  if (!apply) console.log(JSON.stringify({ mode: 'preflight', lessonId, lessonStatus: content.lesson.status, courseStatus: course.status, existingTracks: current.audio.length, sources: sources.map(s => ({ title: s.title, byteSize: s.bytes.length, reuse: !!s.asset })) }))
  else {
    for (const s of sources) if (!s.asset) {
      const form = new FormData(); form.set('kind', 'Audio'); form.set('file', new Blob([s.bytes], { type: 'audio/mpeg' }), `${s.title}.mp3`)
      s.asset = await request('admin/media', 'POST', form)
      assert.equal(s.asset.sha256, s.sha256); assert.equal(s.asset.byteSize, s.bytes.length)
    }
    current = await request(`admin/lessons/${lessonId}/media`)
    for (const s of sources) assert.ok(!current.audio.some(a => a.title === s.title && a.asset.sha256 !== s.sha256), 'Source changed while uploading; no overwrite')
    const hashes = new Set(sources.map(s => s.sha256))
    const remaining = current.audio.filter(a => !hashes.has(a.asset.sha256))
    const firstOrder = Math.max(-1, ...remaining.map(a => a.sortOrder)) + 1
    const audio = [...remaining.map(a => ({ assetId: a.asset.id, title: a.title, transcriptJa: a.transcriptJa, translationVi: a.translationVi, sortOrder: a.sortOrder })), ...sources.map((s, i) => {
      const previous = current.audio.find(a => a.asset.sha256 === s.sha256)
      return { assetId: previous?.asset.id ?? s.asset.id, title: previous?.title ?? s.title, transcriptJa: previous?.transcriptJa ?? null, translationVi: previous?.translationVi ?? null, sortOrder: firstOrder + i }
    })]
    const before = current.audio.map(a => ({ assetId: a.asset.id, title: a.title, transcriptJa: a.transcriptJa, translationVi: a.translationVi, sortOrder: a.sortOrder }))
    if (JSON.stringify(audio) !== JSON.stringify(before)) await request(`admin/lessons/${lessonId}/media`, 'PUT', { version: current.version, documents: current.documents.map(d => ({ assetId: d.asset.id, title: d.title, pageStart: d.pageStart, pageEnd: d.pageEnd, sortOrder: d.sortOrder })), audio })
    const result = await request(`lessons/${lessonId}/media`)
    for (const s of sources) assert.equal(result.audio.filter(a => a.asset.sha256 === s.sha256).length, 1)
    const report = { lessonId, courseStatus: course.status, lessonStatus: content.lesson.status, tracks: sources.map(s => ({ title: s.title, assetId: result.audio.find(a => a.asset.sha256 === s.sha256).asset.id, sha256: s.sha256, byteSize: s.bytes.length, source: s.relativePath })), preservedDocuments: result.documents.length, transcriptsImported: false }
    await mkdir(path.join(root, 'output/lesson-one-audio'), { recursive: true })
    await writeFile(path.join(root, 'output/lesson-one-audio/report.json'), JSON.stringify(report, null, 2) + '\n')
    console.log(JSON.stringify({ attached: report.tracks.map(t => t.title), learnerTracks: result.audio.length, preservedDocuments: report.preservedDocuments, lessonStatus: content.lesson.status, courseStatus: course.status }))
  }
} finally { if (token) await request('auth/logout', 'POST', {}).catch(() => {}) }
