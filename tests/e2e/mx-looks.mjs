import { createRequire } from 'node:module'
import assert from 'node:assert/strict'
const { chromium } = createRequire(import.meta.url)('playwright')
const browser = await chromium.launch({
  executablePath: process.env.CHROMIUM_PATH,
  args: ['--enable-unsafe-swiftshader'],
})
try {
  const page = await browser.newPage({ viewport: { width: 980, height: 665 } })
  const errors = []
  page.on('pageerror', (e) => errors.push(e.message))
  page.setDefaultTimeout(150000)
  await page.addInitScript(() => {
    localStorage.setItem('spielwerk-spiel', 'dreckflug-mx')
    localStorage.setItem('spielwerk-gpu-hinweis', '"aus"')
  })
  await page.goto('http://localhost:' + (process.env.SPIELWERK_PORT || 5178) + '/#webgl&q=low')
  await page.waitForFunction(() => window.__hub?.ready)
  const values = await page.evaluate(async () => {
    const h = window.__hub
    h.manual = true
    const values = []
    const current = () => values.push(h.game().style)
    const next = () => document.querySelector('.mx-look button:last-child').click()
    const menu = () => document.querySelector('#startOv').classList.remove('hidden')
    const play = async (i) => {
      menu()
      await document.querySelectorAll('#startOv .play')[i].onclick()
      current()
    }
    for (let i = 0; i < 5; i++) {
      current()
      next()
    }
    document.querySelector('#styles [data-k="noir"]').click()
    if (document.querySelector('.mx-look small').textContent !== 'HUB-STIL') throw Error('wrong style group')
    next()
    current()
    next()
    await play(1)
    h.stepFrames(1)
    await play(2)
    h.stepFrames(1)
    await play(0)
    await h.restart()
    current()
    return values
  })
  assert.deepEqual(values, [
    'realistic',
    'goldstunde',
    'neon',
    'comic',
    'lowpoly',
    'realistic',
    'goldstunde',
    'goldstunde',
    'goldstunde',
    'goldstunde',
  ])
  assert.equal(await page.evaluate(() => JSON.parse(localStorage.getItem('spielwerk-stil:dreckflug-mx'))), 'goldstunde')
  assert.deepEqual(errors, [])
  console.log('MX menu, general styles, three modes, saved selection and restart OK')
} finally {
  await browser.close()
}
