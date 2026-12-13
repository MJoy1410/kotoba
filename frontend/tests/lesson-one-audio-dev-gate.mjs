// Read-only local acceptance for the three authorized lesson-1 source tracks.
import { chromium, expect } from '@playwright/test'
import { readFile, writeFile } from 'node:fs/promises'
import { fileURLToPath } from 'node:url'
import assert from 'node:assert/strict'

const root = new URL('../../', import.meta.url)
const report = JSON.parse(await readFile(new URL('output/lesson-one-audio/report.json', root), 'utf8'))
const text = await readFile(new URL('output/local-lesson-one-learner-credentials.txt', root), 'utf8')
const get = key => { const value = text.match(new RegExp(`^${key}\\s*[:=]\\s*(.+)$`, 'im'))?.[1].trim(); assert.ok(value); return value }
const api = 'https://localhost:7041', origin = 'https://localhost:5173'
const browser = await chromium.launch({ channel: 'chrome', headless: true })
const context = await browser.newContext({ reducedMotion: 'reduce', viewport: { width: 1440, height: 1000 } })
const page = await context.newPage()
let stage = 'login', signedIn = false
try {
  await page.goto(origin + '/login')
  await page.getByLabel('Email', { exact: true }).fill(get('Email'))
  await page.getByLabel('Mật khẩu', { exact: true }).fill(get('Password'))
  const login = page.waitForResponse(api + '/api/auth/login')
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click()
  const authResponse = await login; assert.equal(authResponse.status(), 200)
  const auth = await authResponse.json(); signedIn = true; assert.ok(auth.user.roles.includes('Learner'))
  await expect(page.locator('main h1')).toContainText('Hôm nay học gì?')
  stage = 'learner source metadata'
  const metadata = page.waitForResponse(api + `/api/lessons/${report.lessonId}/media`)
  await page.goto(`${origin}/learn/lessons/${report.lessonId}?tab=media`)
  const media = await (await metadata).json()
  assert.equal(media.audio.length, 3)
  assert.deepEqual(media.audio.map(a => a.title), ['CD1.1', 'CD1.2', 'CD1.3'])
  const rangeAssets = new Set()
  page.on('response', r => { if (r.status() === 206) for (const track of report.tracks) if (r.url() === `${api}/api/media/${track.assetId}/content`) rangeAssets.add(track.assetId) })
  const tracks = []
  for (const track of report.tracks) {
    stage = `native playback ${track.title}`
    const row = media.audio.find(a => a.asset.id === track.assetId)
    assert.equal(row.asset.sha256, track.sha256)
    await page.getByRole('button', { name: track.title, exact: true }).click()
    const audio = page.locator('audio')
    await expect.poll(() => audio.evaluate(a => Number.isFinite(a.duration) && a.duration > 0)).toBe(true)
    await audio.evaluate(async a => { await a.play() })
    await expect.poll(() => audio.evaluate(a => a.currentTime)).toBeGreaterThan(0)
    const duration = await audio.evaluate(a => { a.pause(); return a.duration })
    assert.ok(rangeAssets.has(track.assetId))
    tracks.push({ title: track.title, durationSeconds: Math.round(duration * 100) / 100, sourceHashMatched: true, learnerPlayback: true, range206: true })
  }
  await page.screenshot({ path: fileURLToPath(new URL('output/lesson-one-audio/learner-1440.png', root)), fullPage: true })
  await page.setViewportSize({ width: 375, height: 1000 })
  assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
  await page.screenshot({ path: fileURLToPath(new URL('output/lesson-one-audio/learner-375.png', root)), fullPage: true })
  await writeFile(new URL('output/lesson-one-audio/acceptance.json', root), JSON.stringify({ lessonId: report.lessonId, tracks, responsive: true, actualLearner: true }, null, 2) + '\n')
  console.log(JSON.stringify({ learnerPlaybackVerified: tracks }))
} catch { console.error(`Lesson-1 audio check failed at ${stage}`); process.exitCode = 1 }
finally {
  if (signedIn) await page.evaluate(async url => { await fetch(url, { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: '{}' }) }, api + '/api/auth/logout').catch(() => {})
  await browser.close()
}
