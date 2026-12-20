// Selbsttest Motocross-Rennen „MX & Trackbuilding“ (runtime 'moto') im echten Hub (dist/hub), headless (WebGL2/SwiftShader):
// Startgatter mit Countdown + Ampel, Gatter fällt, Gegner fahren und zählen Runden, Platz-Anzeige (x/5) + TV-Rangliste,
// Ziel → automatische TV-Wiederholung (Kinobalken, überspringbar) → Ende-Karte mit Platz, Zeiten, „Wiederholung ansehen“,
// R in der Pause startet die Wiederholung, freie Fahrt mit Gegner 0, Handy-Ansicht. Fotos: dist/shot-mx-*.png.
// Allein: npm run build && node tests/e2e/moto.mjs
import { createServer } from 'node:http'
import { readFileSync, existsSync } from 'node:fs'
import { join, extname } from 'node:path'
import { createRequire } from 'node:module'
const require = createRequire(import.meta.url)
const { chromium } = require('playwright')

const ROOT = 'dist/hub'
const types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.jpg': 'image/jpeg', '.json': 'application/json', '.hdr': 'application/octet-stream' }
const srv = createServer((q, s) => {
  const p = decodeURIComponent(q.url.split('?')[0].split('#')[0]).replace(/^\/$/, '/index.html'), f = join(ROOT, p)
  if (!existsSync(f)) { s.writeHead(404); return s.end() }
  s.writeHead(200, { 'content-type': types[extname(f)] || 'application/octet-stream' }); s.end(readFileSync(f))
}).listen(0)
const url = `http://127.0.0.1:${srv.address().port}/index.html`
const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] })
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }

async function run(name, opts, hash, fn) {
  if (process.env.ONLY && !new RegExp(process.env.ONLY).test(name)) return
  const ctx = await browser.newContext(opts); const page = await ctx.newPage()
  await page.addInitScript(() => { try { localStorage.setItem('spielwerk-spiel', 'dreckflug-mx'); localStorage.setItem('spielwerk-gpu-hinweis', '"aus"') } catch { } })
  const errors = []; page.on('pageerror', e => errors.push(String(e))); page.on('console', m => { if (m.type() === 'error') errors.push(m.text()) })
  await page.route('https://fonts.googleapis.com/**', r => r.abort())
  await page.goto(url + hash)
  try { await page.waitForFunction(() => window.__hub?.ready || window.__hub?.error, null, { timeout: 120000 }) } catch { }
  const err = await page.evaluate(() => window.__hub?.error)
  check(!err, `${name}: startet ohne Fehler ${err ? err.slice(0, 300) : ''}`)
  if (!err) await fn(page)
  const left = errors.filter(e => !/fonts|ERR_FAILED/.test(e))
  check(left.length === 0, `${name}: keine Seitenfehler ${left.slice(0, 3).join(' | ').slice(0, 400)}`)
  await ctx.close()
}
const race = page => page.evaluate(() => window.__hub.game().moto.race())
const restart = async page => { await page.evaluate(() => window.__hub.restart()); await page.waitForFunction(() => window.__hub.game()?.moto, null, { timeout: 30000 }) }

