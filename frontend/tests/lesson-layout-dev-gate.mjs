// Read-only local acceptance of the user's existing lesson; login/logout only.
import { chromium, expect } from '@playwright/test'
import { readFile, mkdir, writeFile } from 'node:fs/promises'
import { fileURLToPath } from 'node:url'
import assert from 'node:assert/strict'

const root = new URL('../../', import.meta.url)
const credentials = await readFile(new URL('output/local-admin-credentials.txt', root), 'utf8')
const get = key => { const value = credentials.match(new RegExp(`^${key}\\s*[:=]\\s*(.+)$`, 'im'))?.[1].trim(); assert.ok(value); return value }
const origin = 'https://localhost:5173', api = 'https://localhost:7041'
const lessonId = 'ce80744e-d9a3-4088-8251-8c0b2a2de83b'
const output = new URL('output/lesson-panel-live/', root)
await mkdir(output, { recursive: true })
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
  assert.equal((await login).status(), 200); signedIn = true
  await expect(page.locator('main h1')).toContainText('Hôm nay học gì?')
  stage = 'existing lesson and noun filter'
  const read = page.waitForResponse(api + `/api/admin/lessons/${lessonId}/content`)
  await page.goto(`${origin}/admin/lessons/${lessonId}/content`)
  const content = await (await read).json()
  assert.equal(content.vocabulary.length, 47); assert.equal(content.grammar.length, 5)
  const cards = page.locator('.lesson-vocabulary-grid > li')
  await expect(cards).toHaveCount(47)
  const boxes = await Promise.all([0, 1, 2].map(i => cards.nth(i).boundingBox()))
  assert.ok(boxes.every(b => Math.abs(b.y - boxes[0].y) < 2))
  await page.screenshot({ path: fileURLToPath(new URL('vocabulary-1440.png', output)), fullPage: true })
  await page.getByLabel('Lọc từ loại', { exact: true }).selectOption('noun')
  const nounCount = content.vocabulary.filter(v => v.entry.partOfSpeech === 'Danh từ').length
  assert.ok(nounCount > 0)
  await expect(cards).toHaveCount(nounCount)
  await page.getByLabel('Lọc từ loại', { exact: true }).selectOption('verb')
  await expect(page.getByRole('heading', { name: 'Không có từ khớp bộ lọc', exact: true })).toBeVisible()
  await page.getByRole('button', { name: 'Xóa bộ lọc', exact: true }).click()
  stage = 'independent grammar panel'
  await page.getByRole('button', { name: 'Ngữ pháp 5', exact: true }).click()
  await expect(page.locator('#lesson-vocabulary-panel')).toBeHidden()
  await expect(page.locator('#lesson-grammar-panel .content-list > li')).toHaveCount(5)
  await page.screenshot({ path: fileURLToPath(new URL('grammar-1440.png', output)), fullPage: true })
  await page.reload()
  await expect(page.locator('#lesson-grammar-panel')).toBeVisible()
  stage = 'mobile layout'
  await page.setViewportSize({ width: 375, height: 1000 })
  await page.screenshot({ path: fileURLToPath(new URL('grammar-375.png', output)), fullPage: true })
  await page.getByRole('button', { name: 'Từ vựng trong bài 47', exact: true }).click()
  await expect(cards).toHaveCount(47)
  assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
  await page.screenshot({ path: fileURLToPath(new URL('vocabulary-375.png', output)), fullPage: true })
  stage = 'library action rows'
  for (const library of ['vocabulary', 'kanji']) {
    await page.goto(`${origin}/admin/${library}`)
    const items = page.locator('.vocabulary-workspace .content-list > li')
    await expect(items.first()).toBeVisible()
    for (const width of [1440, 375]) {
      await page.setViewportSize({ width, height: 1000 })
      const actions = items.first().locator(':scope > .content-actions')
      const buttons = actions.getByRole('button')
      await expect(buttons).toHaveCount(2)
      const first = await buttons.nth(0).boundingBox(), second = await buttons.nth(1).boundingBox()
      assert.ok(first.height >= 44 && first.height < 90 && second.height >= 44 && second.height < 90)
      if (width === 1440) assert.ok(Math.abs(first.y - second.y) < 2)
      assert.ok((await actions.boundingBox()).height < 180)
      assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
      await page.screenshot({ path: fileURLToPath(new URL(`${library}-library-${width}.png`, output)) })
    }
  }
  await writeFile(new URL('acceptance.json', output), JSON.stringify({ lessonId, vocabulary: 47, grammar: 5, nouns: nounCount, desktopColumns: 3, responsive: true, independentPanels: true, sourceDataUnchanged: true }, null, 2) + '\n')
  console.log('Lesson layout dev gate passed: lesson panels/filters and both library action rows at 1440/375px; no content writes.')
} catch {
  console.error(`Lesson layout dev gate failed at ${stage}; inspect the local lesson.`)
  process.exitCode = 1
} finally {
  if (signedIn) await page.evaluate(async url => { await fetch(url, { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: '{}' }) }, api + '/api/auth/logout').catch(() => {})
  await browser.close()
}
