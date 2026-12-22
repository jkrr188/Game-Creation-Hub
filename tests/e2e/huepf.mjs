// Selbsttest Beispielspiel „Sternensprung“ (runtime 'huepf', 3D-Hüpfspiel) im echten Hub (dist/hub), headless
// (WebGL2/SwiftShader, Stufe Niedrig): lädt ohne Fehler, Regler-Gruppen, laufen, springen, Doppelsprung, Stern sammeln,
// Checkpoint, Absturz → zurück zum Checkpoint, Fähre trägt, Wackel-Platte bröckelt, Trampolin, Regler wirkt live (Leiste),
// Ziel-Portal → Ende-Bild mit Sternen + Zeit + Bestzeit, Nochmal/Pause/Neustart/Fotomodus, Handy-Stick + Knöpfe.
// Kampagne: drei Level im Missions-Menü, alte Bestzeit übernommen, Level 2/3 laden und sind durchspielbar (Probespiel),
// Portal → Wertung mit Sternen und „Nächstes Level“, Bestzeit und Geist je Level.
// Fotos: dist/shot-huepf-*.png. Allein: npm run build && node tests/e2e/huepf.mjs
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
const f1 = n => Number(n).toFixed(1)

async function run(name, opts, hash, fn, vorher = {}) {
  if (process.env.ONLY && !new RegExp(process.env.ONLY).test(name)) return
  const ctx = await browser.newContext(opts); const page = await ctx.newPage()
  await page.addInitScript(() => { try { localStorage.setItem('spielwerk-spiel', 'sternensprung'); localStorage.setItem('spielwerk-gpu-hinweis', '"aus"') } catch { } })
  // Speicher vor dem ersten Laden (nur beim ersten Aufruf der Seite, nicht bei jedem Neuladen)
  await page.addInitScript(v => { try { if (!sessionStorage.getItem('t-vorher')) { for (const [k, w] of Object.entries(v)) localStorage.setItem(k, w); sessionStorage.setItem('t-vorher', '1') } } catch { } }, vorher)
  const errors = []; page.on('pageerror', e => errors.push(String(e))); page.on('console', m => { if (m.type() === 'error') errors.push(m.text()) })
  await page.route('https://fonts.googleapis.com/**', r => r.abort())
  await page.goto(url + hash)
  try { await page.waitForFunction(() => window.__hub?.ready || window.__hub?.error, null, { timeout: 120000 }) } catch { }
  const err = await page.evaluate(() => window.__hub?.error)
  check(!err, `${name}: startet ohne Fehler ${err ? err.slice(0, 300) : ''}`)
  if (!err) {
    // Hilfen im Browser: teleportieren (yaw in rad, π = Blick nach −z), Schritt für Schritt mit Höchststand
    await page.evaluate(() => {
      const H = window.__hub
      window.__t = {
        st: () => H.state().player,
        tp(x, y, z, yaw = Math.PI) { H.game().huepf.teleport(x, y, z, yaw); H.stepFrames(8) },
        run(n, inp) { let maxY = -1e9; for (let i = 0; i < n; i++) { H.stepFrames(1, typeof inp === 'function' ? inp(i) : inp || {}, { draw: i === n - 1 }); maxY = Math.max(maxY, H.state().player.p[1]) } return maxY },
        // Ein Physik-Schritt ohne Malen (die Prüfungen lesen nur Positionen/Zustände; Bilder macht shot())
        s1: (inp = {}) => H.stepFrames(1, inp, { draw: false }),
        part: k => H.game().huepf.level.parts.find(q => q.spec?.pos?.join() === k),
      }
      H.manual = true
    })
    await fn(page)
  }
  const left = errors.filter(e => !/fonts|ERR_FAILED|pointer ?lock/i.test(e))
  check(left.length === 0, `${name}: keine Seitenfehler ${left.slice(0, 3).join(' | ').slice(0, 400)}`)
  await ctx.close()
}
const steps = (page, n, inp = {}) => page.evaluate(([n, inp]) => window.__hub.stepFrames(n, inp), [n, inp])
const ev = (page, fn, arg) => page.evaluate(fn, arg)
// Bild sicher aktuell: zwei einzelne Bilder nach dem Teleport (SwiftShader zeigt sonst evtl. das vorige)
const shot = async (page, path) => { await steps(page, 1); await page.waitForTimeout(80); await steps(page, 1); await page.screenshot({ path }) }