await run('Rennen', { viewport: { width: 1280, height: 720 } }, '#webgl&q=low', async page => {
  await page.evaluate(() => window.__hub.game().setCamera('chase'))
  // Start: Gatter zu, Countdown läuft, Ampel an, Platz-Anzeige da
  const r0 = await race(page)
  check(r0.on && r0.phase === 'start' && r0.total === 5 && r0.laps === 3 && r0.rivals.length === 4, `Start am Gatter: 4 Gegner, 3 Runden (${r0.phase}, ${r0.total})`)
  await page.evaluate(() => window.__hub.stepFrames(130, { throttle: 1 }))
  const cd = await page.evaluate(() => ({ ph: window.__hub.game().moto.race().phase, lights: document.querySelector('.mx-lights')?.classList.contains('on'), big: document.querySelector('.mx-big')?.textContent, x: window.__hub.state().player.p }))
  check(cd.ph === 'start' && cd.lights && /^[123]$/.test(cd.big), `Countdown mit Startampel (${cd.big})`)
  await page.screenshot({ path: 'dist/shot-mx-start.png' })
  // Gatter fällt nach 3·2·1 + kurzer Zufallspause; wer Gas hält, kommt mit Schwung raus
  let ph = cd.ph
  for (let i = 0; i < 10 && ph === 'start'; i++) ph = await page.evaluate(() => { window.__hub.stepFrames(30, { throttle: 1 }); return window.__hub.game().moto.race().phase })
  check(ph === 'race', `Gatter fällt, Rennen läuft (${ph})`)
  const s0 = (await race(page)).rivals.map(r => r.s)
  await page.evaluate(() => { for (let i = 0; i < 6; i++) window.__hub.stepFrames(30, { throttle: 1 }) })
  const r1 = await race(page), moved = r1.rivals.map((r, i) => r.s - s0[i])
  check(moved.every(d => d > 20), `Gegner fahren los (${moved.map(d => d.toFixed(0)).join(', ')} m in 3 s)`)
  const pos = await page.evaluate(() => ({ p: document.querySelector('.mx-pos .p')?.textContent, l: document.querySelector('.mx-pos .l b')?.textContent, rows: document.querySelectorAll('.mx-tower div').length, me: document.querySelector('.mx-tower .me')?.textContent }))
  check(/^[1-5]\/5$/.test(pos.p) && /RUNDE 1\/3/.test(pos.l) && pos.rows === 5 && /DU/.test(pos.me), `Platz-Anzeige ${pos.p} · ${pos.l} · Rangliste ${pos.rows} Zeilen`)
  check(await page.evaluate(() => !/[▮▯]/.test(document.getElementById('hud')?.textContent || '')), 'Gas-Anzeige ohne Kästchen-Zeichen (CSS-Balken)')
  await page.screenshot({ path: 'dist/shot-mx-rennen.png' })
  // R in der Pause: Wiederholung bis hierher, Leertaste überspringt
  await page.click('#c', { position: { x: 600, y: 360 } }).catch(() => { })
  await page.keyboard.press('KeyP'); await page.waitForTimeout(150)
  check(await page.evaluate(() => window.__hub.game().g.paused), 'P = Pause')
  await page.keyboard.press('KeyR'); await page.waitForTimeout(150)
  const rp = await page.evaluate(() => ({ on: window.__hub.game().moto.replay.on, box: document.querySelector('.mx-box')?.classList.contains('on') }))
  check(rp.on && rp.box, 'R in der Pause startet die Wiederholung mit Kinobalken')
  await page.evaluate(() => window.__hub.stepFrames(60))
  const t1 = await page.evaluate(() => { const h = window.__hub, r = h.game().moto.replay, a = r.t; h.stepFrames(30); return [a, r.t, r.shot] })
  check(t1[1] > t1[0] && t1[2], `Wiederholung läuft mit TV-Kamera (${t1[2]}, t ${t1[0].toFixed(1)} → ${t1[1].toFixed(1)})`)
  await page.screenshot({ path: 'dist/shot-mx-wiederholung.png' })
  await page.keyboard.press('Space'); await page.waitForTimeout(150)
  await page.evaluate(() => window.__hub.stepFrames(2))
  check(!(await page.evaluate(() => window.__hub.game().moto.replay.on)), 'Leertaste beendet die Wiederholung')
  await page.keyboard.press('KeyP'); await page.waitForTimeout(150)
  check(!(await page.evaluate(() => window.__hub.game().g.paused)), 'P = weiter')
})

