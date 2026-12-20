// Selbsttest Beispielspiel „Häuserkampf“ (runtime 'foot' + Bau-Kit-Stadtviertel) im echten Hub (dist/hub), headless
// (WebGL2/SwiftShader, Stufe Niedrig): lädt ohne Fehler, Regler-Gruppen, ins Haus laufen (Haustür geht auf),
// Gegner abschießen, Abschnitte und Gegenangriffe zählen, Regler wirkt live (über die Leiste), Sieg „Straße frei!“,
// Bild auf Mittel mit Stilwechsel, Handy-Knöpfe.
// Fotos: dist/shot-haeuserkampf-*.png. Allein: npm run build && node tests/e2e/haeuserkampf.mjs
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

async function run(name, opts, hash, fn) {
  if (process.env.ONLY && !new RegExp(process.env.ONLY).test(name)) return
  const ctx = await browser.newContext(opts); const page = await ctx.newPage()
  await page.addInitScript(() => { try { localStorage.setItem('spielwerk-spiel', 'haeuserkampf'); localStorage.setItem('spielwerk-gpu-hinweis', '"aus"') } catch { } })
  const errors = []; page.on('pageerror', e => errors.push(String(e))); page.on('console', m => { if (m.type() === 'error') errors.push(m.text()) })
  await page.route('https://fonts.googleapis.com/**', r => r.abort())
  await page.goto(url + hash)
  try { await page.waitForFunction(() => window.__hub?.ready || window.__hub?.error, null, { timeout: 120000 }) } catch { }
  const err = await page.evaluate(() => window.__hub?.error)
  check(!err, `${name}: startet ohne Fehler ${err ? err.slice(0, 300) : ''}`)
  if (!err) { await page.evaluate(() => { window.__hub.manual = true }); await fn(page) }
  const left = errors.filter(e => !/fonts|ERR_FAILED|pointer ?lock/i.test(e))
  check(left.length === 0, `${name}: keine Seitenfehler ${left.slice(0, 3).join(' | ').slice(0, 400)}`)
  await ctx.close()
}
const steps = (page, n, inp = {}) => page.evaluate(([n, inp]) => window.__hub.stepFrames(n, inp), [n, inp])