await run('Hüpfspiel Desktop', { viewport: { width: 1280, height: 720 } }, '#webgl&q=low', async page => {
  const info = await ev(page, () => { const a = window.__hub.game(), L = a.huepf.level; return { title: document.getElementById('gameTitle').textContent, rt: !!a.huepf, stars: L.stars.length, cps: L.checkpoints.length, goal: !!L.goal, groups: [...document.querySelectorAll('#tune .tg-name')].map(e => e.textContent), hud: document.querySelectorAll('.hp-hud').length } })
  check(info.title === 'Sternensprung' && info.rt, `Spiel geladen, Laufzeit Hüpfen (${info.title})`)
  check(info.stars === 10 && info.cps === 3 && info.goal, `Level: ${info.stars} Sterne, ${info.cps} Checkpoints, Ziel-Portal ${info.goal}`)
  check(['Sprung', 'Laufen', 'Kamera', 'Welt'].every(g => info.groups.includes(g)), `Regler-Gruppen: ${info.groups.join(' · ')}`)
  await steps(page, 2)
  const hud0 = await ev(page, () => ({ n: document.querySelectorAll('.hp-hud').length, stars: document.querySelector('.hp-stars').textContent, time: document.querySelector('.hp-time').textContent }))
  check(hud0.n === 1 && /0\/10/.test(hud0.stars) && /Bestzeit/.test(hud0.time), `HUD: Sterne ${hud0.stars}, ${hud0.time}`)

  // Laufen: Kamera schaut nach −z, vorwärts = −z
  const walk = await ev(page, () => { const T = window.__t; T.tp(0, 0, 4); const p0 = T.st().p; T.run(50, { moveY: 1 }); const p1 = T.st().p; return { dz: p1[2] - p0[2], g: T.st().grounded, v: Math.hypot(T.st().v[0], T.st().v[2]) } })
  check(walk.dz < -4 && walk.g && walk.v > 6, `Laufen: ${f1(-walk.dz)} m vorwärts, ${f1(walk.v * 3.6)} km/h, am Boden`)
  // Springen (halten = voll), kurz tippen = kleiner Hüpfer, Doppelsprung
  const jump = await ev(page, () => {
    const T = window.__t
    T.tp(0, 0, 0); let y0 = T.st().p[1]; const full = T.run(60, { jump: true }) - y0
    T.tp(0, 0, 0); T.run(3, { jump: true }); const hop = T.run(50, {}) - y0
    T.tp(0, 0, 0); T.run(1, { jump: true }); let m = T.run(22, { jump: true }); T.run(1, {}); const aj = []; m = Math.max(m, T.run(50, i => { if (i === 2) aj.push(T.st().airJumps); return { jump: true } }))
    return { full, hop, dbl: m - y0, aj: aj[0] }
  })
  check(jump.full > 2.2 && jump.full < 3, `Sprung (halten): ${f1(jump.full)} m hoch`)
  check(jump.hop < jump.full * 0.6, `Kurz tippen = kleiner Hüpfer: ${f1(jump.hop)} m`)
  check(jump.aj === 0 && jump.dbl > jump.full + 1.2, `Doppelsprung: ${f1(jump.dbl)} m (Luftsprünge übrig ${jump.aj})`)

  // Stern sammeln
  const star = await ev(page, () => { const T = window.__t, s = window.__hub.game().huepf.level.stars[0]; T.tp(s.pos.x, s.pos.y - 1.2, s.pos.z); T.run(4, {}); return { n: T.st().stars, taken: s.taken, hud: document.querySelector('.hp-stars').textContent } })
  check(star.n === 1 && star.taken && /1\/10/.test(star.hud), `Stern gesammelt (${star.hud})`)
  // Checkpoint 1
  const cp = await ev(page, () => { const T = window.__t, c = window.__hub.game().huepf.level.checkpoints[0]; T.tp(c.pos.x, c.pos.y, c.pos.z + 0.8); T.run(4, {}); return { cp: T.st().cp, act: c.active, hud: document.querySelector('.hp-cp').textContent } })
  check(cp.cp === 0 && cp.act && /1\/3/.test(cp.hud), `Checkpoint erreicht (${cp.hud})`)
  await shot(page, 'dist/shot-huepf-checkpoint.png')
  // Absturz → zurück am Checkpoint
  const fall = await ev(page, () => {
    const T = window.__t, c = window.__hub.game().huepf.level.checkpoints[0]
    T.tp(c.pos.x + 30, c.pos.y + 2, c.pos.z); let dead = false
    for (let i = 0; i < 360; i++) { T.s1(); if (T.st().dead) dead = true; if (dead && !T.st().dead && T.st().grounded) break }
    const p = T.st().p; return { dead, deaths: T.st().deaths, d: Math.hypot(p[0] - c.pos.x, p[2] - c.pos.z), dy: p[1] - c.pos.y }
  })
  check(fall.dead && fall.deaths === 1 && fall.d < 3 && Math.abs(fall.dy) < 1, `Absturz → zurück am Checkpoint (${f1(fall.d)} m daneben, ${fall.deaths}× abgestürzt)`)

  // Fähre trägt die Figur
  const ferry = await ev(page, () => { const T = window.__t, f = T.part('3,2.5,-45'); T.tp(f.pos.x, f.pos.y + 0.05, f.pos.z); const z0 = T.st().p[2]; T.run(60, {}); return { dz: T.st().p[2] - z0, g: T.st().ground, fd: f.pos.z } })
  check(Math.abs(ferry.dz) > 1 && ferry.g === 'block', `Fähre trägt die Figur (${f1(ferry.dz)} m, steht auf ${ferry.g})`)
  // Aufzug: ganz nach oben mitfahren (Füße bleiben auf der Scheibe), dann zur hohen Insel abspringen
  const lift = await ev(page, () => {
    const H = window.__hub, T = window.__t, d = T.part('3,5.6,-153'), isl = T.part('2,14,-164')
    for (let i = 0; i < 900; i++) { T.s1(); if (Math.abs(d.pos.y - d.base.y) < 0.03) break }
    H.game().huepf.teleport(d.pos.x, d.pos.y + 0.05, d.pos.z, Math.PI)
    let minRel = 9; for (let f = 0; f < 400; f++) { T.s1(); minRel = Math.min(minRel, T.st().p[1] - d.pos.y); if (d.pos.y > d.base.y + 7.6) break }
    const top = d.pos.y - d.base.y, on = T.st().ground
    let land = null
    for (let f = 0; f < 200; f++) { const s = T.st(), dx = isl.pos.x - s.p[0], dz = isl.pos.z - s.p[2], l = Math.hypot(dx, dz); T.s1({ dir: [dx / l, dz / l], jump: f < 18 || (f > 22 && f < 40) }); const s2 = T.st(); if (s2.dead) { land = 'tot'; break } if (f > 10 && s2.grounded) { land = s2.ground; break } }
    return { minRel, top, on, land, p: T.st().p.map(v => +v.toFixed(1)), d: [d.pos.y - d.base.y].map(v => +v.toFixed(1)) }
  })
  check(lift.minRel > -0.1 && lift.top > 7.5 && lift.on === 'scheibe' && lift.land === 'insel', `Aufzug trägt bis oben (tiefster Fuß ${lift.minRel.toFixed(2)} m, ${f1(lift.top)} m hoch), Absprung → ${lift.land} ${JSON.stringify(lift.p)} ${lift.d}`)
  // Trampolin seitlich anlaufen (ohne Springen) wirft trotzdem hoch
  const trw = await ev(page, () => { const H = window.__hub, T = window.__t, tp = T.part('-4,3,-71'); T.tp(-1, 3, -68, 0); let v = 0; for (let f = 0; f < 120; f++) { const s = T.st(); T.s1({ dir: [tp.pos.x - s.p[0], tp.pos.z - s.p[2]] }); v = Math.max(v, T.st().v[1]) } return v })
  check(trw > 10, `Trampolin anlaufen ohne Sprung wirft hoch (${f1(trw)} m/s)`)
  // Wandsprung: an EINER Wand nicht endlos hoch (nur abwechselnd)
  const wall = await ev(page, () => { const H = window.__hub, T = window.__t; let m = 0; for (const N of [9, 15, 21, 27]) { T.tp(10.5, 5.5, -136.6, 0); let y = 0; for (let f = 0; f < 420; f++) { T.s1({ dir: [0, -1], jump: f % N !== 0 }); y = Math.max(y, T.st().p[1]) } m = Math.max(m, y) } return m })
  check(wall < 13.2, `Eine Wand lässt sich nicht hochklettern (höchstens ${f1(wall)} m, Wand bis 13,5 m)`)
  // Wackel-Platte bröckelt
  const wk = await ev(page, () => { const T = window.__t, w = T.part('3.5,3.4,-79'); T.tp(w.pos.x, w.pos.y + 0.05, w.pos.z); T.run(50, {}); return { st: w.crumble.st } })
  check(wk.st !== 'idle', `Wackel-Platte bröckelt (${wk.st})`)
  // Trampolin wirft hoch zur Bonus-Insel
  const tr = await ev(page, () => { const T = window.__t, t = T.part('-4,3,-71'); T.tp(t.pos.x, t.pos.y + 0.3, t.pos.z); return T.run(70, {}) - t.pos.y })
  check(tr > 8, `Trampolin: ${f1(tr)} m hoch`)

  // Ansicht → Kamera: Maus-Empfindlichkeit und „Y umkehren“ wirken auf den Maus-Blick (Ziehen im Bild)
  check(await page.locator('#pv-ansicht .trow[data-key="sens"]').count() === 1 && await page.locator('#pv-ansicht .trow[data-key="invertY"]').count() === 1 && await page.locator('#pv-ansicht .trow[data-key="camDist"]').count() === 0, 'Hüpfspiel-Ansicht: Maus-Zeilen statt Kamera-Abstand (eigener Regler)')
  const drag = async (dx, dy) => {
    await ev(page, () => { const T = window.__t; T.tp(0, 0, 4); window.__hub.stepFrames(30) })
    const c0 = await ev(page, () => { const c = window.__hub.camera(); return [Math.atan2(c.position.x - window.__t.st().p[0], c.position.z - window.__t.st().p[2]), c.position.y] })
    await page.mouse.move(640, 400); await page.mouse.down(); await page.mouse.move(640 + dx, 400 + dy, { steps: 4 }); await page.mouse.up(); await page.waitForTimeout(150); await steps(page, 1)
    const c1 = await ev(page, () => { const c = window.__hub.camera(); return [Math.atan2(c.position.x - window.__t.st().p[0], c.position.z - window.__t.st().p[2]), c.position.y] })
    await page.keyboard.press('Escape').catch(() => { }); await ev(page, () => { window.__hub.game().g.paused = false })
    return { yaw: Math.abs(c1[0] - c0[0]), dy: c1[1] - c0[1] }
  }
  // (nach dem Ziehen kann die Maus gefangen sein → Bedienung per Skript-Klick wie mit der Tastatur)
  const setV = async (k, v) => { await ev(page, () => { document.exitPointerLock?.(); document.getElementById('tab-ansicht').click() }); if (v === true || v === false) { await ev(page, ([k, v]) => { const s = document.querySelector(`.trow[data-key="${k}"] .switch`); if (s.getAttribute('aria-checked') !== String(v)) s.click() }, [k, v]) } else { await page.fill(`.trow[data-key="${k}"] input.num`, v); await page.press(`.trow[data-key="${k}"] input.num`, 'Enter') } await ev(page, () => document.getElementById('tab-werte').click()) }
  const m1 = await drag(80, 0); await setV('sens', '200'); const m2 = await drag(80, 0)
  check(m1.yaw > 0.05 && m2.yaw > m1.yaw * 1.6, `Maus-Empfindlichkeit 200 % dreht doppelt so weit (${m1.yaw.toFixed(2)} → ${m2.yaw.toFixed(2)} rad)`)
  await setV('sens', '100')
  const n1 = await drag(0, 60); await setV('invertY', true); const n2 = await drag(0, 60)
  check(Math.abs(n1.dy) > 0.1 && Math.sign(n2.dy) === -Math.sign(n1.dy), `Maus Y umkehren dreht die Neigung um (${n1.dy.toFixed(2)} / ${n2.dy.toFixed(2)} m)`)
  await setV('invertY', false)

  // Regler über die Leiste: Sprunghöhe 2,6 → 4,5, wirkt sofort
  const num = '.trow[data-key="player.jumpHeight"] input.num'
  await page.fill(num, '4.5'); await page.press(num, 'Enter'); await steps(page, 1)
  const jh = await ev(page, () => { const T = window.__t; T.tp(0, 0, 0); const y0 = T.st().p[1]; return { spec: window.__hub.spec().player.jumpHeight, h: T.run(70, { jump: true }) - y0 } })
  check(Math.abs(jh.spec - 4.5) < 0.01 && jh.h > 4, `Regler „Sprunghöhe“ wirkt live (${f1(jh.h)} m)`)
  // Gefahren aus → Stacheln tun nichts
  await ev(page, () => { window.__hub.spec().world.hazards = false })
  const hz = await ev(page, () => { const T = window.__t, s = T.part('-2.5,14,-166'); T.tp(s.pos.x, s.pos.y + 0.1, s.pos.z); T.run(30, {}); return T.st().dead })
  await ev(page, () => { window.__hub.spec().world.hazards = true })
  const hz2 = await ev(page, () => { const T = window.__t, s = T.part('-2.5,14,-166'); T.tp(s.pos.x, s.pos.y + 0.1, s.pos.z); T.run(30, {}); return T.st().dead || T.st().deaths })
  check(!hz && !!hz2, `Gefahren-Schalter: aus = sicher, an = Stacheln treffen`)
  await steps(page, 60)

  // Ziel-Portal → Ende-Bild mit Sternen, Zeit, Bestzeit; Nochmal
  await ev(page, () => { const T = window.__t, c = window.__hub.game().huepf.level.goal.center; T.tp(c.x, c.y - 1.9, c.z + 3); T.run(40, { moveY: 1 }) })
  try { await page.waitForFunction(() => !document.getElementById('overOv').classList.contains('hidden'), null, { timeout: 8000 }) } catch { }
  const over = await ev(page, () => ({ over: window.__hub.game().g.over, head: document.getElementById('overHead').textContent, txt: document.getElementById('overTxt').textContent, vis: !document.getElementById('overOv').classList.contains('hidden'), btn: document.getElementById('againBtn').textContent }))
  check(over.over && over.vis && over.head === 'Geschafft!' && /von 10 Sternen/.test(over.txt) && /Zeit \d+:\d\d,\d/.test(over.txt) && /Neue Bestzeit/.test(over.txt), `Ziel: „${over.head}“ ${over.txt.replace(/\n/g, ' · ')}`)
  check(/Nochmal/.test(over.btn), `Knopf „${over.btn}“`)
  await page.screenshot({ path: 'dist/shot-huepf-ziel.png' })
  await page.click('#againBtn'); await page.waitForFunction(() => window.__hub.game() && !window.__hub.game().g.over && window.__hub.game().player()); await steps(page, 3)
  const again = await ev(page, () => ({ huds: document.querySelectorAll('.hp-hud').length, stars: window.__hub.game().g.stars, best: document.querySelector('.hp-time span').textContent }))
  check(again.huds === 1 && again.stars === 0 && /\d:\d\d,\d/.test(again.best), `Nochmal: neues Spiel, Bestzeit bleibt (${again.best})`)
  await page.click('#pauseBtn'); check(await ev(page, () => window.__hub.game().g.paused), 'Pause-Knopf pausiert')
  await page.click('#pauseBtn'); check(await ev(page, () => !window.__hub.game().g.paused), 'Pause-Knopf: weiter')
  await page.click('#restartBtn'); await page.waitForTimeout(300); await page.waitForFunction(() => window.__hub.game()?.player()); await steps(page, 2)
  check(await ev(page, () => document.querySelectorAll('.hp-hud').length === 1 && window.__hub.game().g.time < 1), 'Neustart-Knopf startet neu')
  await page.keyboard.press('KeyF'); await page.waitForTimeout(200)
  const ph = await ev(page, () => ({ on: window.__hub.photo.on, hud: getComputedStyle(document.querySelector('.hp-hud')).display }))
  check(ph.on && ph.hud === 'none', `Fotomodus (F): HUD weg (${JSON.stringify(ph)})`)
  await page.keyboard.press('Escape')
})

