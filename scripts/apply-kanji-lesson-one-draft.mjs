// Explicit local maintenance, not generic import. Default: read-only content preflight.
// Credentials stay in a gitignored local file; tokens/cookies only in memory, never stdout.
import assert from 'node:assert/strict'
import { readFile, writeFile, mkdir } from 'node:fs/promises'
import { createHash } from 'node:crypto'
import { isDeepStrictEqual } from 'node:util'

const root = new URL('../', import.meta.url)
const prepared = JSON.parse(await readFile(new URL('resource/knowledge/JLPT-N5/kanji/lesson-01.kanji-draft.json', root), 'utf8'))
assert.equal(createHash('sha256').update(await readFile(new URL(prepared.source.path, root))).digest('hex'), prepared.source.sha256, 'Source changed; regenerate and review before applying')
const apply = process.argv.includes('--apply')
const api = 'https://localhost:7041'
const credentialText = await readFile(new URL('output/local-admin-credentials.txt', root), 'utf8')
const credential = key => { const value = credentialText.match(new RegExp(`^${key}\\s*[:=]\\s*(.+)$`, 'im'))?.[1].trim(); assert.ok(value, `Local ${key} missing`); return value }
let token = '', cookie = ''
async function request(path, method = 'GET', body) {
  const r = await fetch(`${api}/api/${path}`, { method, headers: { Origin: 'https://localhost:5173', ...(token ? { Authorization: `Bearer ${token}` } : {}),
    ...(body ? { 'Content-Type': 'application/json' } : {}), ...(path === 'auth/logout' && cookie ? { Cookie: cookie } : {}) }, ...(body ? { body: JSON.stringify(body) } : {}) })
  if (!r.ok) { const problem = await r.json().catch(() => ({})); throw new Error(`Stopped: HTTP ${r.status()} (${problem.code ?? 'unknown'}); inspect draft before rerunning. No automatic retry.`) }
  if (path === 'auth/login') cookie = r.headers.get('set-cookie')?.split(';')[0] ?? ''
  return r.status === 204 ? null : r.json()
}
async function all(path) {
  const items = []
  for (let page = 1; ; page++) { const result = await request(`${path}${path.includes('?') ? '&' : '?'}page=${page}&pageSize=100`); items.push(...result.items); if (page * 100 >= result.total) return items }
}
function sourceFields(row) { return Object.fromEntries(Object.keys(prepared.characters[0].input).map(k => [k, row[k]])) }
function expectedGroup(k, kanjiId, words) {
  return { kanjiId, vocabulary: k.compounds.map((v, sortOrder) => ({ vocabularyId: words.get(`${v.surface}\u0000${v.reading}`).id, sortOrder, category: v.group })),
    examples: [{ sentenceJa: k.example.sentenceJa, reading: k.example.reading, translationVi: k.example.translationVi, sortOrder: 0 }] }
}
function storedGroups(content) {
  return (content.groups ?? []).map(g => ({ kanjiId: g.kanjiId, vocabulary: g.vocabulary.map(v => ({ vocabularyId: v.entry.id, sortOrder: v.sortOrder, category: v.category })),
    examples: g.examples.map(e => ({ sentenceJa: e.sentenceJa, reading: e.reading, translationVi: e.translationVi, sortOrder: e.sortOrder })) })).sort((a, b) => a.kanjiId.localeCompare(b.kanjiId))
}
try {
  const auth = await request('auth/login', 'POST', { email: credential('Email'), password: credential('Password') })
  token = auth.accessToken
  assert.ok(auth.user.roles.includes('Admin'), 'Existing Admin required; no role promotion is performed')
  const courses = await all('admin/courses?kind=Kanji')
  const candidates = courses.filter(c => c.jlptLevel === 'N5' && !c.archivedAt && (c.slug === 'kanji-jlpt-n5' || c.title === 'Kanji N5'))
  assert.equal(candidates.length, 1, 'Expected exactly one active Kanji N5 course; no automatic course creation')
  const course = candidates[0]
  const lessons = await all(`admin/courses/${course.id}/kanji-lessons`)
  let lesson = lessons.find(l => l.slug === prepared.lesson.slug)
  assert.ok(!lesson || !lesson.archivedAt && lesson.status === 'Draft', 'Refusing to overwrite Published/archived lesson')
  const library = await all('admin/kanji')
  const ids = new Map()
  for (const k of prepared.characters) {
    const existing = library.find(row => row.character === k.input.character)
    if (existing) { assert.ok(isDeepStrictEqual(sourceFields(existing), k.input), `Existing ${k.input.character} differs from source; refusing overwrite`); ids.set(k.input.character, existing.id) }
  }
  const before = lesson ? await request(`admin/kanji-lessons/${lesson.id}`) : null
  if (before?.items.length) {
    assert.deepEqual(before.items.map(i => i.entry.character), prepared.characters.map(k => k.input.character), 'Existing lesson content differs; refusing replacement')
    assert.ok(before.items.every((i, n) => i.sortOrder === n), 'Existing order differs; review before applying')
  }
  const vocabulary = await all('admin/vocabulary')
  const words = new Map()
  for (const k of prepared.characters) for (const v of k.compounds) {
    const matches = vocabulary.filter(w => w.surface === v.surface && w.reading === v.reading && w.meaningVi === v.meaningVi && w.jlptLevel === 'N5')
    assert.ok(matches.length <= 1, `Ambiguous vocabulary entry ${v.surface}; review before importing`)
    if (matches[0]) words.set(`${v.surface}\u0000${v.reading}`, matches[0])
  }
  if (before?.groups?.length) {
    assert.equal(words.size, 24, 'Existing content does not match complete source vocabulary; refusing overwrite')
    assert.deepEqual(storedGroups(before), prepared.characters.map(k => expectedGroup(k, ids.get(k.input.character), words)).sort((a, b) => a.kanjiId.localeCompare(b.kanjiId)), 'Existing groups differ from source; refusing overwrite')
  }
  const plan = { courseId: course.id, courseStatus: course.status, lessonId: lesson?.id ?? null, existingCharacters: ids.size, createCharacters: 5 - ids.size,
    createLesson: !lesson, existingWords: words.size, createWords: 24 - words.size, scope: '5 kanji, 24 linked compounds and 5 lesson examples', published: false,
    deferredCompoundRows: 0, deferredExamples: 0, deferredExercises: true, deferredPdf: true }
  if (!apply) { console.log(JSON.stringify({ mode: 'preflight', ...plan })); }
  else {
    // Complete content checks precede mutations. Individual API writes are transactional; whole-file import is KOT-31.
    for (const k of prepared.characters) if (!ids.has(k.input.character)) {
      const created = await request('admin/kanji', 'POST', k.input); ids.set(k.input.character, created.id)
    }
    if (!lesson) lesson = await request(`admin/courses/${course.id}/kanji-lessons`, 'POST', prepared.lesson)
    let content = await request(`admin/kanji-lessons/${lesson.id}`)
    if (!content.items.length) content = await request(`admin/kanji-lessons/${lesson.id}/items`, 'PUT', { version: content.lesson.version,
      items: prepared.characters.map((k, sortOrder) => ({ kanjiId: ids.get(k.input.character), sortOrder })) })
    assert.equal(content.lesson.status, 'Draft'); assert.equal(content.items.length, 5)
    for (let i = 0; i < content.items.length; i++) { assert.deepEqual(sourceFields(content.items[i].entry), prepared.characters[i].input); assert.equal(content.items[i].sortOrder, i) }
    for (const k of prepared.characters) for (const v of k.compounds) {
      const key = `${v.surface}\u0000${v.reading}`
      if (!words.has(key)) words.set(key, await request('admin/vocabulary', 'POST', { surface: v.surface, reading: v.reading, meaningVi: v.meaningVi,
        partOfSpeech: 'Từ/cụm từ', jlptLevel: 'N5', usageNote: 'Nguồn: Riki Nihongo, Kanji N5, bài 1. Cách đọc đầy đủ và nghĩa Việt được biên tập trong bản học liệu chuẩn hóa.', examples: [] }))
      const word = words.get(key)
      const links = await request(`admin/vocabulary/${word.id}/kanji`)
      if (!links.items.some(i => i.id === ids.get(k.input.character))) await request(`admin/vocabulary/${word.id}/kanji`, 'PUT', {
        version: links.version, kanjiIds: [...links.items.map(i => i.id), ids.get(k.input.character)] })
    }
    const groups = prepared.characters.map(k => expectedGroup(k, ids.get(k.input.character), words))
    if (!(content.groups ?? []).length) content = await request(`admin/kanji-lessons/${lesson.id}/content`, 'PUT', { version: content.lesson.version, groups })
    assert.deepEqual(storedGroups(content), [...groups].sort((a, b) => a.kanjiId.localeCompare(b.kanjiId)))
    for (const k of prepared.characters) {
      const g = content.groups.find(g => g.kanjiId === ids.get(k.input.character))
      assert.deepEqual(g.vocabulary.map(v => ({ surface: v.entry.surface, reading: v.entry.reading, meaningVi: v.entry.meaningVi, group: v.category })), k.compounds)
    }
    const report = { mode: 'applied', ...plan, lessonId: content.lesson.id, sourceSha256: prepared.source.sha256, verifiedCharacters: 5, verifiedCompounds: 24, verifiedExamples: 5,
      editorialUrl: `https://localhost:5173/admin/kanji-lessons/${content.lesson.id}/content`, published: false }
    await mkdir(new URL('output/kot14-kanji-source/', root), { recursive: true })
    await writeFile(new URL('output/kot14-kanji-source/report.json', root), JSON.stringify(report, null, 2) + '\n')
    console.log(JSON.stringify(report))
  }
} finally {
  if (token) await request('auth/logout', 'POST', {}).catch(() => {})
  token = ''; cookie = ''
}