await run('Häuserkampf Desktop', { viewport: { width: 1280, height: 720 } }, '#webgl&q=low', async page => {
  // Gegner harmlos machen (Treffsicherheit 0), damit der Test nicht vom Zufall abhängt
  await page.evaluate(() => { const s = window.__hub.spec(); s.enemies.accuracy = 0; s.enemies.damage = 0 })
  const info = await page.evaluate(() => { const a = window.__hub.game(), g = a.g; return { title: document.getElementById('gameTitle').textContent, rt: !!a.foot, houses: g.houses.length, en: g.enemies().length, info: g.info, marks: document.querySelectorAll('.fh-mark').length, groups: [...document.querySelectorAll('#tune .tg-name')].map(e => e.textContent) } })
  check(info.title === 'Häuserkampf' && info.rt, `Spiel geladen, Laufzeit Zu Fuß (${info.title})`)
  check(info.houses >= 3 && info.en >= 10, `Stadtviertel: ${info.houses} begehbare Häuser, ${info.en} Gegner`)
  await steps(page, 40) // das Spiel prüft sein Ziel erst nach 0,5 s und setzt dann die Raute
  check(/^Abschnitt 1\/3/.test(await page.evaluate(() => window.__hub.game().g.info)), `Ziel im HUD (${await page.evaluate(() => window.__hub.game().g.info)})`)
  check(await page.evaluate(() => document.querySelectorAll('.fh-mark').length) >= 1, 'Ziel-Markierung „Abschnitt 1“ sichtbar')
  check(['Waffe', 'Aufsätze', 'Spieler', 'Gegner', 'Welt'].every(g => info.groups.includes(g)), `Regler-Gruppen: ${info.groups.join(' · ')}`)

  // In ein Haus laufen: vor die Haustür stellen, geradeaus gehen → Tür geht auf, Spieler ist drinnen
  const prep = await page.evaluate(() => {
    const a = window.__hub.game(), g = a.g, h = g.houses[0], d = h.doors.find(x => x.kind === 'haustuer')
    const cx = h.group.position.x, cz = h.group.position.z, ox = d.center[0] - cx, oz = d.center[2] - cz, l = Math.hypot(ox, oz)
    const nx = ox / l, nz = oz / l
    g.teleport({ x: d.center[0] + nx * 3.2, z: d.center[2] + nz * 3.2 }); window.__hub.stepFrames(3)
    a.aimAt(d.center[0] - nx * 3, 1.5, d.center[2] - nz * 3)
    window.__hub.__door = d; window.__hub.__house = h
    return { inside: h.inside, angle: d.angle, locked: d.locked }
  })
  check(!prep.inside && prep.angle === 0 && !prep.locked, 'vor der Haustür: draußen, Tür zu')
  let opened = 0
  for (let k = 0; k < 12; k++) { await steps(page, 15, { moveY: 1 }); opened = Math.max(opened, await page.evaluate(() => window.__hub.__door.angle)) }
  const inn = await page.evaluate(() => ({ inside: window.__hub.__house.inside, near: window.__hub.__house.near, p: window.__hub.state().player.p }))
  check(opened > 1, `Haustür schwingt auf (${f1(opened * 57.3)}°)`)
  check(inn.inside, `Spieler steht im Haus (${inn.p.map(f1).join(', ')})`)
  await page.screenshot({ path: 'dist/shot-haeuserkampf-innen.png' })

  // Schießen: Soldat auf der Straße vor dem Sammelpunkt, zielen, feuern bis er fällt
  const kill = await page.evaluate(() => {
    const H = window.__hub, a = H.game(), g = a.g, s = g.city.strassen.reduce((b, x) => (Math.abs(x.a[0] - x.b[0]) + Math.abs(x.a[1] - x.b[1]) > Math.abs(b.a[0] - b.b[0]) + Math.abs(b.a[1] - b.b[1]) ? x : b))
    const dx = s.b[0] - s.a[0], dz = s.b[1] - s.a[1], l = Math.hypot(dx, dz), ux = dx / l, uz = dz / l
    const mx = (s.a[0] + s.b[0]) / 2, mz = (s.a[1] + s.b[1]) / 2
    g.teleport({ x: mx - ux * 6, z: mz - uz * 6 }); H.stepFrames(2)
    const e = g.spawnEnemy({ pos: [mx + ux * 6, mz + uz * 6], hold: true }); H.stepFrames(2)
    const score0 = g.score
    let n = 0
    for (; n < 300 && e.alive; n++) { a.aimAt(e.pos.x, e.pos.y + (e.crouched ? 1.0 : 1.35), e.pos.z); H.stepFrames(1, { fire: true }) }
    return { dead: !e.alive, n, pts: g.score - score0 }
  })
  check(kill.dead && kill.pts > 0, `Gegner abgeschossen nach ${kill.n} Schritten (+${kill.pts} Punkte)`)
  await steps(page, 30)

  // Werkstatt passt sich dem Ego-Shooter an: Maus-Zeilen statt Kamera-Abstand/Motor, Tasten mit Waffen-Belegung
  const caps = await page.evaluate(() => ({ sens: !!document.querySelector('#pv-ansicht .trow[data-key="sens"]'), inv: !!document.querySelector('#pv-ansicht .trow[data-key="invertY"]'), dist: !!document.querySelector('#pv-ansicht .trow[data-key="camDist"]'), motor: !!document.querySelector('#pv-ansicht .trow[data-key="engine"]'), keys: [...document.querySelectorAll('#keymap .krow .tl-t')].map(e => e.textContent) }))
  check(caps.sens && caps.inv && !caps.dist && !caps.motor && ['Nachladen', 'Granate', 'Feuermodus', 'Schießen'].every(k => caps.keys.includes(k)), `Shooter-Werkstatt: Maus-Zeilen, Waffen-Tasten (${caps.keys.length} Tasten)`)
  await page.click('#tab-ansicht'); await page.fill('.trow[data-key="sens"] input.num', '150'); await page.press('.trow[data-key="sens"] input.num', 'Enter'); await page.click('#tab-werte')
  check(await page.evaluate(() => window.__hub.prefs().sens) === 1.5, 'Maus-Empfindlichkeit geht ans Kit')
  await page.click('#tab-ansicht'); await page.dblclick('.trow[data-key="sens"] .field'); await page.click('#tab-werte')

  // Regler über die Leiste: Schaden 23 → 60, wirkt sofort
  const num = '.trow[data-key="weapons.gewehr.dmg"] input.num'
  await page.fill(num, '60'); await page.press(num, 'Enter'); await steps(page, 1)
  const dmg = await page.evaluate(() => window.__hub.game().weapon().dmg)
  check(Math.round(dmg) === 60, `Regler „Schaden“ wirkt live (${f1(dmg)})`)

  // Ziel: Abschnitt räumen → Gegenangriff → nächster Abschnitt … nach dem letzten Gegenangriff ist die Straße frei.
  // Das Spiel prüft alle 0,2 s und wechselt die Phase frühestens nach 0,5 s: je Runde die Gegner der laufenden Phase
  // töten (e.abschnitt bzw. e.welle), dann 45 Schritte.
  const lauf = await page.evaluate(() => {
    const H = window.__hub, g = H.game().g, infos = []
    for (let k = 0; k < 8 && !g.over; k++) {
      const ab = String(g.info).match(/^Abschnitt (\d)/), art = ab ? 'abschnitt' : 'welle'
      const da = g.enemies().filter(e => ab ? e.abschnitt === ab[1] - 1 : e.welle != null)
      for (const e of da) g.damage(e, 9999)
      H.stepFrames(45); infos.push({ art, n: da.length, info: g.info })
    }
    return { infos, over: g.over, score: g.score }
  })
  const [r1, r2, r3] = lauf.infos
  check(r1?.art === 'abschnitt' && r1.n >= 5 && /^Gegenangriff/.test(r1.info), `Abschnitt 1 geräumt → ${r1?.info} (${r1?.n} Gegner mit e.abschnitt)`)
  check(r2?.art === 'welle' && r2.n >= 1 && /^Abschnitt 2\/3/.test(r2.info), `Gegenangriff abgewehrt (${r2?.n} Gegner mit e.welle) → ${r2?.info}`)
  check(/^Gegenangriff/.test(r3?.info || ''), `Abschnitt 2 geräumt → ${r3?.info}`)
  check(lauf.over && lauf.infos.length === 6, `Straße nach ${lauf.infos.length} Runden frei (${lauf.infos.map(r => r.n).join(' · ')} Gegner)`)
  try { await page.waitForFunction(() => document.getElementById('overHead').textContent === 'Straße frei!' && !document.getElementById('overOv').classList.contains('hidden'), null, { timeout: 5000 }) } catch { }
  const over = await page.evaluate(() => ({ over: window.__hub.game().g.over, head: document.getElementById('overHead').textContent, txt: document.getElementById('overTxt').textContent, vis: !document.getElementById('overOv').classList.contains('hidden') }))
  check(over.over && over.vis && over.head === 'Straße frei!' && /Zeit \d+:\d\d/.test(over.txt), `Sieg: „${over.head}“ ${over.txt}`)
  // Nochmal → frisches Spiel (ein HUD, Ziele wieder offen), Pause-Knopf, Fotomodus (F) blendet HUD + Marker aus
  await page.click('#againBtn'); await page.waitForFunction(() => window.__hub.game() && !window.__hub.game().g.over && window.__hub.game().player()); await steps(page, 3)
  const again = await page.evaluate(() => ({ info: window.__hub.game().g.info, huds: document.querySelectorAll('.foot-hud').length, en: window.__hub.game().g.enemies().length }))
  check(/^Abschnitt 1\/3/.test(again.info) && again.huds === 1 && again.en >= 10, `Nochmal: neues Spiel (${JSON.stringify(again)})`)
  await page.click('#pauseBtn'); check(await page.evaluate(() => window.__hub.game().g.paused), 'Pause-Knopf pausiert')
  await page.click('#pauseBtn'); check(await page.evaluate(() => !window.__hub.game().g.paused), 'Pause-Knopf: weiter')
  await page.click('#restartBtn'); await page.waitForTimeout(300); await page.waitForFunction(() => window.__hub.game()?.player()); await steps(page, 2)
  check(await page.evaluate(() => document.querySelectorAll('.foot-hud').length === 1 && window.__hub.game().g.time < 1), 'Neustart-Knopf startet neu')
  await page.keyboard.press('KeyF'); await page.waitForTimeout(200)
  const ph = await page.evaluate(() => ({ on: window.__hub.photo.on, hud: getComputedStyle(document.querySelector('.foot-hud')).display }))
  check(ph.on && ph.hud === 'none', `Fotomodus (F): HUD + Marker weg (${JSON.stringify(ph)})`)
  await page.keyboard.press('Escape')

  // Bild auf Mittel: Straße am Abend, Stilwechsel (Bau-Kit-Meshes behalten geteilte Materialien, keine Fehler)
  await page.evaluate(() => window.__hub.setTier('medium')); await steps(page, 20)
  await page.screenshot({ path: 'dist/shot-haeuserkampf.png' })
  const bild = await page.evaluate(() => ({ stufe: window.__hub.tier(), fx: window.__hub.metrics().effekte }))
  check(bild.stufe === 'medium' && typeof bild.fx === 'string', `Stufe Mittel, Nachbearbeitung läuft (${bild.fx})`)
  for (const st of ['toon', 'lowpoly', 'realistic']) { await page.evaluate(st => window.__hub.game().setStyle(st), st); await steps(page, 2) }
  const mats = await page.evaluate(() => { const set = new Set(); window.__hub.game().g.scene.traverse(o => { if (o.isMesh && o.userData.bauKey) set.add(o.material) }); return set.size })
  check(mats > 10 && mats < 200, `Stilwechsel: Stadt nutzt ${mats} geteilte Materialien`)
})

