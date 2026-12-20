// Use the same static hub and Chromium settings as yard.mjs.
import { createRequire } from 'node:module'
import assert from 'node:assert/strict'
const { chromium } = createRequire(import.meta.url)('playwright')
const browser = await chromium.launch({
  executablePath: process.env.CHROMIUM_PATH,
  args: ['--enable-unsafe-swiftshader'],
})
try {
  const page = await browser.newPage({ viewport: { width: 850, height: 480 } })
  const errors = []
  page.on('pageerror', (e) => errors.push(e.message))
  await page.addInitScript(() => {
    localStorage.setItem('spielwerk-spiel', 'dreckflug-mx')
    localStorage.setItem('spielwerk-gpu-hinweis', '"aus"')
    window.pad = {
      index: 1,
      connected: true,
      axes: [0, 0, 0, 0],
      buttons: Array.from({ length: 17 }, () => ({ pressed: false, value: 0 })),
    }
    Object.defineProperty(navigator, 'getGamepads', { value: () => [null, window.pad] })
  })
  await page.goto('http://localhost:' + (process.env.SPIELWERK_PORT || 5178) + '/#webgl&q=low')
  page.setDefaultTimeout(120000)
  await page.waitForFunction(() => window.__hub?.ready)
  await page.evaluate(() => {
    window.pad.buttons[0].pressed = true
    window.pad.buttons[2].pressed = true
    window.pad.buttons[3].pressed = true
  })
  await page.waitForSelector('#startOv.hidden', { state: 'attached' })
  const result = await page.evaluate(async () => {
    const h = window.__hub,
      game = h.game()
    const original = game.setInput
    const input = new Promise((resolve) => {
      game.setInput = (i) => {
        original.call(game, i)
        if (i.ride?.rt) {
          h.manual = true
          resolve(i)
        }
      }
    })
    for (const button of window.pad.buttons) button.pressed = false
    window.pad.axes[1] = 1
    window.pad.buttons[7].value = 1
    const i = await input
    game.setInput = original
    game.moto.skipStart()
    const b = game.g.bike
    for (let n = 0; n < 100 && b.lift < 0.7; n++) {
      game.setInput(i)
      game.step(1 / 60)
    }
    return [i.throttle, i.ride.weight, b.lift, b.balanceMetres]
  })
  assert.deepEqual(result.slice(0, 2), [1, 1])
  assert.ok(result[2] >= 0.7 && result[3] > 3, JSON.stringify(result))
  assert.deepEqual(errors, [])
} finally {
  await browser.close()
}