// Kampagne: alte Bestzeit (Schlüssel von vor den Leveln) steht im Menü, drei Level, Level 2/3 laden und sind schaffbar
await run('Hüpfspiel Level', { viewport: { width: 1280, height: 720 } }, '#webgl&q=low', async page => {
  const menu = await ev(page, () => [...document.querySelectorAll('#swStart .sw-m-karte')].map(k => ({ id: k.dataset.id, name: k.querySelector('.sw-m-name').textContent, zeit: k.querySelector('.sw-m-zeit').textContent, zu: k.disabled })))
  check(menu.map(m => m.name).join() === 'Abendrot-Inseln,Wolkenbrücken,Sternturm', `Missions-Menü: ${menu.map(m => m.name).join(' · ')}`)
  check(menu[0]?.zeit === 'Bestzeit 0:41', `alte Bestzeit im Menü (Level 1: „${menu[0]?.zeit}“)`)
  check(menu[1] && !menu[1].zu && menu[2]?.zu, `Level 2 frei (alte Bestzeit zählt als geschafft), Level 3 gesperrt (${menu.map(m => m.zu ? 'zu' : 'frei').join(',')})`)
  check(await ev(page, () => /0:41,2/.test(document.querySelector('.hp-time')?.textContent || '')), 'alte Bestzeit im HUD von Level 1')
  for (const [id, n, cps] of [['wolken', 8, 3], ['turm', 9, 3]]) {
    await ev(page, id => window.__hub.neustart({ mission: id }), id)
    const L = await ev(page, () => { const a = window.__hub.game(), L = a.huepf.level; return { stars: L.stars.length, cps: L.checkpoints.length, goal: !!L.goal, karte: document.querySelector('#swStart .sw-m-gewaehlt .sw-m-name')?.textContent, hud: document.querySelector('.hp-time')?.textContent } })
    check(L.stars === n && L.cps === cps && L.goal && /Bestzeit –/.test(L.hud), `${L.karte}: ${L.stars} Sterne, ${L.cps} Checkpoints, Portal, eigene Bestzeit (${L.hud})`)
    await shot(page, `dist/shot-huepf-${id}.png`)
    const r = await ev(page, id => window.__hub.probespiel({ mission: id, gott: true }), id)
    check(r.ok && r.versetzt === 0, `${L.karte}: Probespiel ${r.grund} in ${f1(r.simSek)} s (${r.versetzt}× versetzt)`)
  }
  // Level 2 echt durchs Portal: Wertung mit Sternen, Zeilen und „Nächstes Level“, Bestzeit und Geist nur für Level 2
  await ev(page, () => window.__hub.neustart({ mission: 'wolken' }))
  await page.click('#playBtn'); await steps(page, 2)
  await ev(page, () => { const T = window.__t, c = window.__hub.game().huepf.level.goal.center; T.tp(c.x, c.y - 1.9, c.z + 3); T.run(40, { moveY: 1 }) })
  try { await page.waitForFunction(() => document.querySelector('#swEnde .sw-m-wertung'), null, { timeout: 8000 }) } catch { }
  const ab = await ev(page, () => ({ head: document.getElementById('overHead').textContent, zeilen: [...document.querySelectorAll('#swEnde .sw-m-wertung span')].map(s => s.textContent), weiter: document.querySelector('#swEnde [data-std]')?.textContent }))
  check(ab.head === 'Geschafft!' && ab.zeilen.includes('Portal erreicht') && ab.zeilen.includes('Sterne') && ab.weiter === 'Nächstes Level', `Portal → Endkarte „${ab.head}“, Wertung ${ab.zeilen.filter((_, i) => i % 3 === 0).join(' · ')}, Knopf „${ab.weiter}“`)
  const ls = await ev(page, () => ({ geist2: !!localStorage.getItem('spielwerk-geist:sternensprung:wolken'), geist1: !!localStorage.getItem('spielwerk-geist:sternensprung'), stand: JSON.parse(localStorage.getItem('spielwerk-save:sternensprung') || '{}') }))
  const rek = ls.stand.rekorde || {}
  check(ls.geist2 && !ls.geist1 && rek['zeit:wolken'] > 0 && Math.abs(rek.zeit - 41.2) < 0.01, `Bestzeit und Geist je Level (Level 1 ${rek.zeit}, Level 2 ${f1(rek['zeit:wolken'])} s)`)
  await page.click('#swEnde [data-std]'); await page.waitForTimeout(300)
  const n3 = await ev(page, () => ({ id: window.__hub.spec().level?.id, karte: document.querySelector('#swStart .sw-m-gewaehlt .sw-m-name')?.textContent, zu: document.querySelector('#swStart .sw-m-karte[data-id="turm"]')?.disabled }))
  check(n3.id === 'turm' && n3.karte === 'Sternturm' && n3.zu === false, `„Nächstes Level“ → ${n3.karte}, jetzt frei`)
}, { 'spielwerk-rekord:sternensprung:zeit': '41.2' })

