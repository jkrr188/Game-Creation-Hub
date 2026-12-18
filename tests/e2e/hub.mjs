// Selbsttest: Hub headless laden (WebGL2/SwiftShader), fahren, schießen, Foto machen.
import { createServer } from 'node:http'
import { readFileSync, existsSync, mkdirSync, writeFileSync, rmSync } from 'node:fs'
import { makeGlb, makeWorldGlb, makeHdr } from '../fixtures/asset-server.mjs'
import { join, extname } from 'node:path'
import { createRequire } from 'node:module'
const require = createRequire(import.meta.url)
const { chromium } = require('playwright')
const root = 'dist/hub', types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.glb': 'model/gltf-binary', '.jpg': 'image/jpeg', '.json': 'application/json', '.hdr': 'application/octet-stream' }
// Test-Modell für loadModel (wird am Ende wieder gelöscht)
const TEST_GLB = 'dist/hub/games/dreckflug-mx/assets/__test__'
mkdirSync(TEST_GLB, { recursive: true }); writeFileSync(TEST_GLB + '/model.glb', makeGlb())
// Test-Welt (Strecke zum Drauffahren), Himmel (HDR) und Boden (JPEGs, unten im Browser gemalt) für beide Spiele
const TEST_DIRS = []
for (const g of ['schrott-derby', 'dreckflug-mx']) {
  const a = `dist/hub/games/${g}/assets`
  for (const d of ['__welt__', '__himmel__', '__boden__']) { mkdirSync(`${a}/${d}`, { recursive: true }); TEST_DIRS.push(`${a}/${d}`) }
  writeFileSync(`${a}/__welt__/model.glb`, makeWorldGlb()); writeFileSync(`${a}/__himmel__/sky.hdr`, makeHdr(256, 128))
}
const srv = createServer((q, s) => { const f = join(root, decodeURIComponent(q.url.split('?')[0].split('#')[0]).replace(/^\/$/, '/index.html')); if (!existsSync(f)) { s.writeHead(404); return s.end() } s.writeHead(200, { 'content-type': types[extname(f)] || 'application/octet-stream' }); s.end(readFileSync(f)) }).listen(0)
const url = `http://127.0.0.1:${srv.address().port}/index.html`
const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] })
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
{
  // Boden-Bilder wie von Poly Haven/ambientCG: Asphalt mit Flecken und Linien, flache Normal-Map, Rauheit
  const pg = await browser.newPage()
  const jpgs = await pg.evaluate(() => {
    const make = (draw, n = 256) => { const c = document.createElement('canvas'); c.width = c.height = n; draw(c.getContext('2d'), n); return c.toDataURL('image/jpeg', 0.85).split(',')[1] }
    let s = 7; const r = () => (s = (s * 16807) % 2147483647) / 2147483647
    return {
      color: make((g, n) => {
        g.fillStyle = '#4b4d4f'; g.fillRect(0, 0, n, n)
        for (let i = 0; i < 9000; i++) { const v = 50 + r() * 70 | 0; g.fillStyle = `rgba(${v},${v},${v + 3},.6)`; g.fillRect(r() * n, r() * n, 1 + r() * 2, 1 + r() * 2) }
        for (let i = 0; i < 14; i++) { g.fillStyle = `rgba(20,20,22,${0.1 + r() * 0.15})`; g.beginPath(); g.ellipse(r() * n, r() * n, 8 + r() * 30, 5 + r() * 18, r() * 3, 0, 7); g.fill() }
        g.strokeStyle = 'rgba(235,235,225,.85)'; g.lineWidth = 6; g.setLineDash([40, 24]); g.beginPath(); g.moveTo(n / 2, 0); g.lineTo(n / 2, n); g.stroke()
      }),
      normal: make((g, n) => { g.fillStyle = 'rgb(128,128,255)'; g.fillRect(0, 0, n, n) }, 64),
      rough: make((g, n) => { g.fillStyle = 'rgb(210,210,210)'; g.fillRect(0, 0, n, n) }, 64),
    }
  })
  for (const g of ['schrott-derby', 'dreckflug-mx']) {
    const d = `dist/hub/games/${g}/assets/__boden__`
    for (const [k, b64] of Object.entries(jpgs)) writeFileSync(`${d}/${k}.jpg`, Buffer.from(b64, 'base64'))
    writeFileSync(`${d}/herkunft.json`, JSON.stringify({ name: 'Test-Asphalt', kind: 'ground', maps: ['color', 'normal', 'rough'] }))
  }
  await pg.close()
}
async function run(name, opts, hash, fn, spiel = 'schrott-derby', allowErr = null) {
  if (process.env.ONLY && !new RegExp(process.env.ONLY).test(name)) return // z. B. ONLY=Kino node tests/e2e/hub.mjs
  const ctx = await browser.newContext(opts); const page = await ctx.newPage()
  // GPU-Hinweis (SwiftShader = Software) nur im eigenen Test zeigen, sonst verdeckt er die Fotos
  await page.addInitScript(([k, gb]) => { try { localStorage.setItem('spielwerk-spiel', k); if (!gb) localStorage.setItem('spielwerk-gpu-hinweis', '"aus"') } catch { } }, [spiel, /GPU-Hinweis/.test(name)])
  const errors = []; page.on('pageerror', e => errors.push(String(e))); page.on('console', m => { if (m.type() === 'error') errors.push(m.text()) })
  await page.route('https://fonts.googleapis.com/**', r => r.abort())
  await page.goto(url + hash)
  try { await page.waitForFunction(() => window.__hub?.ready || window.__hub?.error, null, { timeout: 60000 }) } catch { }
  const err = await page.evaluate(() => window.__hub?.error)
  check(!err, `${name}: startet ohne Fehler ${err ? err.slice(0, 300) : ''}`)
  if (!err) await fn(page)
  const left = errors.filter(e => !/fonts|ERR_FAILED/.test(e) && !(allowErr && allowErr.test(e)))
  check(left.length === 0, `${name}: keine Seitenfehler ${left.slice(0, 3).join(' | ').slice(0, 400)}`)
  await ctx.close()
}
await run('Desktop WebGL', { viewport: { width: 1280, height: 720 } }, '#webgl', async page => {
  const b = await page.evaluate(() => window.__hub.backend); check(b === 'webgl2', `Backend ist webgl2 (${b})`)
  const gr = await page.evaluate(() => window.__hub.game().world().ground); check(/library\/stadt\/asphalt_alt\/$/.test(gr || ''), `Derby: Arena-Boden aus der Bibliothek (${gr})`)
  await page.evaluate(() => window.__hub.live.apply('ground', 'lib:beton_roh'))
  const gr2 = await page.evaluate(() => window.__hub.game().world().ground); check(/beton_roh/.test(gr2 || ''), `Derby: lib:beton_roh live angewendet (${gr2})`)
  await page.evaluate(() => window.__hub.live.revert('ground', 'ground'))
  const p0 = await page.evaluate(() => window.__hub.state().player.p)
  await page.evaluate(() => window.__hub.stepFrames(180, { throttle: 1 }))
  const p1 = await page.evaluate(() => window.__hub.state().player.p)
  const d = Math.hypot(p1[0] - p0[0], p1[2] - p0[2]); check(d > 5, `Auto fährt (${d.toFixed(1)} m in 3 s)`)
  const e0 = await page.evaluate(() => window.__hub.game().g.enemies().length); check(e0 >= 2, `Gegner da (${e0})`)
  await page.evaluate(() => window.__hub.stepFrames(240, { throttle: 0.6, steer: 0.4, fire: true, alt: true }))
  const st = await page.evaluate(() => ({ s: window.__hub.state(), wave: window.__hub.game().g.wave }))
  check(st.s.player.ammo['weapon/rocket-pod'] < 10, `Raketen verschossen (${st.s.player.ammo['weapon/rocket-pod']} übrig)`)
  // Hooks: g.add setzt eigene Teile in die Welt (Tor mit festen Pfosten), Material folgt dem Stil
  await page.evaluate(() => { const g = window.__hub.game().g; window.__gate = g.add(g.build.gate(12, 4.5), { x: 30, z: 30, yaw: 0, solid: true }); window.__hub.stepFrames(1) })
  const gate = await page.evaluate(() => {
    const G = window.__hub.game(), g = G.g, o = window.__gate, b = o.userData.banner
    const post = G.world().surface(36, 30), mid = G.world().surface(30, 30)
    G.setStyle('realistic'); const m0 = b.material.type; G.setStyle('toon'); const m1 = b.material.type; G.setStyle('realistic')
    const r = { inScene: o.parent === g.scene, post: post?.y, mid: mid?.y, m0, m1 }; g.remove(o); return r
  })
  check(gate.inScene && gate.post > 4 && gate.mid > 4 && gate.m0 !== 'MeshBasicMaterial' && gate.m1 !== gate.m0, `g.add: Tor steht, Pfosten fest, Stilwechsel färbt mit (${JSON.stringify(gate)})`)
  const fixed = await page.evaluate(() => { const G = window.__hub.game(), g = G.g, o = g.add(g.build.ramp(4, 4, 1), { x: -30, z: 30, solid: true }); window.__hub.stepFrames(1); const y0 = G.world().surface(-30, 30)?.y; g.remove(o); window.__hub.stepFrames(1); return { gone: !o.parent, y0, y: G.world().surface(-30, 30)?.y } })
  check(fixed.gone && fixed.y0 > 0.3 && fixed.y < 0.2, `g.remove nimmt Teil + Kollision raus (${JSON.stringify(fixed)})`)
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
  // Bibliothek (eingebaut, geht ohne Dienst): Raster, lib:-Kürzel aus dem Spec, Klick → live als Streckenbelag
  check(await page.locator('#libGrid .lcard img').count() >= 10, `Bibliothek: Raster mit Vorschaubildern (${await page.locator('#libGrid .lcard').count()})`)
  const w0 = await page.evaluate(() => window.__hub.game().world())
  check(/library\/gelaende\/gras_wild\/$/.test(w0.ground) && /schlamm_reifenspuren/.test(w0.track) && w0.ribbon, `lib:-Kürzel im Spec aufgelöst (${w0.ground} · ${w0.track})`)
  await page.click('#libGrid .lcard[data-id="schlamm_nass"]'); await page.click('#libPanel button:has-text("Als Streckenbelag")')
  await page.waitForFunction(() => /schlamm_nass/.test(window.__hub.game().world().track || ''), null, { timeout: 15000 }).catch(() => { })
  check(/schlamm_nass/.test((await page.evaluate(() => window.__hub.game().world())).track || '') && await page.isVisible('#libPanel button:has-text("Behalten")'), 'Bibliothek: „Als Streckenbelag“ wirkt live, „Behalten“ erscheint')
  await page.click('#libPanel button:has-text("Zurücknehmen")'); await page.waitForTimeout(300)
  check(/schlamm_reifenspuren/.test((await page.evaluate(() => window.__hub.game().world())).track || ''), 'Bibliothek: Zurücknehmen stellt Spec-Belag wieder her')
  const badLib = await page.evaluate(() => window.__hub.live.apply('ground', 'lib:gibtsnicht').then(() => 'ok', e => e.message))
  check(/Unbekanntes Material/.test(badLib), `Unbekanntes lib:-Material meldet Fehler (${badLib})`)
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
  await page.evaluate(() => window.__hub.game().moto.skipStart()) // Rennen: Startgatter überspringen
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
// ---------- Strecken & Orte, Böden, Himmel ----------
await run('Derby auf Modell-Welt', { viewport: { width: 1280, height: 720 }, deviceScaleFactor: 2 }, '#webgl', async page => {
  // Welt-Modell aus dem Spec: Platte 100 × 100 m, 5 m hoch gelegt – fährt das Auto auf dem Trimesh statt auf dem Standard-Boden?
  await page.evaluate(() => { const w = window.__hub.gameDef().world; w.model = { url: 'assets/__welt__/model.glb', size: 100, y: 5 }; w.sky = { hdri: 'assets/__himmel__/sky.hdr' } })
  await page.evaluate(() => window.__hub.restart())
  const w0 = await page.evaluate(() => { const w = window.__hub.game().world(); return { onModel: w.onModel, spawn: w.spawn, bounds: w.bounds, sky: w.sky } })
  check(w0.onModel && Math.abs(w0.spawn.y - 6.3) < 0.2 && Math.abs(w0.bounds.maxX - 50) < 0.5, `world.model geladen, Start auf der Oberfläche (${JSON.stringify(w0.spawn)})`)
  check(w0.sky, 'world.sky (HDRI) geladen')
  await page.evaluate(() => window.__hub.stepFrames(90))
  const p0 = await page.evaluate(() => window.__hub.state().player.p)
  check(p0[1] > 5.2 && p0[1] < 6.5, `Auto steht auf der Modell-Platte (y ${p0[1].toFixed(2)}, Platte bei 5)`)
  const ys = await page.evaluate(() => { const h = window.__hub, out = []; for (let i = 0; i < 6; i++) { h.stepFrames(30, { throttle: 1 }); out.push(h.state().player.p[1]) } return out })
  const p1 = await page.evaluate(() => window.__hub.state().player.p)
  const d = Math.hypot(p1[0] - p0[0], p1[2] - p0[2])
  check(d > 5 && Math.min(...ys) > 5.1, `Auto fährt auf dem Trimesh (${d.toFixed(1)} m, tiefstes y ${Math.min(...ys).toFixed(2)})`)
  const en = await page.evaluate(() => window.__hub.game().g.enemies().map(e => e.body.translation().y))
  check(en.length >= 2 && en.every(y => y > 5), `Gegner stehen auf der Modell-Oberfläche (${en.map(y => y.toFixed(1)).join(', ')})`)
  check(await page.evaluate(() => window.__hub.game().world().surface(25, 25)?.y > 6.9), 'Block auf der Platte ist fest (Strahl trifft 2 m höher)')
  for (const st of ['realistic', 'toon']) {
    await page.evaluate(s => window.__hub.game().setStyle(s), st); await page.evaluate(() => window.__hub.stepFrames(2))
    await page.screenshot({ path: `dist/shot-world-derby-${st}.png` })
  }
  // Boden + Himmel live (wie „Sofort anwenden“) auf der eingebauten Arena
  await page.evaluate(() => { const w = window.__hub.gameDef().world; delete w.model; delete w.sky })
  await page.evaluate(() => window.__hub.restart())
  check(!(await page.evaluate(() => window.__hub.game().world().onModel)), 'Ohne world.model wieder die eingebaute Arena')
  await page.evaluate(() => window.__hub.live.apply('ground', 'assets/__boden__/'))
  await page.evaluate(() => window.__hub.live.apply('sky', 'assets/__himmel__/sky.hdr'))
  const gw = await page.evaluate(() => { const w = window.__hub.game().world(); return { ground: w.ground, sky: w.sky } })
  check(/__boden__\/$/.test(gw.ground || '') && gw.sky, `Boden + Himmel live angewendet (${JSON.stringify(gw)})`)
  await page.evaluate(() => window.__hub.game().setStyle('realistic')); await page.evaluate(() => window.__hub.stepFrames(30, { throttle: 0.5 }))
  await page.screenshot({ path: 'dist/shot-world-ground.png' })
  await page.evaluate(() => window.__hub.restart())
  check(await page.evaluate(() => { const w = window.__hub.game().world(); return !!w.ground && w.sky }), 'Live-Boden/Himmel überstehen Neustart')
  await page.evaluate(() => window.__hub.live.revert('ground')); await page.evaluate(() => window.__hub.live.revert('sky'))
  check(await page.evaluate(() => { const w = window.__hub.game().world(); return /library\/stadt\/asphalt_alt\/$/.test(w.ground || '') && !w.sky }), 'Zurücknehmen: wieder Spec-Boden (Bibliothek) und Standard-Himmel')
  await page.evaluate(() => window.__hub.stepFrames(5))
})
await run('Welt-Datei fehlt', { viewport: { width: 800, height: 450 } }, '#webgl', async page => {
  const errs = []; page.on('console', m => { if (m.type() === 'error') errs.push(m.text()) })
  await page.evaluate(() => { const w = window.__hub.gameDef().world; w.sky = { hdri: 'assets/__fehlt__/sky.hdr' }; w.model = { url: 'assets/__fehlt__/model.glb' } })
  const errCard = page.evaluate(() => new Promise(r => addEventListener('error', e => r(e.message), { once: true })))
  await page.evaluate(() => { window.__toasts = []; new MutationObserver(() => window.__toasts.push(document.getElementById('toast').textContent)).observe(document.getElementById('toast'), { childList: true, characterData: true, subtree: true }) })
  await page.evaluate(() => window.__hub.restart())
  const w = await page.evaluate(() => window.__hub.game().world()), toasts = await page.evaluate(() => window.__toasts.join(' | '))
  check(!w.onModel && !w.sky && /Strecke fehlt|Himmel fehlt/.test(toasts), `Fehlende Dateien: Standard bleibt, Meldung (${toasts})`)
  check(/__fehlt__/.test(await errCard), 'Fehler geht an die Fehlerkarte (Claude reparieren lassen)')
  await page.evaluate(() => window.__hub.stepFrames(60, { throttle: 1 }))
  await page.evaluate(() => { const w = window.__hub.gameDef().world; delete w.sky; delete w.model })
}, 'schrott-derby', /404|__fehlt__|nicht gefunden|fehlt/i)
await run('Motocross Boden + Himmel + Deko', { viewport: { width: 1280, height: 720 }, deviceScaleFactor: 2 }, '#webgl', async page => {
  await page.evaluate(() => {
    const g = window.__hub.gameDef()
    g.world = { ground: { texture: 'assets/__boden__/', tile: 6 }, sky: { hdri: 'assets/__himmel__/sky.hdr', intensity: 1.2 }, scenery: [{ url: 'assets/__welt__/model.glb', size: 30, along: 40, side: 30 }] }
    g.track.surface = { texture: 'assets/__boden__/', tile: 3 }
  })
  await page.evaluate(() => window.__hub.restart())
  const w = await page.evaluate(() => window.__hub.game().world())
  check(/__boden__/.test(w.ground) && /__boden__/.test(w.track) && w.sky && w.ribbon && w.scenery.length === 1, `Moto: Gelände, Fahrbahn, Himmel, Deko (${JSON.stringify(w)})`)
  await page.evaluate(() => window.__hub.game().moto.skipStart())
  const p0 = await page.evaluate(() => window.__hub.state().player.p)
  await page.evaluate(() => window.__hub.stepFrames(150, { throttle: 1 }))
  const p1 = await page.evaluate(() => window.__hub.state().player.p)
  check(Math.hypot(p1[0] - p0[0], p1[2] - p0[2]) > 3, 'Moto fährt weiter normal')
  await page.evaluate(() => window.__hub.game().setCamera('chase')); await page.evaluate(() => window.__hub.stepFrames(20, { throttle: 1 }))
  await page.screenshot({ path: 'dist/shot-world-moto.png' })
  for (const st of ['toon', 'lowpoly']) { await page.evaluate(s => window.__hub.game().setStyle(s), st); await page.evaluate(() => window.__hub.stepFrames(2)); await page.screenshot({ path: `dist/shot-world-moto-${st}.png` }) }
  await page.evaluate(() => { const g = window.__hub.gameDef(); delete g.world; delete g.track.surface })
}, 'dreckflug-mx')
// ---------- Kino-Grafik: GPU-Erkennung, Hinweis, Stufen, Nachbearbeitung, Fotomodus ----------
await run('GPU-Hinweis', { viewport: { width: 1280, height: 720 } }, '#webgl', async page => {
  const g = await page.evaluate(() => ({ kind: window.__hub.gpu.kind, tier: window.__hub.tier(), fx: window.__hub.post(), m: window.__hub.metrics() }))
  check(g.kind === 'software' && g.tier === 'low' && g.fx.effects.join() === 'MSAA', `SwiftShader erkannt → automatisch Niedrig (${g.kind}, ${g.tier}, ${g.m.gpuArt}, ${g.m.stufe})`)
  check(await page.isVisible('#gpuBanner') && /Grafikkarte ist aus/.test(await page.textContent('#gpuBanner')), 'GPU-Hinweis sichtbar bei Software-Grafik')
  await page.click('#gpuBanner .gb-btn'); const steps = await page.$$eval('#gpuBanner li', l => l.map(x => x.textContent))
  check(steps.length >= 2 && steps.some(t => /chrome:\/\/|Spielwerk-Symbol/.test(t)), `„So geht’s“ zeigt Schritte (${steps.length})`)
  await page.click('#gpuBannerOff')
  check(!(await page.isVisible('#gpuBanner')), 'Hinweis weg nach „Nicht mehr zeigen“')
  await page.reload(); await page.waitForFunction(() => window.__hub?.ready, null, { timeout: 60000 })
  check(!(await page.isVisible('#gpuBanner')), 'Hinweis bleibt nach Neuladen weg')
  await page.click('#tab-system'); const sys = await page.textContent('#metrics')
  check(/GPU-Art/.test(sys) && /Grafikstufe/.test(sys) && /SwiftShader/.test(sys), 'System zeigt GPU, Art und Stufe')
  // Joni wählt eine Stufe → bleibt gespeichert und schlägt die Automatik
  await page.click('#tab-ansicht'); await page.click('#quality [role=radio]:has-text("Hoch")')
  await page.reload(); await page.waitForFunction(() => window.__hub?.ready, null, { timeout: 60000 })
  check(await page.evaluate(() => window.__hub.tier()) === 'high', 'Eigene Grafikstufe bleibt nach Neuladen')
})
for (const [spiel, short] of [['schrott-derby', 'derby'], ['dreckflug-mx', 'moto']]) {
  await run(`Kino-Grafik ${short}`, { viewport: { width: 1280, height: 720 }, deviceScaleFactor: 2 }, '#webgl&q=ultra', async page => {
    await page.evaluate(() => window.__hub.game().setStyle('realistic'))
    if (short === 'moto') await page.evaluate(() => { window.__hub.game().setCamera('chase'); window.__hub.game().moto.skipStart() })
    await page.waitForTimeout(1500) // Bibliothek + Himmel laden
    await page.evaluate(() => window.__hub.stepFrames(140, { throttle: 1 })); await page.waitForTimeout(600)
    // Ab hier nur noch auf Anfrage malen: Ultra bei doppelter Pixeldichte ist für SwiftShader sehr langsam
    await page.evaluate(() => { window.__hub.manual = true }); await page.waitForTimeout(300); await page.evaluate(() => window.__hub.stepFrames(1))
    const fx = await page.evaluate(() => window.__hub.post())
    check(fx.tier === 'ultra' && ['AO', 'Glühen', 'Farblook', 'SMAA', 'Bewegungsunschärfe'].every(e => fx.effects.includes(e)) && !fx.error, `${short}: Ultra-Kette läuft (${fx.effects.join(' · ')})`)
    check(await page.evaluate(() => window.__hub.game().world().sky), `${short}: eingebauter HDRI-Himmel (lib:) geladen`)
    await page.screenshot({ path: `dist/shot-cine-${short}.png` })
    if (short === 'moto') {
      // Staub hinter dem Motorrad darf auf Ultra (AO) keine dunklen Kästen machen: Strecke hinterm Bike gleich hell wie auf Mittel
      const lum = async () => page.evaluate(async b64 => {
        const img = await createImageBitmap(await (await fetch('data:image/png;base64,' + b64)).blob())
        const c = new OffscreenCanvas(img.width, img.height), x = c.getContext('2d'); x.drawImage(img, 0, 0)
        const d = x.getImageData(0, 0, img.width, img.height).data; let s = 0
        for (let i = 0; i < d.length; i += 4) s += 0.2126 * d[i] + 0.7152 * d[i + 1] + 0.0722 * d[i + 2]
        return s / (d.length / 4)
      }, (await page.screenshot({ clip: { x: 690, y: 430, width: 190, height: 280 } })).toString('base64'))
      const lu = await lum()
      await page.evaluate(() => window.__hub.setTier('medium')); await page.evaluate(() => window.__hub.stepFrames(1))
      const lm = await lum()
      check(lu > lm * 0.8, `moto: Staub auf Ultra ohne dunkle Kästen (Helligkeit hinterm Bike ${lu.toFixed(0)} vs. Mittel ${lm.toFixed(0)})`)
    }
    if (short === 'derby') {
      for (const t of ['high', 'medium']) { await page.evaluate(t => window.__hub.setTier(t), t); await page.evaluate(() => window.__hub.stepFrames(2)) }
      const fm = await page.evaluate(() => window.__hub.post())
      check(fm.tier === 'medium' && fm.effects.includes('FXAA') && !fm.effects.includes('AO'), `Stufenwechsel Hoch → Mittel (${fm.effects.join(' · ')})`)
      await page.evaluate(() => { window.__hub.game().setStyle('toon'); window.__hub.setTier('high') }); await page.evaluate(() => window.__hub.stepFrames(2))
      await page.screenshot({ path: 'dist/shot-cine-derby-toon.png' })
    }
  }, spiel)
}
// Fotomodus klein und auf Mittel (SwiftShader rechnet Tiefenunschärfe + SMAA sehr langsam)
await run('Fotomodus', { viewport: { width: 960, height: 540 } }, '#webgl&q=medium', async page => {
  await page.evaluate(() => window.__hub.game().setStyle('realistic')); await page.evaluate(() => window.__hub.stepFrames(30, { throttle: 1 }))
  // Fotomodus: F an, Kamera frei, Foto in doppelter Auflösung, Esc raus
  const cw = await page.evaluate(() => document.getElementById('c').width)
  await page.click('#c', { position: { x: 400, y: 300 } }).catch(() => { }); await page.keyboard.press('KeyF')
  const on = await page.evaluate(() => ({ on: window.__hub.photo.on, ui: !document.getElementById('photoUi').hidden, paused: window.__hub.game().g.paused, hud: getComputedStyle(document.getElementById('hud')).display }))
  check(on.on && on.ui && on.paused && on.hud === 'none', `Fotomodus an: Pause, Regler, HUD weg (${JSON.stringify(on)})`)
  await page.mouse.move(700, 400); await page.mouse.down(); await page.mouse.move(820, 360, { steps: 5 }); await page.mouse.up()
  await page.waitForTimeout(400)
  const pf = await page.evaluate(() => window.__hub.post())
  check(pf.effects.includes('Tiefenunschärfe'), `Fotomodus: Tiefenunschärfe aktiv (${pf.effects.join(' · ')})`)
  await page.screenshot({ path: 'dist/shot-cine-foto.png' })
  const snap = await page.evaluate(async () => { const r = await window.__hub.photo.snapshot(); return { w: r.w, size: r.blob?.size || 0 } })
  check(snap.size > 50000 && snap.w >= cw * 1.9, `Foto in doppelter Auflösung (${snap.w} px statt ${cw}, ${(snap.size / 1024).toFixed(0)} KB)`)
  await page.keyboard.press('Escape')
  const off = await page.evaluate(() => ({ on: window.__hub.photo.on, ui: !document.getElementById('photoUi').hidden, paused: window.__hub.game().g.paused, fx: window.__hub.post().effects }))
  check(!off.on && !off.ui && !off.paused && !off.fx.includes('Tiefenunschärfe'), `Esc beendet Fotomodus, Spiel läuft weiter (${JSON.stringify(off)})`)
})
await browser.close(); srv.close(); rmSync('dist/hub/games/dreckflug-mx/assets/__test__', { recursive: true, force: true })
for (const d of TEST_DIRS) rmSync(d, { recursive: true, force: true })
console.log(fail ? `\n${fail} FEHLER` : '\nALLES GRÜN'); process.exit(fail ? 1 : 0)
