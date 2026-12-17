// Selbsttest: Hub headless laden (WebGL2/SwiftShader), fahren, schießen, Foto machen.
import { createServer } from 'node:http'
import { readFileSync, existsSync } from 'node:fs'
import { join, extname } from 'node:path'
import { createRequire } from 'node:module'
const require = createRequire(import.meta.url)
const { chromium } = require('playwright')
const root = 'dist/hub', types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css' }
const srv = createServer((q, s) => { const f = join(root, decodeURIComponent(q.url.split('?')[0].split('#')[0]).replace(/^\/$/, '/index.html')); if (!existsSync(f)) { s.writeHead(404); return s.end() } s.writeHead(200, { 'content-type': types[extname(f)] || 'application/octet-stream' }); s.end(readFileSync(f)) }).listen(0)
const url = `http://127.0.0.1:${srv.address().port}/index.html`
const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] })
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
async function run(name, opts, hash, fn, spiel = 'schrott-derby') {
  const ctx = await browser.newContext(opts); const page = await ctx.newPage()
  await page.addInitScript(k => { try { localStorage.setItem('spielwerk-spiel', k) } catch { } }, spiel)
  const errors = []; page.on('pageerror', e => errors.push(String(e))); page.on('console', m => { if (m.type() === 'error') errors.push(m.text()) })
  await page.route('https://fonts.googleapis.com/**', r => r.abort())
  await page.goto(url + hash)
  try { await page.waitForFunction(() => window.__hub?.ready || window.__hub?.error, null, { timeout: 60000 }) } catch { }
  const err = await page.evaluate(() => window.__hub?.error)
  check(!err, `${name}: startet ohne Fehler ${err ? err.slice(0, 300) : ''}`)
  if (!err) await fn(page)
  check(errors.filter(e => !/fonts|ERR_FAILED/.test(e)).length === 0, `${name}: keine Seitenfehler ${errors.slice(0, 3).join(' | ').slice(0, 400)}`)
  await ctx.close()
}
await run('Desktop WebGL', { viewport: { width: 1280, height: 720 } }, '#webgl', async page => {
  const b = await page.evaluate(() => window.__hub.backend); check(b === 'webgl2', `Backend ist webgl2 (${b})`)
  const p0 = await page.evaluate(() => window.__hub.state().player.p)
  await page.evaluate(() => window.__hub.stepFrames(180, { throttle: 1 }))
  const p1 = await page.evaluate(() => window.__hub.state().player.p)
  const d = Math.hypot(p1[0] - p0[0], p1[2] - p0[2]); check(d > 5, `Auto fährt (${d.toFixed(1)} m in 3 s)`)
  const e0 = await page.evaluate(() => window.__hub.game().g.enemies().length); check(e0 >= 2, `Gegner da (${e0})`)
  await page.evaluate(() => window.__hub.stepFrames(240, { throttle: 0.6, steer: 0.4, fire: true, alt: true }))
  const st = await page.evaluate(() => ({ s: window.__hub.state(), wave: window.__hub.game().g.wave }))
  check(st.s.player.ammo['weapon/rocket-pod'] < 10, `Raketen verschossen (${st.s.player.ammo['weapon/rocket-pod']} übrig)`)
  for (const s of ['realistic', 'lowpoly', 'toon']) { await page.evaluate(s => window.__hub.game().setStyle(s), s); await page.evaluate(() => window.__hub.stepFrames(2)); await page.screenshot({ path: `dist/shot-${s}.png` }) }
  await page.evaluate(() => window.__hub.game().setCamera('topdown')); await page.evaluate(() => window.__hub.stepFrames(30)); await page.screenshot({ path: 'dist/shot-topdown.png' })
  // Bild ist nicht leer
  const px = await page.evaluate(() => { window.__hub.stepFrames(1); const c = document.createElement('canvas'), s = document.getElementById('c'); c.width = 64; c.height = 36; const g = c.getContext('2d'); g.drawImage(s, 0, 0, 64, 36); const d = g.getImageData(0, 0, 64, 36).data; const set = new Set(); for (let i = 0; i < d.length; i += 4) set.add(d[i] >> 4 << 8 | d[i + 1] >> 4 << 4 | d[i + 2] >> 4); return set.size })
  check(px > 20, `Bild hat Inhalt (${px} Farbtöne)`)
  // Lange Simulation: Spiel läuft stabil durch, Wellen gehen weiter oder Spieler stirbt sauber
  await page.evaluate(() => { const h = window.__hub; for (let i = 0; i < 20; i++) h.stepFrames(120, { throttle: 1, steer: Math.sin(i) * 0.6, fire: true, alt: i % 3 === 0 }) })
  const end = await page.evaluate(() => ({ wave: window.__hub.game().g.wave, over: window.__hub.game().g.over, score: window.__hub.game().g.score, hp: window.__hub.state().player.hp }))
  check(end.score > 0 || end.over, `Bot macht Punkte oder stirbt sauber (${JSON.stringify(end)})`)
})
await run('Handy Touch', { viewport: { width: 390, height: 780 }, hasTouch: true, isMobile: true, deviceScaleFactor: 1 }, '#webgl', async page => {
  check(await page.locator('#touchRoot .touch-zone').count() === 1, 'Touch-Stick vorhanden')
  await page.locator('#playBtn').tap(); await page.waitForTimeout(200)
  check(await page.locator('#startOv').isHidden(), 'Tippen zum Spielen startet')
  await page.evaluate(() => window.__hub.stepFrames(60, { throttle: 1 }))
  await page.screenshot({ path: 'dist/shot-phone.png' })
})
await run('Ohne WebGPU', { viewport: { width: 800, height: 450 } }, '', async page => {
  const b = await page.evaluate(() => window.__hub.backend); check(b === 'webgl2' || b === 'webgpu', `Rückfall klappt (${b})`)
})
await run('Dreckflug MX', { viewport: { width: 1280, height: 720 } }, '#webgl', async page => {
  check(await page.evaluate(() => document.getElementById('gameTitle').textContent) !== 'Schrott-Derby', 'Motocross-Spiel geladen')
  const p0 = await page.evaluate(() => window.__hub.state().player.p)
  await page.evaluate(() => window.__hub.stepFrames(180, { throttle: 1 }))
  const p1 = await page.evaluate(() => window.__hub.state().player.p)
  const d = Math.hypot(p1[0] - p0[0], p1[2] - p0[2]); check(d > 3, `Motorrad fährt (${d.toFixed(1)} m in 3 s)`)
  await page.screenshot({ path: 'dist/shot-moto.png' })
}, 'dreckflug-mx')
await browser.close(); srv.close()
console.log(fail ? `\n${fail} FEHLER` : '\nALLES GRÜN'); process.exit(fail ? 1 : 0)