// Handy: Stick, Blick, Feuer-Knopf
await run('Häuserkampf Handy', { viewport: { width: 844, height: 390 }, isMobile: true, hasTouch: true, deviceScaleFactor: 2 }, '#webgl&q=low', async page => {
  const ui = await page.evaluate(() => ['fire', 'aim', 'jump', 'crouch', 'reload', 'swap', 'nade'].filter(c => document.querySelector('.foot-touch .' + c)))
  check(ui.length === 7, `Handy-Knöpfe da (${ui.join(', ')})`)
  const ptr = (sel, type, x, y, id) => page.evaluate(([sel, type, x, y, id]) => { const el = document.querySelector(sel); const r = el.getBoundingClientRect(); el.dispatchEvent(new PointerEvent(type, { bubbles: true, cancelable: true, pointerId: id, pointerType: 'touch', clientX: r.left + (x ?? r.width / 2), clientY: r.top + (y ?? r.height / 2), isPrimary: id === 1 })) }, [sel, type, x, y, id])
  const p0 = await page.evaluate(() => window.__hub.state().player.p)
  // Stick nach hinten: zurück auf die freie Kreuzung (vorn steht gleich die erste Betonsperre)
  await ptr('.ft-stick', 'pointerdown', 80, 150, 1); await ptr('.ft-stick', 'pointermove', 80, 210, 1); await steps(page, 45); await ptr('.ft-stick', 'pointerup', 80, 210, 1)
  const p1 = await page.evaluate(() => window.__hub.state().player.p)
  check(Math.hypot(p1[0] - p0[0], p1[2] - p0[2]) > 1.5, `Stick: läuft (${f1(Math.hypot(p1[0] - p0[0], p1[2] - p0[2]))} m)`)
  const a0 = await page.evaluate(() => window.__hub.game().weapon().ammo.mag)
  await ptr('.foot-touch .fire', 'pointerdown', null, null, 3); await steps(page, 20); await ptr('.foot-touch .fire', 'pointerup', null, null, 3)
  check(a0 - await page.evaluate(() => window.__hub.game().weapon().ammo.mag) >= 3, 'FEUER-Knopf schießt')
  await page.screenshot({ path: 'dist/shot-haeuserkampf-handy.png' })
})

await browser.close(); srv.close()
console.log(fail ? `\n${fail} FEHLER (Häuserkampf)` : '\nHÄUSERKAMPF GRÜN'); process.exit(fail ? 1 : 0)
