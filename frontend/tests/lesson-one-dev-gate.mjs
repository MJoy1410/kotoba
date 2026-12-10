// Explicit local maintenance/acceptance gate, not part of CI or generic import.
// No credentials in arguments, stdout, screenshots or tracked files.
import assert from 'node:assert/strict'
import { readFile, writeFile, mkdir } from 'node:fs/promises'
import { createHash, randomBytes } from 'node:crypto'
import { fileURLToPath } from 'node:url'
import { chromium, expect } from '@playwright/test'

const root = new URL('../../', import.meta.url)
const source = JSON.parse(await readFile(new URL('resource/knowledge/JLPT-N5/lessons/lesson-01.curriculum-draft.json', root)))
assert.ok(source.source.editorialReview)
assert.equal(createHash('sha256').update(await readFile(new URL(source.source.path, root))).digest('hex'), source.source.sha256)
const apply = process.argv.includes('--apply')
const api = 'https://localhost:7041', origin = 'https://localhost:5173'
const lessonId = 'ce80744e-d9a3-4088-8251-8c0b2a2de83b'
const artifacts = new URL('output/kot13-review/', root)
await mkdir(artifacts, { recursive: true })
async function credentials(name) {
  const text = await readFile(new URL(`output/local-${name}-credentials.txt`, root), 'utf8')
  const get = key => text.match(new RegExp(`^${key}\\s*[:=]\\s*(.+)$`, 'im'))?.[1].trim()
  const email = get('Email'), password = get('Password')
  assert.ok(email && password, 'Local credential file must contain Email and Password lines.')
  return { email, password }
}
const browser = await chromium.launch({ channel: 'chrome', headless: true })
const sessions = []
let stage = 'preflight'
async function login(credential) {
  const context = await browser.newContext({ reducedMotion: 'reduce' })
  const page = await context.newPage()
  await page.goto(origin + '/login')
  await page.getByLabel('Email', { exact: true }).fill(credential.email)
  await page.getByLabel('Mật khẩu', { exact: true }).fill(credential.password)
  const response = page.waitForResponse(api + '/api/auth/login')
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click()
  const result = await response
  assert.equal(result.status(), 200, 'Local login failed')
  const auth = await result.json()
  await expect(page.locator('main h1')).toContainText('Hôm nay học gì?')
  const session = { page, token: auth.accessToken, user: auth.user }
  sessions.push(session)
  return session
}
async function request(session, endpoint, method = 'GET', body, expected = 200) {
  const result = await session.page.evaluate(async ({ url, token, method, body }) => {
    const response = await fetch(url, { method, headers: { Authorization: `Bearer ${token}`, ...(body ? { 'Content-Type': 'application/json' } : {}) }, ...(body ? { body: JSON.stringify(body) } : {}) })
    return { status: response.status, data: response.status === 204 ? null : await response.json() }
  }, { url: api + '/api/' + endpoint, token: session.token, method, body })
  assert.equal(result.status, expected, `${method} ${endpoint}: unexpected status`)
  return result.data
}
try {
  const admin = await login(await credentials('admin'))
  let content = await request(admin, `admin/lessons/${lessonId}/content`)
  const courseId = content.lesson.courseId
  let course = (await request(admin, 'admin/courses?query=jlpt-n5&pageSize=100')).items.find(c => c.id === courseId)
  assert.equal(course.slug, source.course.slug)
  assert.equal(content.lesson.slug, source.lesson.slug)
  assert.equal(content.lesson.archivedAt, null)
  assert.equal(content.vocabulary.length, 47)
  assert.equal(content.grammar.length, 5)
  const entries = new Map()
  for (const word of source.vocabulary) {
    const match = content.vocabulary.filter(v => v.entry.surface === word.surface && v.entry.reading === word.reading)
    assert.equal(match.length, 1, 'Expected unique source word')
    const entry = match[0].entry
    for (const field of ['meaningVi', 'partOfSpeech', 'jlptLevel']) assert.equal(entry[field], word[field], `Edited field: ${word.key}/${field}`)
    assert.ok(entry.usageNote === word.usageNote || entry.usageNote?.startsWith(`[source:${word.key}]`), 'Unexpected edited usage note')
    entries.set(word.key, entry)
  }
  const projectExamples = values => values.map(e => ({ sentenceJa: e.sentenceJa, reading: e.reading, translationVi: e.translationVi, sortOrder: e.sortOrder,
    segments: e.segments.map(s => ({ text: s.text, reading: s.reading, vocabularyKey: s.vocabularyKey ?? [...entries].find(([, v]) => v.id === s.vocabularyId)?.[0] ?? null })) }))
  function checkExamples(actual, expected) {
    const reviewed = projectExamples(expected)
    const legacy = reviewed.filter(e => e.sentenceJa !== source.source.editorialReview.unannotatedExample.sentenceJa)
    const current = projectExamples(actual)
    assert.ok(JSON.stringify(current) === JSON.stringify(reviewed) || JSON.stringify(current) === JSON.stringify(legacy), 'Examples were edited; review before replacing.')
  }
  for (const word of source.vocabulary) checkExamples(entries.get(word.key).examples, word.examples)
  for (const grammar of source.grammar) {
    const g = content.grammar.find(g => g.sortOrder === grammar.sortOrder)
    assert.equal(g.title, grammar.title)
    assert.equal(g.pattern, grammar.pattern)
    checkExamples(g.examples, grammar.examples)
    assert.ok(g.explanationVi === grammar.explanationVi || g.explanationVi.startsWith(grammar.explanationVi + '\n\n[source:'))
  }
  await writeFile(new URL('preflight.json', artifacts), JSON.stringify({ lessonId, courseId, status: content.lesson.status, vocabulary: 47, grammar: 5, sourceSha256: source.source.sha256, apply }, null, 2))
  if (!apply) { console.log('KOT-13 local preflight passed; no curriculum writes. Use --apply for reviewed content/publication.'); }
  else {
    const draft = content.lesson.status === 'Draft'
    if (draft) {
      stage = 'apply reviewed content while Draft'
      // Snapshot is local and contains curriculum only; never tokens/passwords.
      await writeFile(new URL('before-publication.json', artifacts), JSON.stringify({ course, content }, null, 2))
      function examples(items) { return items.map(e => ({ sentenceJa: e.sentenceJa, reading: e.reading, translationVi: e.translationVi, sortOrder: e.sortOrder,
        segments: e.segments.map(s => ({ text: s.text, reading: s.reading, vocabularyId: s.vocabularyKey ? entries.get(s.vocabularyKey).id : null })) })) }
      for (const word of source.vocabulary) {
        const current = entries.get(word.key)
        entries.set(word.key, await request(admin, `admin/vocabulary/${current.id}`, 'PUT', {
          surface: word.surface, reading: word.reading, meaningVi: word.meaningVi, partOfSpeech: word.partOfSpeech,
          jlptLevel: word.jlptLevel, usageNote: word.usageNote, version: current.version, examples: examples(word.examples),
        }))
      }
      const moderator = await login(await credentials('moderator'))
      assert.deepEqual(moderator.user.roles, ['Moderator'])
      for (const g of source.grammar) {
        const current = content.grammar.find(x => x.sortOrder === g.sortOrder)
        content = await request(moderator, `admin/grammar/${current.id}`, 'PUT', { version: content.lesson.version,
          title: g.title, pattern: g.pattern, explanationVi: g.explanationVi, sortOrder: g.sortOrder, examples: examples(g.examples) })
      }
      const learnerCredential = { email: `lesson-one-learner-${randomBytes(5).toString('hex')}@kotoba.local`, password: randomBytes(24).toString('base64url') }
      const result = await fetch(api + '/api/auth/register', { method: 'POST', headers: { Origin: origin, 'Content-Type': 'application/json' },
        body: JSON.stringify({ ...learnerCredential, displayName: 'Học viên kiểm chứng bài 1' }) })
      assert.equal(result.status, 201)
      await writeFile(new URL('output/local-lesson-one-learner-credentials.txt', root), `Email: ${learnerCredential.email}\nPassword: ${learnerCredential.password}\n`, { mode: 0o600 })
      const learner = await login(learnerCredential)
      await request(learner, `lessons/${lessonId}/content`, 'GET', undefined, 404)
      if (course.status === 'Draft') {
        course = await request(admin, `admin/courses/${courseId}`, 'PUT', { ...source.course, version: course.version })
        course = await request(admin, `admin/courses/${courseId}/publish`, 'POST', { version: course.version })
      }
      stage = 'Moderator publishes directly in real UI'
      await moderator.page.goto(`${origin}/admin/courses/${courseId}/lessons`)
      const row = moderator.page.locator('.content-list > li').filter({ hasText: source.lesson.title })
      await row.getByRole('button', { name: 'Xuất bản', exact: true }).click()
      await moderator.page.getByRole('dialog').getByRole('button', { name: 'Xuất bản', exact: true }).click()
      await expect(row.getByText('Đã xuất bản', { exact: true })).toBeVisible()
      await moderator.page.screenshot({ path: fileURLToPath(new URL('moderator-published.png', artifacts)), fullPage: true })
    }
    stage = 'Learner reads published lesson'
    const learner = await login(await credentials('lesson-one-learner'))
    const page = learner.page
    const live = await request(learner, `lessons/${lessonId}/content`)
    assert.equal(live.lesson.status, 'Published')
    assert.equal(live.vocabulary.length, 47); assert.equal(live.grammar.length, 5)
    assert.ok(!JSON.stringify(live).includes('[source:') && !JSON.stringify(live).includes('chờ review'))
    await page.goto(origin + '/learn')
    await page.setViewportSize({ width: 1440, height: 1000 })
    await page.locator('.learning-shiba').evaluate(el => el.decode())
    await expect(page.locator('.study-preview h2')).toHaveText(source.lesson.title)
    await expect(page.locator('.study-lesson-counts')).toContainText('47 từ vựng')
    await page.screenshot({ path: fileURLToPath(new URL('home-playful-1440.png', artifacts)), fullPage: true })
    await page.getByRole('link', { name: 'Tiếng Nhật N5', exact: true }).click()
    await page.getByRole('link', { name: /Bài 1: Tên của bạn là gì/ }).click()
    await expect(page.getByRole('tab', { name: 'Từ vựng (47)', exact: true })).toBeVisible()
    await page.getByRole('tab', { name: 'Ngữ pháp (5)', exact: true }).click()
    const sentences = page.locator('#lesson-grammar-panel .example-japanese')
    const originals = () => sentences.evaluateAll(elements => elements.map(el => { const clone = el.cloneNode(true); clone.querySelectorAll('rt,rp').forEach(e => e.remove()); return clone.textContent }))
    const before = await originals()
    assert.equal(before.length, 6)
    assert.ok(await sentences.locator('rt').count() > 0)
    await page.getByRole('button', { name: 'Furigana: bật', exact: true }).click()
    assert.deepEqual(await originals(), before)
    await expect(sentences.locator('rt')).toHaveCount(0)
    const fallback = sentences.filter({ hasText: '佐藤さんは医者です。' })
    await expect(fallback).toHaveText('佐藤さんは医者です。')
    await expect(fallback.getByRole('button')).toHaveCount(0)
    await page.getByRole('button', { name: 'Tra từ ベトナム', exact: true }).click()
    await expect(page.getByRole('dialog').locator('.lookup-surface')).toHaveText('ベトナム')
    await expect(page.getByRole('dialog').locator('.lookup-meaning')).toHaveText('Việt Nam')
    await page.keyboard.press('Escape')
    for (const width of [1440, 375]) {
      await page.setViewportSize({ width, height: 1000 })
      assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
      await page.screenshot({ path: fileURLToPath(new URL(`learner-${width}.png`, artifacts)), fullPage: true })
    }
    await writeFile(new URL('acceptance.json', artifacts), JSON.stringify({ lessonId, courseId, status: 'Published', vocabulary: 47, grammar: 5,
      grammarExamples: 6, sourceSha256: source.source.sha256, publishedDuringThisRun: draft, learnerRead: true, originalTextPreserved: true,
      unannotatedFallback: true, kanaLookup: true, noInternalMarkers: true, audioVerified: false }, null, 2))
    console.log('KOT-13 local lesson gate passed: Published, 47 words, 5 grammar, 6 grammar examples; learner/furigana/kana/fallback verified.')
  }
} catch (error) { console.error(`KOT-13 gate stopped at ${stage}: ${error.message}. Inspect current state; mutations are never auto-retried.`); process.exitCode = 1 }
finally {
  for (const session of sessions) await session.page.evaluate(async url => { await fetch(url, { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: '{}' }) }, api + '/api/auth/logout').catch(() => {})
  await browser.close()
}