// Bild auf Mittel + Stilwechsel
await run('Hüpfspiel Bild', { viewport: { width: 1280, height: 720 } }, '#webgl&q=medium', async page => {
  await steps(page, 30)
  await shot(page, 'dist/shot-huepf.png')
  for (const st of ['lowpoly', 'realistic', 'toon']) { await ev(page, st => window.__hub.game().setStyle(st), st); await steps(page, 2) }
  check(await ev(page, () => window.__hub.game().style === 'toon'), 'Stilwechsel Low-Poly → Realistisch → Toon')
})

// Handy: Stick, SPRUNG, DASH
await run('Hüpfspiel Handy', { viewport: { width: 844, height: 390 }, isMobile: true, hasTouch: true, deviceScaleFactor: 2 }, '#webgl&q=low', async page => {
  const ui = await ev(page, () => ['jump', 'dash', 'pound', 'back'].filter(c => document.querySelector('.hp-touch .' + c)))
  check(ui.length === 4, `Handy-Knöpfe da (${ui.join(', ')})`)
  const ptr = (sel, type, x, y, id) => ev(page, ([sel, type, x, y, id]) => { const el = document.querySelector(sel); const r = el.getBoundingClientRect(); el.dispatchEvent(new PointerEvent(type, { bubbles: true, cancelable: true, pointerId: id, pointerType: 'touch', clientX: r.left + (x ?? r.width / 2), clientY: r.top + (y ?? r.height / 2), isPrimary: id === 1 })) }, [sel, type, x, y, id])
  await ev(page, () => window.__t.tp(0, 0, 4))
  const p0 = await ev(page, () => window.__t.st().p)
  await ptr('.ht-stick', 'pointerdown', 120, 150, 1); await ptr('.ht-stick', 'pointermove', 120, 90, 1); await steps(page, 40); await ptr('.ht-stick', 'pointerup', 120, 90, 1)
  const p1 = await ev(page, () => window.__t.st().p)
  check(Math.hypot(p1[0] - p0[0], p1[2] - p0[2]) > 2, `Stick: läuft (${f1(Math.hypot(p1[0] - p0[0], p1[2] - p0[2]))} m)`)
  await steps(page, 20)
  const y0 = await ev(page, () => window.__t.st().p[1])
  await ptr('.hp-touch .jump', 'pointerdown', null, null, 3); const ym = await ev(page, () => window.__t.run(20, {})); await ptr('.hp-touch .jump', 'pointerup', null, null, 3)
  check(ym - y0 > 1.5, `SPRUNG-Knopf springt (${f1(ym - y0)} m)`)
  await steps(page, 40)
  await ptr('.hp-touch .dash', 'pointerdown', null, null, 4); const d = await ev(page, () => { window.__hub.stepFrames(2); return window.__t.st().dash }); await ptr('.hp-touch .dash', 'pointerup', null, null, 4)
  check(d, 'DASH-Knopf dasht')
  // kurzer Tipp zwischen zwei Schritten (langsames Handy) geht nicht verloren
  await steps(page, 40)
  const y1 = await ev(page, () => window.__t.st().p[1])
  await ptr('.hp-touch .jump', 'pointerdown', null, null, 5); await ptr('.hp-touch .jump', 'pointerup', null, null, 5)
  const yt = await ev(page, () => window.__t.run(20, {}))
  check(yt - y1 > 0.3, `Kurzer Tipp auf SPRUNG springt (${f1(yt - y1)} m)`)
  // ↺-Knopf: zurück zum Checkpoint
  await steps(page, 40)
  const bk = await ev(page, () => window.__t.st().deaths)
  await ptr('.hp-touch .back', 'pointerdown', null, null, 6); await ptr('.hp-touch .back', 'pointerup', null, null, 6)
  const back = await ev(page, () => { let dead = false; for (let i = 0; i < 10; i++) { window.__hub.stepFrames(1); dead ||= window.__t.st().dead } return dead })
  check(back && bk === (await ev(page, () => window.__t.st().deaths)), '↺-Knopf: zurück zum Checkpoint (zählt nicht als Absturz)')
  await shot(page, 'dist/shot-huepf-handy.png')
})

await browser.close(); srv.close()
console.log(fail ? `\n${fail} FEHLER (Hüpfspiel)` : '\nHÜPFSPIEL GRÜN'); process.exit(fail ? 1 : 0)
