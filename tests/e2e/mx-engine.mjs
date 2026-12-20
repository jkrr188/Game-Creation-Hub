import { createRequire } from 'node:module'
import { readFileSync } from 'node:fs'
import assert from 'node:assert/strict'
const { chromium } = createRequire(import.meta.url)('playwright')
const browser = await chromium.launch({ executablePath: process.env.CHROMIUM_PATH, args: ['--no-sandbox'] })
try {
  const p = await browser.newPage()
  const code = readFileSync(new URL('../../src/kit/moto/engine.js', import.meta.url), 'utf8')
  const levels = await p.evaluate(async (code) => {
    const { singleCylinder } = await import(URL.createObjectURL(new Blob([code], { type: 'text/javascript' })))
    const levels = []
    for (const bigBore of [false, true]) {
      const ctx = new OfflineAudioContext(1, 24000, 24000)
      const noise = ctx.createBuffer(1, 24000, 24000)
      const data = noise.getChannelData(0)
      for (let i = 0; i < data.length; i++) data[i] = Math.sin(i * i)
      const bus = ctx.createGain()
      bus.gain.value = 0.09
      bus.connect(ctx.destination)
      const update = singleCylinder(ctx, noise, bus)
      update(bigBore ? 124 : 155, { bigBore, rolling: true, speed: 14, slip: 0.5, wet: 0.7, gas: 0.9 })
      const samples = (await ctx.startRendering()).getChannelData(0)
      levels.push(samples.reduce((peak, s) => Math.max(peak, Math.abs(s)), 0))
    }
    return levels
  }, code)
  assert.ok(levels.every((v) => v > 0.004 && v < 1))
  assert.notEqual(levels[0], levels[1])
  console.log('Offline engine peaks', levels)
} finally {
  await browser.close()
}
