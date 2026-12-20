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
    await [...document.querySelectorAll('#startOv button')].find((x) => x.textContent === 'Track Builder').onclick()
    const info = () => document.querySelector('.mx-controls').textContent
    press('Digit2', 1)
    if (!info().includes('Einfach') || !document.querySelector('#keymap').textContent.includes('Wheelie')) throw Error(info()+' --- '+document.querySelector('#keymap').textContent.slice(0,200))
    press('ShiftLeft', 48)
    press('KeyV', 1)
    const saved = () => JSON.parse(localStorage.getItem(Object.keys(localStorage).find(k=>k.startsWith('mx-yard'))))
    const raised = saved()
    if (raised.length < 50 || raised.some(([,h])=>!Number.isFinite(h))) throw Error('Invalid ramp')
    press('KeyZ', 1)
    press('KeyV', 1)
    if (!saved().some(([i,h])=>raised.some(([j,y])=>i===j && y>h+.7))) throw Error('Undo did not restore slope')
    press('KeyG', 1)
    if (!info().includes('Landung')) throw Error('Missing landing')
    press('KeyG', 1)
    if (!info().includes('Glätten')) throw Error('Missing smoothing')
    press('F2', 1)
    if (!info().includes('Profi')) throw Error('Missing manual controls')
    press('KeyK', 90)
    if (info().includes(' 0.0 / 12')) throw Error('Empty bucket after digging')
    press('ShiftLeft', 70)
    press('KeyU', 22)
    press('KeyJ', 95)
    if (!info().includes('0.0 / 12')) throw Error('Bucket did not empty')
    const before = hub.camera().position.clone()
    press('KeyC', 1)
    if (hub.camera().position.distanceTo(before) < 2) throw Error('Overhead view')
    press('Home', 1)
    press('Digit4', 1)
    press('ShiftLeft', 110)
    if (!info().includes('100%')) throw Error('Bed failed to lift')
    press('ControlLeft', 110)
    if (!info().includes('Mulde 0%')) throw Error('Bed failed to lower')
    press('Digit3', 1)
    press('KeyX', 20)
    if (!info().includes('Schild -')) throw Error('Blade did not lower')
    press('ShiftLeft', 20)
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
    for (const id of ['prairie', 'switch', 'ridge']) {
      const picker = document.querySelector('[aria-label="Track Builder Strecke"]')
      picker.value = id
      await [...document.querySelectorAll('#startOv button')].find((x) => x.textContent === 'Track Builder').onclick()
      const game = hub.game(),
        bike = game.g.bike
      press('Digit3', 1)
      for (const f of hub
        .spec()
        .track.segments.filter((s) => s[0] === 'S')
        .flatMap((s) => s[2])
        .filter((f) => f.type !== 'start')) {
        press('KeyN', 1)
        if (f.type !== 'double') continue
        for (const raised of [false, true]) {
          if (raised) press('KeyJ', 50)
          press('KeyT', 1)
          let air = 0,
            land = false
          for (let t = 0; t < 430; t++) {
            game.setInput({ throttle: 1, steer: 0 })
            game.step(1 / 60)
            if (bike.crash) break
            if (!bike.ground) air++
            else if (air > 10) {
              land = true
              break
            }
          }
          if (!land) throw Error(id + ' / ' + f.name + ' raised=' + raised)
          press('KeyY', 1)
        }
      }
    }
    await document.querySelector('#playBtn').onclick()
    hub.stepFrames(300)
    if (hub.game().moto.race().phase !== 'race') throw Error('Rennen')
  })
  assert.deepEqual(errors, [])
} finally {
  await browser.close()
}
