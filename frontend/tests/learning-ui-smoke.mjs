import assert from 'node:assert/strict'
import { readFile, mkdir } from 'node:fs/promises'
import path from 'node:path'
import { chromium, expect } from '@playwright/test'

let input = ''
for await (const chunk of process.stdin) input += chunk
const { api, origin, suffix, password, artifacts } = JSON.parse(input)
const source = JSON.parse(await readFile(new URL('../../resource/knowledge/JLPT-N5/lessons/lesson-01.curriculum-draft.json', import.meta.url), 'utf8'))
const browser = await chromium.launch({ channel: 'chrome', headless: true })
await mkdir(artifacts, { recursive: true })
let stage = 'login'
async function login(role) {
  const context = await browser.newContext({ reducedMotion: 'reduce' })
  const page = await context.newPage()
  await page.goto(origin + '/login')
  await page.getByLabel('Email', { exact: true }).fill(`AdminUi-${role}-${suffix}@example.test`)
  await page.getByLabel('Mật khẩu', { exact: true }).fill(password)
  const response = page.waitForResponse(api + '/api/auth/login')
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click()
  const auth = await (await response).json()
  await expect(page.locator('main h1')).toContainText('Hôm nay học gì?')
  return { page, token: auth.accessToken }
}
async function request(page, token, endpoint, method = 'GET', body) {
  const result = await page.evaluate(async ({ url, token, method, body }) => {
    const response = await fetch(url, { method, headers: { Authorization: `Bearer ${token}`, ...(body ? { 'Content-Type': 'application/json' } : {}) }, ...(body ? { body: JSON.stringify(body) } : {}) })
    const text = await response.text()
    return { status: response.status, data: text ? JSON.parse(text) : null }
  }, { url: api + endpoint, token, method, body })
  assert.ok(result.status >= 200 && result.status < 300, `Setup request failed (${result.status})`)
  return result.data
}
try {
  const admin = await login('Admin')
  const moderator = await login('Moderator')
  stage = 'prepare isolated source lesson, not the dev database'
  let course = await request(admin.page, admin.token, '/api/admin/courses', 'POST', { ...source.course, slug: `learn-${suffix}` })
  let lesson = await request(admin.page, admin.token, `/api/admin/courses/${course.id}/lessons`, 'POST', source.lesson)
  const later = await request(admin.page, admin.token, `/api/admin/courses/${course.id}/lessons`, 'POST', { slug: 'bai-25', title: 'Bài 25: Học tự do', sortOrder: 25 })
  const entries = new Map()
  function body(word) { return { surface: word.surface, reading: word.reading, meaningVi: word.meaningVi, partOfSpeech: word.partOfSpeech, jlptLevel: word.jlptLevel, usageNote: `BrowserContent-${suffix}`, examples: [] } }
  for (const word of source.vocabulary) entries.set(word.key, await request(admin.page, admin.token, '/api/admin/vocabulary', 'POST', body(word)))
  function examples(items) { return items.map(e => ({ sentenceJa: e.sentenceJa, reading: e.reading, translationVi: e.translationVi, sortOrder: e.sortOrder,
    segments: e.segments.map(s => ({ text: s.text, reading: s.reading, vocabularyId: s.vocabularyKey ? entries.get(s.vocabularyKey).id : null })) })) }
  for (const word of source.vocabulary) if (word.examples.length) {
    const current = entries.get(word.key)
    entries.set(word.key, await request(admin.page, admin.token, `/api/admin/vocabulary/${current.id}`, 'PUT', { ...body(word), version: current.version, examples: examples(word.examples) }))
  }
  let content = await request(admin.page, admin.token, `/api/admin/lessons/${lesson.id}/vocabulary`, 'PUT', { version: lesson.version,
    items: source.vocabulary.map((word, i) => ({ vocabularyId: entries.get(word.key).id, sortOrder: i, category: word.category })) })
  for (const g of source.grammar) content = await request(admin.page, admin.token, `/api/admin/lessons/${lesson.id}/grammar`, 'POST', {
    version: content.lesson.version, title: g.title, pattern: g.pattern, explanationVi: g.explanationVi, sortOrder: g.sortOrder, examples: examples(g.examples),
  })
  course = await request(admin.page, admin.token, `/api/admin/courses/${course.id}/publish`, 'POST', { version: course.version })
  await request(admin.page, admin.token, `/api/admin/lessons/${later.id}/publish`, 'POST', { version: later.version })

  stage = 'draft protection then published content through the learner UI'
  const learner = await login('Learner')
  const page = learner.page
  await page.goto(`${origin}/learn/lessons/${lesson.id}`)
  await expect(page.getByRole('alert')).toContainText('chưa được xuất bản')
  await expect(page.getByRole('tab')).toHaveCount(0)
  lesson = await request(moderator.page, moderator.token, `/api/admin/lessons/${lesson.id}/publish`, 'POST', { version: content.lesson.version })
  await page.getByRole('button', { name: 'Thử tải lại', exact: true }).click()
  await expect(page.getByRole('heading', { name: source.lesson.title, exact: true })).toBeVisible()
  await expect(page.getByRole('tab', { name: 'Từ vựng (47)', exact: true })).toBeVisible()
  await expect(page.getByRole('tab', { name: 'Ngữ pháp (5)', exact: true })).toBeVisible()
  await page.getByLabel('Tìm cách viết, kana hoặc nghĩa trong bài').fill('わたし')
  await page.getByRole('button', { name: 'Tìm kiếm', exact: true }).click()
  await expect(page.locator('#lesson-words-panel .learning-word')).toHaveCount(1)
  const sentence = page.locator('#lesson-words-panel .example-japanese').first()
  async function text() { return sentence.evaluate(el => { const clone = el.cloneNode(true); clone.querySelectorAll('rt,rp').forEach(e => e.remove()); return clone.textContent }) }
  assert.equal(await text(), '私は会社員です。')
  await page.getByRole('button', { name: 'Furigana: bật', exact: true }).click()
  await expect(sentence.locator('rt')).toHaveCount(0)
  assert.equal(await text(), '私は会社員です。')
  const opener = sentence.getByRole('button', { name: 'Tra từ 私', exact: true })
  await opener.focus(); await page.keyboard.press('Enter')
  await expect(page.getByRole('dialog').locator('.lookup-surface')).toHaveText('私')
  await expect(page.getByRole('dialog').locator('.lookup-reading')).toHaveText('わたし')
  await page.getByRole('dialog').getByRole('button', { name: 'Xem chi tiết', exact: true }).click()
  await expect(page.getByRole('dialog').getByRole('heading', { name: 'Ví dụ', exact: true })).toBeVisible()
  await page.keyboard.press('Escape'); await expect(opener).toBeFocused()
  await page.setViewportSize({ width: 1440, height: 1000 })
  await page.screenshot({ path: path.join(artifacts, 'reader-live-desktop.png'), fullPage: true })
  await page.setViewportSize({ width: 375, height: 1000 })
  assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true)
  await page.screenshot({ path: path.join(artifacts, 'reader-live-mobile.png'), fullPage: true })

  stage = 'grammar kana lookup and free lesson selection'
  await page.getByRole('tab', { name: /^Từ vựng/ }).focus(); await page.keyboard.press('ArrowRight')
  await expect(page.getByRole('tab', { name: 'Ngữ pháp (5)', exact: true })).toHaveAttribute('aria-selected', 'true')
  const fallback = page.locator('#lesson-grammar-panel .example-japanese').filter({ hasText: '佐藤さんは医者です。' })
  await expect(fallback).toHaveText('佐藤さんは医者です。')
  await expect(fallback.locator('rt, button')).toHaveCount(0)
  await page.getByRole('button', { name: 'Tra từ ベトナム', exact: true }).click()
  await expect(page.getByRole('dialog').locator('.lookup-surface')).toHaveText('ベトナム')
  await page.keyboard.press('Escape')
  await page.getByRole('link', { name: 'Danh sách bài học', exact: true }).click()
  await expect(page.locator('.lesson-station')).toHaveCount(2)
  await page.getByRole('button', { name: 'Danh sách', exact: true }).click()
  await page.getByRole('link', { name: 'Học Bài 25: Học tự do', exact: true }).click()
  await expect(page.getByRole('heading', { name: 'Bài 25: Học tự do', exact: true })).toBeVisible()

  stage = 'publication revoked after content was loaded'
  await page.goto(`${origin}/learn/lessons/${lesson.id}`)
  await expect(page.getByRole('heading', { name: source.lesson.title, exact: true })).toBeVisible()
  await request(admin.page, admin.token, `/api/admin/lessons/${lesson.id}/unpublish`, 'POST', { version: lesson.version })
  await page.getByRole('button', { name: 'Xem từ 私', exact: true }).click()
  await expect(page.getByRole('dialog').getByRole('alert')).toBeVisible()
  await expect(page.getByRole('dialog').locator('.lookup-surface, .lookup-meaning')).toHaveCount(0)
  await page.keyboard.press('Escape')
  await page.reload()
  await expect(page.getByRole('alert')).toContainText('chưa được xuất bản')
  await expect(page.getByRole('tab')).toHaveCount(0)
  console.log('Learning UI checks passed')
} catch (error) { console.error(`Learning UI failed at ${stage}: ${error.message}`); process.exitCode = 1 }
finally { await browser.close() }
