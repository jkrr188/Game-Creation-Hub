// Selbsttest: Hub headless laden (WebGL2/SwiftShader), fahren, schießen, Foto machen.
import { createServer } from 'node:http'
import { readFileSync, existsSync, mkdirSync, writeFileSync, rmSync } from 'node:fs'
import { makeGlb } from '../fixtures/asset-server.mjs'
import { join, extname } from 'node:path'
import { createRequire } from 'node:module'
const require = createRequire(import.meta.url)
const { chromium } = require('playwright')
const root = 'dist/hub', types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.glb': 'model/gltf-binary' }
// Test-Modell für loadModel (wird am Ende wieder gelöscht)
const TEST_GLB = 'dist/hub/games/dreckflug-mx/assets/__test__'
mkdirSync(TEST_GLB, { recursive: true }); writeFileSync(TEST_GLB + '/model.glb', makeGlb())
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
  // Werte-Regler: Motor-Leistung ändert das Fahrverhalten des Spielers, Gegner bleiben gleich
  check(await page.locator('#pv-werte .trow').count() >= 8, 'Schrott-Derby: Werte-Regler da')
  await page.fill('.trow[data-key="player.car.engine"] input.num', '400'); await page.press('.trow[data-key="player.car.engine"] input.num', 'Enter')
  const eng = await page.evaluate(() => ({ p: window.__hub.game().player().car.handling.engine, e: window.__hub.game().g.enemies().map(x => x.car.handling.engine) }))
  check(eng.p === 4000 && eng.e.every(x => x !== 4000), `Motor-Regler wirkt nur auf Spieler (${JSON.stringify(eng)})`)
  await page.click('.trow[data-key="weaponStats.weapon/roof-mg.dmg"] .num'); await page.keyboard.press('Control+A'); await page.keyboard.type('20'); await page.keyboard.press('Enter')
  check(await page.evaluate(() => window.__hub.spec().weaponStats['weapon/roof-mg'].dmg) === 20, 'MG-Schaden-Regler setzt Wert')
  check(/2 Werte geändert/.test(await page.textContent('#tuneCount')), 'Fußzeile zählt Änderungen')
  await page.click('#tuneReset')
  check(await page.evaluate(() => window.__hub.game().player().car.handling.engine) === 2600, 'Alle zurücksetzen stellt Standard wieder her')
  // Ansicht: Spieltempo, Pause, Neustart
  await page.click('#tab-ansicht'); check(await page.locator('#styles [role=radio][aria-checked=true]').count() === 1, 'Ansicht: Art-Style-Schalter')
  await page.click('#pauseBtn'); check(await page.evaluate(() => window.__hub.game().g.paused) === true, 'Pause-Knopf pausiert')
  await page.click('#pauseBtn'); await page.click('#restartBtn'); await page.waitForTimeout(300)
  check(await page.evaluate(() => window.__hub.game().g.score === 0 && !window.__hub.game().g.paused), 'Neustart-Knopf startet neu')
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
  // Modelle: Ohne lokalen Dienst keine Suche; loadModel lädt GLB aus dem Spiel-Ordner und skaliert es
  await page.click('#tab-assets')
  check(await page.isVisible('#findOff') && await page.isHidden('#findForm'), 'Vorschau ohne Dienst: „Nur im lokalen Spielwerk verfügbar“')
  const dims = await page.evaluate(() => window.__hub.loadModel('assets/__test__/model.glb', { size: 2.1 }).then(g => g.userData.model.dims))
  check(Math.abs(Math.max(...dims) - 2.1) < 0.01 && Math.abs(dims[1] - 0.84) < 0.01, `loadModel skaliert auf 2,1 m (${dims.map(d => d.toFixed(2))})`)
  const bad = await page.evaluate(() => window.__hub.loadModel('https://evil.example/x.glb').then(() => 'geladen', e => e.message))
  check(/keine fremden Adressen/.test(bad), 'loadModel lehnt fremde Adressen ab')
  // Motorrad-Modell aus dem Spec: bike.model ersetzt den eingebauten Rahmen
  await page.evaluate(() => { window.__hub.spec().bike.model = { url: 'assets/__test__/model.glb', size: 2.1 } })
  await page.click('#restartBtn'); await page.waitForFunction(() => window.__hub.game()?.bikeModel?.(), null, { timeout: 15000 }).catch(() => { })
  const bm = await page.evaluate(() => window.__hub.game().bikeModel())
  check(bm && /games\/dreckflug-mx\/assets\/__test__\/model\.glb$/.test(bm.url), `bike.model wird geladen (${bm?.url})`)
  await page.evaluate(() => window.__hub.stepFrames(60, { throttle: 1 }))
  await page.screenshot({ path: 'dist/shot-moto-model.png' })
  await page.evaluate(() => { delete window.__hub.spec().bike.model }); await page.click('#restartBtn'); await page.waitForTimeout(300)
  check(!(await page.evaluate(() => window.__hub.game().bikeModel())), 'Ohne model wieder eingebautes Motorrad')
  await page.click('#tab-werte')
  const p0 = await page.evaluate(() => window.__hub.state().player.p)
  await page.evaluate(() => window.__hub.stepFrames(180, { throttle: 1 }))
  const p1 = await page.evaluate(() => window.__hub.state().player.p)
  const d = Math.hypot(p1[0] - p0[0], p1[2] - p0[2]); check(d > 3, `Motorrad fährt (${d.toFixed(1)} m in 3 s)`)
  await page.screenshot({ path: 'dist/shot-moto.png' })
  // Werte-Regler: Spitze per Eingabe auf 108 km/h → bike.topSpeed = 30 m/s, gespeichert, an Claude übergebbar
  check(await page.locator('#pv-werte .trow input[type=range]').count() >= 8, 'Motocross: Werte-Regler mit Schiebern')
  await page.fill('.trow[data-key="bike.topSpeed"] input.num', '108'); await page.press('.trow[data-key="bike.topSpeed"] input.num', 'Enter')
  check(await page.evaluate(() => window.__hub.spec().bike.topSpeed) === 30, 'Spitze-Regler setzt bike.topSpeed')
  check(await page.evaluate(() => JSON.parse(localStorage.getItem('spielwerk-tune:dreckflug-mx'))['bike.topSpeed'].v) === 30, 'Regler-Wert gespeichert')
  const draft = page.evaluate(() => new Promise(r => addEventListener('spielwerk:draft', e => r(e.detail), { once: true })))
  await page.click('#tuneClaude')
  check(/bike\.topSpeed \d+ → 30/.test(await draft), 'An Claude geben schreibt Auftrag')
  // Schneller fahren mit mehr Leistung + Spitze
  const fast = await page.evaluate(() => { const h = window.__hub, b = h.game().player(); h.stepFrames(200, { throttle: 1 }); return b.speed })
  check(fast > 0, `Motorrad fährt mit neuen Werten (${fast.toFixed(1)} m/s)`)
}, 'dreckflug-mx')
await browser.close(); srv.close(); rmSync('dist/hub/games/dreckflug-mx/assets/__test__', { recursive: true, force: true })
console.log(fail ? `\n${fail} FEHLER` : '\nALLES GRÜN'); process.exit(fail ? 1 : 0)
