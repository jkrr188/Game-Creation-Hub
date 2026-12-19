// Run with the local hub running via npm start.
import { createRequire } from 'node:module'
import assert from 'node:assert/strict'
const { chromium } = createRequire(import.meta.url)('playwright')
const browser = await chromium.launch({
  executablePath: process.env.CHROMIUM_PATH,
  args: ['--enable-unsafe-swiftshader'],
})
try {
  const page = await browser.newPage()
  const errors = []
  page.on('pageerror', (e) => errors.push(e.message))
  await page.goto('http://localhost:' + (process.env.SPIELWERK_PORT || 5178) + '/#webgl&q=low')
  await page.waitForFunction(() => window.__hub?.ready, null, { timeout: 120000 })
  await page.evaluate(() => (window.__hub.manual = true))
  await page.getByRole('button', { name: 'Jump Lab', exact: true }).click()
  await page.waitForFunction(
    () => document.querySelector('#startOv.hidden') && document.body.innerText.includes('JUMP LAB'),
  )
  await page.evaluate(async () => {
    const hub = window.__hub
    function press(code, frames) {
      const key = (type) => document.body.dispatchEvent(new KeyboardEvent(type, { code, bubbles: true }))
      key('keydown')
      for (let i = 0; i < frames; i++) hub.game().step(1 / 60)
      hub.game().render(1 / 60)
      key('keyup')
    }
    for (let level = 1; level <= 6; level++) {
      for (let attempt = 0; attempt < 20; attempt++) {
        press('KeyT', 520)
        if (document.body.innerText.includes('Sauber gelandet')) break
        press('KeyJ', 8)
      }
      const text = document.body.innerText
      if (!text.includes(level + '/6') || !text.includes('Sauber gelandet')) throw Error('Level ' + level)
      press('KeyN', 2)
    }
    await [...document.querySelectorAll('button')].find((x) => x.textContent === 'Track Builder').onclick()
    for (const code of [
      'Digit2',
      'KeyK',
      'KeyJ',
      'Digit3',
      'KeyJ',
      'Digit4',
      'KeyJ',
      'KeyV',
      'KeyZ',
      'KeyL',
      'Digit1',
      'KeyE',
    ])
      press(code, 4)
    const slot = Object.keys(localStorage).find((k) => k.startsWith('mx-yard'))
    if (!slot || !JSON.parse(localStorage[slot]).length || !document.body.innerText.includes('Zu Fuß'))
      throw Error('Builder')
    await document.querySelector('#playBtn').onclick()
    hub.stepFrames(300)
    if (hub.game().moto.race().phase !== 'race') throw Error('Rennen')
  })
  assert.deepEqual(errors, [])
} finally {
  await browser.close()
}
