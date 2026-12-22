// Selbsttest Beispielspiel „Häuserkampf“ (runtime 'foot' + Bau-Kit-Stadtviertel + Kampagne) im echten Hub (dist/hub),
// headless (WebGL2/SwiftShader, Stufe Niedrig). Zwei Läufe:
//   Desktop  Missionswahl (6 Karten, Mission 2 gesperrt), Einsatz-HUD, Regler, Haustür, Waffenschrank mit Sperre,
//            Schwierigkeit, Zwischenstand, Freischaltung, Probespiel von Mission 1 (Bot, ohne Bild) mit Budgets,
//            Mission 3 (Frist-Uhr, zwei Ziele zugleich), Pause-Schirm, Neustart, Fotomodus, Bild auf Mittel mit Stilwechsel
//   Handy    Start per Tipp, Knöpfe, Stick, Feuer
// Fotos: dist/shot-haeuserkampf-*.png. Allein: npm run build && node tests/e2e/haeuserkampf.mjs
import { zeige } from '../fixtures/bereiche.mjs'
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

// Budgets auf Stufe Niedrig, endgültig (Etappe 1). Unter SwiftShader ist die Bildrate nicht messbar, darum zählen
// Zeichenaufrufe, Dreiecke und die Schrittzeit; echte Bilder je Sekunde misst der Knopf „Probespiel“ in der App.
//   Mission 1 (Grundstadt)  höchstens 125 % des Bot-Laufs von Straßenrausch (dieselbe Stadt ohne Kampagne:
//                           115 Zeichenaufrufe, 340.705 Dreiecke) – hält den Unterbau schlank.
//   jede Mission            Obergrenze für das, was Missionen obendrauf stellen (Sperren, Trupps, Zünder, anderer
//                           Stadtteil). Höchstwerte aus „npm run bot“ über m1 bis m6: 198 Aufrufe (m4), 449.023 Dreiecke (m5).
// Die Schrittzeit hat mit 8 ms viel Luft (gemessen p95 unter 1 ms).
const MAX_AUFRUFE = 143, MAX_DREIECKE = 425_900, MAX_SCHRITT_P95_MS = 8
const MAX_AUFRUFE_MISSION = 220, MAX_DREIECKE_MISSION = 470_000
const MAX_VERSETZT = 2 // so oft darf sich der Bot in Mission 1 aus einem Hänger versetzen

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
// nach einem Neubau (Mission, Stufe, Zwischenstand): Start-Knopf wieder frei und das neue Spiel steht
const bereit = page => page.waitForFunction(() => !document.getElementById('playBtn').disabled && window.__hub.game()?.player(), null, { timeout: 60000 })
const endeSchirm = (page, titel) => page.waitForFunction(t => document.getElementById('overHead').textContent === t && !document.getElementById('overOv').classList.contains('hidden'), titel, { timeout: 8000 }).catch(() => { })