await run('Ziel + Wiederholung', { viewport: { width: 1280, height: 720 } }, '#webgl&q=low', async page => {
  // Eine Runde gegen zwei Gegner, Autopilot fährt: Gegner kommen ins Ziel, Platz + Zeiten, Wiederholung, Nochmal
  await page.evaluate(() => { Object.assign(window.__hub.gameDef().race, { laps: 1, opponents: 2 }); const on = window.__hub.gameDef().on; on.finish = () => ({ title: 'Test-Titel' }) })
  await restart(page)
  await page.evaluate(() => { const g = window.__hub.game(); g.setCamera('chase'); g.moto.skipStart(); g.moto.autopilot(true) })
  let r = await race(page)
  check(r.total === 3 && r.laps === 1, `Spec race: 2 Gegner, 1 Runde (${r.total}, ${r.laps})`)
  for (let i = 0; i < 60 && r.phase === 'race' && !r.rivals.every(x => x.finish != null); i++) r = await page.evaluate(() => { window.__hub.stepFrames(300, {}); return window.__hub.game().moto.race() })
  check(r.rivals.some(x => x.laps >= 1 || x.finish != null), `Gegner fahren eine ganze Runde (${r.rivals.map(x => x.finish != null ? 'Ziel ' + x.finish.toFixed(0) + ' s' : (x.s | 0) + ' m').join(', ')})`)
  if (r.phase === 'race') await page.evaluate(() => window.__hub.game().moto.finishNow())
  await page.evaluate(() => window.__hub.stepFrames(10, {}))
  r = await race(page)
  check(r.phase === 'ziel' && r.results?.length === 3 && r.place >= 1, `Ziel: Platz ${r.place}/${r.total}, Ergebnis mit Zeiten (${r.results?.map(x => x.time).join(' · ')})`)
  // Nach kurzer Jubelpause startet die TV-Wiederholung von selbst
  let on = false
  for (let i = 0; i < 12 && !on; i++) on = await page.evaluate(() => { window.__hub.stepFrames(30); return window.__hub.game().moto.replay.on })
  check(on, 'Nach dem Ziel startet die Wiederholung von selbst')
  const rng = await page.evaluate(() => window.__hub.game().moto.replay.range)
  check(rng[1] - rng[0] >= 8, `Wiederholung zeigt die letzte Runde (${(rng[1] - rng[0]).toFixed(1)} s)`)
  // bis zum Ende laufen lassen → Ende-Karte
  await page.evaluate(() => { const r = window.__hub.game().moto.replay; r.seek(r.range[1] - 0.3) })
  for (let i = 0; i < 10 && on; i++) on = await page.evaluate(() => { window.__hub.stepFrames(15); return window.__hub.game().moto.replay.on })
  check(!on, 'Wiederholung endet am Schluss')
  await page.waitForTimeout(300)
  const end = await page.evaluate(() => ({ vis: !document.getElementById('overOv').classList.contains('hidden'), rows: document.querySelectorAll('#overTxt.mx-end tr').length, me: document.querySelector('#overTxt tr.me')?.textContent, btn: !!document.querySelector('#overTxt .mx-endbtn'), again: document.getElementById('againBtn')?.textContent }))
  check(await page.evaluate(() => document.getElementById('overHead')?.textContent) === 'Test-Titel', 'finish-Hook: { title } erscheint auf der Ende-Karte')
  check(end.vis && end.rows === 3 && /Du/.test(end.me) && end.btn && /Nochmal/.test(end.again), `Ende-Karte: Platz, 3 Zeilen, Wiederholung + Nochmal (${end.me})`)
  await page.screenshot({ path: 'dist/shot-mx-ziel.png' })
  await page.click('#overTxt .mx-endbtn')
  check(await page.evaluate(() => window.__hub.game().moto.replay.on), 'Knopf „Wiederholung ansehen“ startet sie erneut')
  await page.evaluate(() => window.__hub.stepFrames(40))
  await page.click('#c', { position: { x: 600, y: 360 }, force: true }).catch(() => { })
  await page.evaluate(() => window.__hub.stepFrames(2))
  // Der Klick wird in der Hauptschleife gelesen: unter Last kann das ein paar Bilder dauern
  await page.waitForFunction(() => !window.__hub.game().moto.replay.on, null, { timeout: 8000 }).catch(() => { })
  check(!(await page.evaluate(() => window.__hub.game().moto.replay.on)), 'Tippen/Klick überspringt die Wiederholung')
  await page.click('#againBtn')
  await page.waitForFunction(() => window.__hub.game()?.moto?.race().phase === 'start', null, { timeout: 30000 }).catch(() => { })
  check((await race(page)).phase === 'start', 'Nochmal: neues Rennen am Startgatter')
})

await run('Freie Fahrt', { viewport: { width: 1280, height: 720 } }, '#webgl&q=low', async page => {
  await page.evaluate(() => { Object.assign(window.__hub.gameDef().race, { opponents: 0 }) })
  await restart(page)
  const r = await race(page)
  check(!r.on && r.phase === 'frei' && r.rivals.length === 0, `Gegner 0 = freie Fahrt (${r.phase})`)
  const p0 = await page.evaluate(() => window.__hub.state().player.p)
  await page.evaluate(() => window.__hub.stepFrames(180, { throttle: 1 }))
  const p1 = await page.evaluate(() => window.__hub.state().player.p)
  check(Math.hypot(p1[0] - p0[0], p1[2] - p0[2]) > 3, 'Freie Fahrt: losfahren ohne Gatter')
  // R (zurück auf die Strecke) versetzt das Motorrad: der Rundenzähler geht genau um die versetzte Strecke mit
  const tp = await page.evaluate(() => {
    const h = window.__hub, b = h.game().player(), a = { prog: b.prog, s: h.state().s }
    h.stepFrames(1, { flip: true }); h.stepFrames(1, {}); const c = { prog: b.prog, s: h.state().s }
    return { dp: c.prog - a.prog, ds: c.s - a.s }
  })
  check(Math.abs(tp.dp - tp.ds) < 3, `Versetzen zählt keine Meter doppelt (Zähler ${tp.dp.toFixed(1)} m, Strecke ${tp.ds.toFixed(1)} m)`)
  check(await page.evaluate(() => getComputedStyle(document.querySelector(".mx-pos")).display === "none"), 'Keine Platz-Anzeige ohne Rennen')
})

await run('Handy', { viewport: { width: 844, height: 390 }, isMobile: true, hasTouch: true, deviceScaleFactor: 2 }, '#webgl&q=low', async page => {
  await page.evaluate(() => window.__hub.game().moto.skipStart())
  await page.evaluate(() => window.__hub.stepFrames(90, { throttle: 1 }))
  const v = await page.evaluate(() => ({ pos: document.querySelector('.mx-pos')?.getBoundingClientRect().width > 0, ph: window.__hub.game().moto.race().phase }))
  check(v.pos && v.ph === 'race', 'Handy: Rennen läuft, Platz-Anzeige sichtbar')
  await page.screenshot({ path: 'dist/shot-mx-handy.png' })
})

await browser.close(); srv.close()
console.log(fail ? `\n${fail} FEHLER (Motocross)` : '\nMOTOCROSS GRÜN'); process.exit(fail ? 1 : 0)
