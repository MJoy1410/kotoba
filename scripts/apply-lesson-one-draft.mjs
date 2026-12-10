import { readFile } from 'node:fs/promises'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const prepared = JSON.parse(await readFile(path.join(root, 'resource/knowledge/JLPT-N5/lessons/lesson-01.curriculum-draft.json'), 'utf8'))
let input = ''
for await (const part of process.stdin) input += part
const credentials = JSON.parse(input)
const api = credentials.api ?? 'https://localhost:7041'
if (api !== 'https://localhost:7041') throw new Error('This maintenance script only targets the local development API.')
let token = ''
let sessionCookie = ''
async function request(url, method = 'GET', body) {
  const response = await fetch(api + '/api/' + url, { method, headers: { Origin: 'https://localhost:5173', ...(body ? { 'Content-Type': 'application/json' } : {}), ...(token ? { Authorization: `Bearer ${token}` } : {}), ...(url === 'auth/logout' && sessionCookie ? { Cookie: sessionCookie } : {}) }, ...(body ? { body: JSON.stringify(body) } : {}) })
  if (!response.ok) { const problem = await response.json().catch(() => ({})); throw new Error(`Local draft setup stopped: HTTP ${response.status} (${problem.code ?? 'unknown'}). No automatic retry; inspect draft state before rerunning.`) }
  if (url === 'auth/login') sessionCookie = response.headers.get('set-cookie')?.split(';')[0] ?? ''
  return response.status === 204 ? null : response.json()
}
try {
  const auth = await request('auth/login', 'POST', { email: credentials.email, password: credentials.password })
  token = auth.accessToken
  if (!auth.user.roles.includes('Admin')) throw new Error('An existing Admin account is required.')
  let courses = await request('admin/courses?query=jlpt-n5&pageSize=100')
  let course = courses.items.find(c => c.slug === prepared.course.slug)
  if (!course) course = await request('admin/courses', 'POST', prepared.course)
  if (course.archivedAt) throw new Error('Refusing to use an archived course.')
  const lessons = await request(`admin/courses/${course.id}/lessons?query=bai-01-ten-cua-ban-la-gi&pageSize=100`)
  let lesson = lessons.items.find(l => l.slug === prepared.lesson.slug)
  if (!lesson) lesson = await request(`admin/courses/${course.id}/lessons`, 'POST', prepared.lesson)
  if (lesson.status !== 'Draft' || lesson.archivedAt) throw new Error('Refusing to modify a published or archived lesson.')
  if (prepared.source.editorialReview) {
    const existing = await request(`admin/lessons/${lesson.id}/content`)
    if (existing.vocabulary.length || existing.grammar.length) throw new Error('Reviewed lesson already has content. Use lesson-one-dev-gate.mjs preflight; source markers may have been removed. Refusing duplicate import.')
  }
  const library = []
  for (let page = 1; ; page++) {
    const result = await request(`admin/vocabulary?pageSize=100&page=${page}`)
    library.push(...result.items)
    if (page * 100 >= result.total) break
  }
  const ids = new Map()
  const created = new Set()
  const marker = key => `[source:${key}]`
  const wordBody = v => ({ surface: v.surface, reading: v.reading, meaningVi: v.meaningVi, partOfSpeech: v.partOfSpeech, jlptLevel: v.jlptLevel,
    usageNote: `${marker(v.key)} ${prepared.source.path}:${v.sourceLine}. Loại từ/cách đọc câu/annotation do biên soạn; chờ review KOT-13.`, examples: [] })
  for (const v of prepared.vocabulary) {
    let entry = library.find(e => e.usageNote?.includes(marker(v.key)))
    if (!entry) { entry = await request('admin/vocabulary', 'POST', wordBody(v)); created.add(v.key) }
    ids.set(v.key, entry)
  }
  function examples(values) { return values.map(e => ({ sentenceJa: e.sentenceJa, reading: e.reading, translationVi: e.translationVi, sortOrder: e.sortOrder,
    segments: e.segments.map(s => ({ text: s.text, reading: s.reading, vocabularyId: s.vocabularyKey ? ids.get(s.vocabularyKey).id : null })) })) }
  for (const v of prepared.vocabulary) if (created.has(v.key) && v.examples.length) {
    const entry = ids.get(v.key)
    ids.set(v.key, await request(`admin/vocabulary/${entry.id}`, 'PUT', { ...wordBody(v), version: entry.version, examples: examples(v.examples) }))
  }
  let content = await request(`admin/lessons/${lesson.id}/content`)
  const links = [...content.vocabulary.map(l => ({ vocabularyId: l.entry.id, sortOrder: l.sortOrder, category: l.category }))]
  let nextOrder = Math.max(-1, ...links.map(l => l.sortOrder)) + 1
  let added = false
  for (const v of prepared.vocabulary) if (!links.some(l => l.vocabularyId === ids.get(v.key).id)) { links.push({ vocabularyId: ids.get(v.key).id, sortOrder: nextOrder++, category: v.category }); added = true }
  if (added) content = await request(`admin/lessons/${lesson.id}/vocabulary`, 'PUT', { version: content.lesson.version, items: links })
  for (const g of prepared.grammar) if (!content.grammar.some(x => x.explanationVi.includes(marker(g.key)))) {
    const used = new Set(content.grammar.map(x => x.sortOrder)); let order = g.sortOrder; while (used.has(order)) order++
    content = await request(`admin/lessons/${lesson.id}/grammar`, 'POST', { version: content.lesson.version, title: g.title, pattern: g.pattern,
      explanationVi: `${g.explanationVi}\n\n${marker(g.key)} Nguồn: ${prepared.source.path}, mục 4.${g.sortOrder + 1}. Giải thích tóm tắt và cách đọc câu do biên soạn.`, sortOrder: order, examples: examples(g.examples) })
  }
  console.log(JSON.stringify({ status: content.lesson.status, lessonId: content.lesson.id, vocabulary: content.vocabulary.length, grammar: content.grammar.length,
    editorialUrl: `/admin/lessons/${content.lesson.id}/content`, published: false, transcriptsImported: false }))
} finally {
  if (token) await request('auth/logout', 'POST', {}).catch(() => {})
  token = ''
  sessionCookie = ''
}