await run('Häuserkampf Desktop', { viewport: { width: 1280, height: 720 } }, '#webgl&q=low', async page => {
  // ---------- Missionswahl ----------
  const wahl = await page.evaluate(() => ({ karten: [...document.querySelectorAll('#swStart .sw-m-karte')].map(k => ({ name: k.querySelector('.sw-m-name')?.textContent, zu: k.disabled, an: k.classList.contains('sw-m-gewaehlt') })), start: document.getElementById('playBtn').textContent, offen: !document.getElementById('startOv').classList.contains('hidden') }))
  check(wahl.offen && wahl.karten.length === 6 && wahl.karten[0].an && !wahl.karten[0].zu && wahl.karten.slice(1).every(k => k.zu), `Missionswahl: 6 Karten, „${wahl.karten[0]?.name}“ gewählt, Mission 2 bis 6 gesperrt`)
  check(wahl.start === 'Einsatz starten' && await page.isVisible('#playBtn'), 'Start-Knopf „Einsatz starten“ ist im Bild')
  await page.screenshot({ path: 'dist/shot-haeuserkampf-missionen.png' })

  // ---------- Einsatz-HUD ----------
  // Gegner harmlos machen (Treffsicherheit 0), damit der Test nicht vom Zufall abhängt; die Werte kommen unten zurück
  const werk = await page.evaluate(() => { const e = window.__hub.spec().enemies, w = { accuracy: e.accuracy, damage: e.damage }; e.accuracy = 0; e.damage = 0; return w })
  const info = await page.evaluate(() => { const H = window.__hub, a = H.game(), g = a.g; return { title: document.getElementById('gameTitle').textContent, rt: !!a.foot, houses: g.houses.length, en: g.enemies().length, waffen: a.player().weapons.join(','), einsatz: H.spec().einsatz, groups: [...document.querySelectorAll('#tune .tg-name')].map(e => e.textContent) } })
  check(info.title === 'Häuserkampf' && info.rt, `Spiel geladen, Laufzeit Zu Fuß (${info.title})`)
  check(info.houses >= 3 && info.en >= 10 && info.en <= 12, `Stadtviertel: ${info.houses} begehbare Häuser, ${info.en} Gegner in zwei Abschnitten`)
  check(info.einsatz?.id === 'm1' && info.einsatz.stufe === 'normal' && info.waffen === 'gewehr,pistole,granate', `Einsatz m1 auf Stufe normal, Startausrüstung ${info.waffen}`)
  await steps(page, 40)
  const hud = await page.evaluate(() => ({ info: window.__hub.game().g.info, marks: document.querySelectorAll('.fh-mark').length, ziele: document.querySelector('.foot-hud .fh-ziele')?.innerText || '', draw: window.__hub.drawInfo() }))
  check(/^Erste Barrikade/.test(hud.info), `Ziel im HUD (${hud.info})`)
  check(hud.marks >= 1, `Ziel-Markierung sichtbar (${hud.marks})`)
  check(/Abschnitt 1 freikämpfen/.test(hud.ziele) && await page.isVisible('.foot-hud .fh-ziele'), `Zielliste sichtbar (${hud.ziele.replace(/\s+/g, ' ')})`)
  check(hud.draw.calls > 0 && hud.draw.calls <= MAX_AUFRUFE && hud.draw.tris <= MAX_DREIECKE, `Budget am Start: ${hud.draw.calls} Zeichenaufrufe (≤ ${MAX_AUFRUFE}), ${hud.draw.tris} Dreiecke (≤ ${MAX_DREIECKE})`)
  check(['Waffe', 'Aufsätze', 'Spieler', 'Gegner', 'Welt'].every(g => info.groups.includes(g)), `Regler-Gruppen: ${info.groups.join(' · ')}`)
  await page.screenshot({ path: 'dist/shot-haeuserkampf-einsatz.png' })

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
  const inn = await page.evaluate(() => ({ inside: window.__hub.__house.inside, p: window.__hub.state().player.p }))
  check(opened > 1, `Haustür schwingt auf (${f1(opened * 57.3)}°)`)
  check(inn.inside, `Spieler steht im Haus (${inn.p.map(f1).join(', ')})`)
  await page.screenshot({ path: 'dist/shot-haeuserkampf-innen.png' })

  // Werkstatt passt sich dem Ego-Shooter an: Maus-Zeilen statt Kamera-Abstand/Motor, Tasten mit Waffen-Belegung
  const caps = await page.evaluate(() => ({ sens: !!document.querySelector('#pv-spiel .trow[data-key="sens"]'), inv: !!document.querySelector('#pv-spiel .trow[data-key="invertY"]'), dist: !!document.querySelector('#pv-spiel .trow[data-key="camDist"]'), motor: !!document.querySelector('#pv-spiel .trow[data-key="engine"]'), keys: [...document.querySelectorAll('#keymap .krow .tl-t')].map(e => e.textContent) }))
  check(caps.sens && caps.inv && !caps.dist && !caps.motor && ['Nachladen', 'Granate', 'Feuermodus', 'Schießen'].every(k => caps.keys.includes(k)), `Shooter-Werkstatt: Maus-Zeilen, Waffen-Tasten (${caps.keys.length} Tasten)`)
  await zeige(page, 'tab-spiel'); await page.fill('.trow[data-key="sens"] input.num', '150'); await page.press('.trow[data-key="sens"] input.num', 'Enter'); await zeige(page, 'tab-werte')
  check(await page.evaluate(() => window.__hub.prefs().sens) === 1.5, 'Maus-Empfindlichkeit geht ans Kit')
  await zeige(page, 'tab-spiel'); await page.dblclick('.trow[data-key="sens"] .field'); await zeige(page, 'tab-werte')

  // Regler über die Leiste: Schaden 23 → 60, wirkt sofort (Gewehr ab Werk mit Griff, ohne Schalldämpfer); danach zurück
  const num = '.trow[data-key="weapons.gewehr.dmg"] input.num'
  await page.fill(num, '60'); await page.press(num, 'Enter'); await steps(page, 1)
  const dmg = await page.evaluate(() => window.__hub.game().weapon().dmg)
  check(Math.round(dmg) === 60, `Regler „Schaden“ wirkt live (${f1(dmg)})`)
  await page.fill(num, '23'); await page.press(num, 'Enter')
  await page.evaluate(w => Object.assign(window.__hub.spec().enemies, w), werk)

  // Waffenschrank (Taste E): die MP steht gesperrt da und nennt, was sie freischaltet. Steht hier am Ende des Blocks,
  // weil das Schließen die Maus fängt und Klicks in die Werkstatt danach nicht mehr ankämen (der Neubau gibt sie frei).
  await page.evaluate(() => document.activeElement?.blur()) // sonst tippt E noch ins Zahlenfeld des Reglers
  await page.keyboard.press('KeyE'); await page.waitForTimeout(100)
  const schrank = await page.evaluate(() => [...document.querySelectorAll('.fh-schrank:not([hidden]) .fs-w.zu')].map(e => e.textContent))
  check(schrank.some(t => /^Maschinenpistole.*nach Mission 1$/.test(t)) && schrank.length === 6, `Waffenschrank: MP gesperrt „nach Mission 1“, ${schrank.length} von 9 Waffen gesperrt`)
  await page.keyboard.press('KeyE'); await page.waitForTimeout(100)
  check(!(await page.isVisible('.fh-schrank')), 'Waffenschrank schließt mit E')

  // Schildträger: von vorn fängt der Schild die Kugel, von hinten trifft sie; genug Treffer zerbrechen ihn
  const schild = await page.evaluate(() => {
    const H = window.__hub, a = H.game(), g = a.g, p = g.player, xs = g.city.strassen.filter(s => s.a[0] === s.b[0]).map(s => s.a[0]), zs = g.city.strassen.filter(s => s.a[1] === s.b[1]).map(s => s.a[1])
    const x = xs[xs.length >> 1], z = zs[zs.length >> 1], leben = p.hp; p.hp = 1e6
    for (const e of [...g.enemies()]) g.damage(e, 1e6)
    const schuss = yaw => {
      for (const e of [...g.enemies()]) g.damage(e, 1e6)
      g.teleport({ x, z: z + 4, yaw: 0 }); const e = g.spawnEnemy({ pos: [x, z - 2], typ: 'schild', hold: true, yaw }); H.stepFrames(2, {}, { draw: false })
      const v = [e.hp, e.schildHp]; e.fireCd = 9; a.aimAt(e.pos.x, e.pos.y + 1.15, e.pos.z); p.fireCd = 0; H.stepFrames(1, { fire: true, ads: true }, { draw: false }); H.stepFrames(1, {}, { draw: false })
      const r = [v[0] - e.hp, v[1] - e.schildHp]; g.damage(e, 1e6); H.stepFrames(14, {}, { draw: false }); return r
    }
    const r = { vorn: schuss(0), hinten: schuss(180), name: '' }; p.hp = leben; return r
  })
  check(schild.vorn[0] === 0 && schild.vorn[1] > 0 && schild.hinten[0] > 0 && schild.hinten[1] === 0, `Schildträger: von vorn ${schild.vorn.map(f1).join(' / ')}, von hinten ${schild.hinten.map(f1).join(' / ')} (Leben / Schild)`)

  // ---------- Schwierigkeit, Zwischenstand, Freischaltung ----------
  // Stufe „schwer“ ändert die Truppgröße und rules.difficulty, aber keine Zahl im Spec
  await page.evaluate(() => window.__hub.neustart({ mission: 'm1', stufe: 'schwer' })); await bereit(page); await steps(page, 5)
  const schwer = await page.evaluate(() => { const H = window.__hub, g = H.game().g; return { stufe: g.schwierigkeit, diff: H.spec().rules.difficulty, dmg: H.spec().enemies.damage, en: g.enemies().length, besprechung: !document.getElementById('startOv').classList.contains('hidden') } })
  check(schwer.stufe === 'schwer' && schwer.diff === 'schwer' && schwer.dmg === werk.damage && schwer.en === 12, `Stufe schwer: g.schwierigkeit ${schwer.stufe}, Schaden im Spec unverändert ${schwer.dmg}, ${schwer.en} Gegner`)

  // Erstes Ziel erfüllen → Zwischenstand; „Ab Checkpoint“ baut nur noch den zweiten Abschnitt auf
  const cp = await page.evaluate(async () => {
    const H = window.__hub, g = H.game().g
    g.teleport({ x: g.player.pos.x, z: g.player.pos.z - 30 }); H.stepFrames(2)
    const ok = g.einsatz.mission.erfuelle('abschnitt1'); H.stepFrames(2)
    const stand = H.state().mission, ort = [g.player.pos.x, g.player.pos.z]
    await H.shell.neustart(null, { checkpoint: stand }); H.stepFrames(5)
    const g2 = H.game().g
    return { ok, gesichert: !!stand?.checkpoint, ziele: g2.einsatz.mission.ziele().map(z => z.status).join(','), en: g2.enemies().length, weit: Math.hypot(g2.player.pos.x - ort[0], g2.player.pos.z - ort[1]), fehler: H.errors().length }
  })
  check(cp.ok && cp.gesichert && cp.ziele === 'geschafft,aktiv,offen,offen' && cp.en === 6 && cp.weit < 1 && !cp.fehler, `Ab Checkpoint: Ziele ${cp.ziele}, ${cp.en} Gegner im zweiten Abschnitt, Spieler ${f1(cp.weit)} m vom Zwischenstand`)

  // Rest erfüllen → Sieg: Mission 2 offen, MP und Rotpunkt frei, alles im Speicher
  await page.evaluate(() => { const H = window.__hub, m = H.game().g.einsatz.mission; for (const id of ['abschnitt2', 'konter', 'sammeln']) { m.erfuelle(id); H.stepFrames(2) } })
  await endeSchirm(page, 'Einsatz geschafft'); await page.waitForTimeout(700) // Sterne fallen nacheinander ein
  const sieg = await page.evaluate(() => {
    const H = window.__hub, f = H.shell.fortschritt
    let save = null; try { save = localStorage.getItem('spielwerk-save:haeuserkampf') } catch { }
    return { head: document.getElementById('overHead').textContent, txt: document.getElementById('overTxt').textContent, sterne: document.querySelectorAll('#swEnde .sw-m-stern.sw-m-an').length, neu: document.querySelector('#swEnde .sw-m-neu')?.textContent || '', naechste: !!document.querySelector('#swEnde [data-f="naechste"]'), m2: f.offen('m2'), m3: f.offen('m3'), mp: f.frei('waffe:mp'), rotpunkt: f.frei('aufsatz:rotpunkt'), mg: f.frei('waffe:mg'), save: !!save && /m1/.test(save), ergebnis: H.game().g.ergebnis }
  })
  check(sieg.head === 'Einsatz geschafft' && /Zeit \d+:\d\d/.test(sieg.txt) && sieg.ergebnis?.geschafft, `Sieg: „${sieg.head}“ ${sieg.txt}`)
  check(sieg.sterne >= 1 && /Maschinenpistole/.test(sieg.neu) && /Rotpunkt/.test(sieg.neu) && sieg.naechste, `Abschluss: ${sieg.sterne} Sterne, ${sieg.neu.replace(/\s+/g, ' ').trim()}, Knopf „Nächste Mission“`)
  check(sieg.m2 && !sieg.m3 && sieg.mp && sieg.rotpunkt && !sieg.mg && sieg.save, 'Speicher: Mission 2 offen, MP und Rotpunkt frei, MG und Mission 3 noch gesperrt')
  await page.screenshot({ path: 'dist/shot-haeuserkampf-abschluss.png' })

  // ---------- Probespiel: der Bot spielt Mission 1 ohne Bild durch ----------
  const bot = await page.evaluate(async () => { const H = window.__hub, vorher = H.shell.fortschritt.mission('m1'); const r = await H.probespiel({ mission: 'm1', stufe: 'normal', gott: true }); H.stepFrames(1); return { ...r, draw: H.drawInfo(), gleich: JSON.stringify(vorher) === JSON.stringify(H.shell.fortschritt.mission('m1')) } })
  check(bot.grund === 'sieg' && bot.ok && bot.fehler.length === 0, `Probespiel Mission 1: ${bot.grund} nach ${Math.round(bot.simSek)} s Spielzeit, ${bot.fehler.length} Fehler ${bot.ok ? '' : bot.stelle || ''} ${bot.fehler.map(f => f.msg).join(' | ').slice(0, 300)}`)
  check(bot.versetzt <= MAX_VERSETZT, `Probespiel: ${bot.versetzt}-mal versetzt (≤ ${MAX_VERSETZT})`)
  check(bot.schrittMs.p95 <= MAX_SCHRITT_P95_MS, `Schrittzeit p95 ${bot.schrittMs.p95.toFixed(2)} ms (≤ ${MAX_SCHRITT_P95_MS})`)
  check(bot.draw.calls > 0 && bot.draw.calls <= MAX_AUFRUFE && bot.draw.tris <= MAX_DREIECKE, `Budget am Ende: ${bot.draw.calls} Zeichenaufrufe (≤ ${MAX_AUFRUFE}), ${bot.draw.tris} Dreiecke (≤ ${MAX_DREIECKE})`)
  check(bot.gleich, 'Probespiel lässt den Spielstand unberührt')
  await endeSchirm(page, 'Einsatz geschafft')
  const ende = await page.evaluate(() => ({ head: document.getElementById('overHead').textContent, txt: document.getElementById('overTxt').textContent, sterne: document.querySelectorAll('#swEnde .sw-m-stern.sw-m-an').length }))
  check(ende.head === 'Einsatz geschafft' && /Zeit \d+:\d\d/.test(ende.txt) && ende.sterne >= 1, `Abschluss nach dem Probespiel: „${ende.head}“ ${ende.txt}, ${ende.sterne} Sterne`)

  // Zurück zur Missionswahl: Mission 2 ist jetzt wählbar, Mission 1 trägt ihre Sterne; der Fotomodus blendet das Menü aus
  await page.click('#swEnde [data-f="menue"]'); await page.waitForTimeout(100); await bereit(page)
  const danach = await page.evaluate(() => [...document.querySelectorAll('#swStart .sw-m-karte')].map(k => ({ zu: k.disabled, sterne: k.querySelectorAll('.sw-m-stern.sw-m-an').length })))
  check(danach.length === 6 && !danach[1].zu && danach[2].zu && danach[0].sterne >= 1, `Missionswahl danach: Mission 2 offen, Mission 1 mit ${danach[0]?.sterne} Sternen`)
  await page.evaluate(() => window.__hub.photo.enter()); await page.waitForTimeout(200)
  check(!(await page.isVisible('#swStart .sw-m-missionen')), 'Fotomodus blendet die Missionswahl aus')
  await page.evaluate(() => window.__hub.photo.exit()); await page.waitForTimeout(100)

  // ---------- Mission 3 „Zünder“: Frist-Uhr, zwei Ziele zugleich, Welt aus dem Missions-Patch ----------
  // neustart prüft die Sperre nicht (die liegt nur im Menü); stepFrames blendet die Einsatzbesprechung aus
  await page.evaluate(() => window.__hub.neustart({ mission: 'm3' })); await bereit(page); await steps(page, 40)
  const m3 = await page.evaluate(() => { const H = window.__hub, g = H.game().g, w = H.spec().world, uhr = () => document.querySelector('.foot-hud .fh-timer')?.textContent || '', uhr0 = uhr(); H.stepFrames(90); return { einsatz: H.spec().einsatz?.id, zeit: w.zeit, seed: w.viertel.seed, uhr0, uhr: uhr(), marks: document.querySelectorAll('.fh-mark').length, ziele: g.einsatz.mission.ziele().map(z => z.status).join(','), draw: H.drawInfo(), fehler: H.errors().length } })
  check(m3.einsatz === 'm3' && m3.zeit === 'tag' && m3.seed === 7, `Mission 3 geladen: Einsatz ${m3.einsatz}, Welt aus dem Patch (${m3.zeit}, Stadtteil ${m3.seed})`)
  check(m3.uhr0 === '4:00' && /^3:5\d$/.test(m3.uhr) && await page.isVisible('.foot-hud .fh-timer'), `Mission 3: Frist-Uhr sichtbar und läuft (${m3.uhr0} → ${m3.uhr})`)
  check(m3.marks === 2 && m3.ziele === 'aktiv,aktiv', `Mission 3: ${m3.marks} Ziel-Marker, beide Zünder zugleich offen (${m3.ziele})`)
  check(m3.draw.calls > 0 && m3.draw.calls <= MAX_AUFRUFE_MISSION && m3.draw.tris <= MAX_DREIECKE_MISSION && m3.fehler === 0, `Mission 3 Budget am Start: ${m3.draw.calls} Zeichenaufrufe (≤ ${MAX_AUFRUFE_MISSION}), ${m3.draw.tris} Dreiecke (≤ ${MAX_DREIECKE_MISSION}), ${m3.fehler} Fehler`)
  await page.screenshot({ path: 'dist/shot-haeuserkampf-m3.png' })
  await page.evaluate(() => window.__hub.neustart({ mission: 'm1' })); await bereit(page)

  // ---------- Pause-Schirm, Neustart, Fotomodus ----------
  // Unter Pointer-Lock erreicht ein echter Klick den Knopf nicht, darum per click() ausgelöst
  await steps(page, 3)
  await page.evaluate(() => document.getElementById('pauseBtn').click()); await page.waitForTimeout(150)
  const pause = await page.evaluate(() => ({ paused: window.__hub.game().g.paused, ziele: document.querySelector('#swPause .sw-m-ziele')?.textContent || '' }))
  check(await page.isVisible('#swPause .sw-m-pause') && pause.paused && /Abschnitt 1 freikämpfen/.test(pause.ziele), `Pause-Knopf zeigt den Pause-Schirm mit den Zielen (${pause.ziele.slice(0, 60)})`)
  await page.screenshot({ path: 'dist/shot-haeuserkampf-pause.png' })
  await page.mouse.click(1260, 700); await page.waitForTimeout(100) // Klick neben die Tafel: der Schirm fängt ihn ab
  check(await page.isVisible('#swPause .sw-m-pause') && await page.evaluate(() => window.__hub.game().g.paused), 'Klick neben die Tafel: Pause bleibt')
  await page.click('#swPause [data-f="weiter"]'); await page.waitForTimeout(200)
  check(!(await page.isVisible('#swPause')) && await page.evaluate(() => !window.__hub.game().g.paused), '„Weiter“ schließt den Pause-Schirm')
  await page.evaluate(() => document.getElementById('restartBtn').click()); await page.waitForTimeout(300) // „Weiter“ hat die Maus gefangen; await bereit(page); await steps(page, 2)
  check(await page.evaluate(() => document.querySelectorAll('.foot-hud').length === 1 && window.__hub.game().g.time < 1 && /^Erste Barrikade/.test(window.__hub.game().g.info)), 'Neustart-Knopf startet den Einsatz neu, genau ein HUD')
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
  check(await page.evaluate(() => window.__hub.errors().length) === 0, 'keine Fehler in den Hooks des Spiels')
})

// Handy: Start per Tipp, Stick, Blick, Feuer-Knopf
await run('Häuserkampf Handy', { viewport: { width: 844, height: 390 }, isMobile: true, hasTouch: true, deviceScaleFactor: 2 }, '#webgl&q=low', async page => {
  await page.tap('#playBtn'); await page.waitForTimeout(150)
  const los = await page.evaluate(() => ({ laeuft: window.__hub.shell.laeuft(), zu: document.getElementById('startOv').classList.contains('hidden') }))
  check(los.laeuft && los.zu, 'Tipp auf „Einsatz starten“ startet den Einsatz')
  await steps(page, 2)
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

// Straßenrausch nutzt street(true, { kampagne }) aus Häuserkampf: Kampagne lädt, Mission 1 läuft, fünf schnelle
// Abschüsse erfüllen das Nebenziel Combo ×5 (rausch() in games/haeuserkampf/strasse.js)
if (!process.env.ONLY || /Straßenrausch/.test(process.env.ONLY)) {
  const ctx = await browser.newContext({ viewport: { width: 1280, height: 720 } }); const page = await ctx.newPage()
  await page.addInitScript(() => { try { localStorage.setItem('spielwerk-spiel', 'strassenrausch'); localStorage.setItem('spielwerk-gpu-hinweis', '"aus"') } catch { } })
  const errors = []; page.on('pageerror', e => errors.push(String(e)))
  await page.route('https://fonts.googleapis.com/**', r => r.abort())
  await page.goto(url + '#webgl&q=low')
  try { await page.waitForFunction(() => window.__hub?.ready || window.__hub?.error, null, { timeout: 120000 }) } catch { }
  const err = await page.evaluate(() => window.__hub?.error)
  check(!err, `Straßenrausch: startet ohne Fehler ${err ? err.slice(0, 300) : ''}`)
  if (!err) {
    await page.evaluate(() => { window.__hub.manual = true })
    const karten = await page.evaluate(() => [...document.querySelectorAll('#swStart .sw-m-karte .sw-m-name')].map(k => k.textContent))
    check(karten.join(',') === 'Vorstoß,Kreuzung halten,Gegenangriff', `Straßenrausch: Missionswahl ${karten.join(', ')}`)
    await page.evaluate(() => window.__hub.neustart({ mission: 's1' })); await bereit(page); await steps(page, 5)
    const lauf = await page.evaluate(() => {
      const H = window.__hub, g = H.game().g, vorher = g.einsatz.mission.ziele().map(z => z.id + ':' + z.status).join(',')
      for (const e of g.enemies().slice(0, 5)) g.damage(e, 1e4)
      H.stepFrames(3)
      const combo = g.einsatz.mission.ziele().find(z => z.id === 'combo').status
      return { titel: H.spec().title, vorher, combo, fehler: H.errors().length }
    })
    check(lauf.titel === 'Straßenrausch' && lauf.vorher === 'combo:aktiv,a1:aktiv,a2:offen,a3:offen,ende:offen', `Straßenrausch s1: Ziele ${lauf.vorher}`)
    check(lauf.combo === 'geschafft' && lauf.fehler === 0, `Straßenrausch: fünf schnelle Abschüsse → Nebenziel Combo ×5 ${lauf.combo}`)
  }
  check(errors.length === 0, `Straßenrausch: keine Seitenfehler ${errors.slice(0, 3).join(' | ').slice(0, 400)}`)
  await ctx.close()
}

await browser.close(); srv.close()
console.log(fail ? `\n${fail} FEHLER (Häuserkampf)` : '\nHÄUSERKAMPF GRÜN'); process.exit(fail ? 1 : 0)
