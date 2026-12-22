// Selbsttest Zu-Fuß-Kit (runtime: 'foot'): echter Hub mit einem kleinen Test-Spiel (flacher Boden + Kisten + Treppe),
// headless (WebGL2/SwiftShader). Laufen, springen, ducken, Treppe, schießen, nachladen, Waffe wechseln, Gegner besiegen,
// Aufsätze per Regler, Kollision für Bau-Teile, Stil/Stufe, Handy-Knöpfe, Fotomodus. Fotos: dist/shot-foot-*.png
// Der Hub wird hier mit einem Test-Eintrag gebaut (dist/foot-test), src/hub bleibt unverändert.
import { createServer } from 'node:http'
import { readFileSync, existsSync, mkdirSync, writeFileSync, rmSync } from 'node:fs'
import { join, extname, resolve } from 'node:path'
import { createRequire } from 'node:module'
import * as esbuild from 'esbuild'
const require = createRequire(import.meta.url)
const { chromium } = require('playwright')

const OUT = 'dist/foot-test'
// ---------- Test-Spiel ----------
const SPEC = `
import { footSetup } from ${JSON.stringify(resolve('src/kit/foot/data.js'))}
const base = footSetup({ main: 'gewehr' })
export default {
  title: 'Fuß-Test', pitch: 'Testplatz für das Zu-Fuß-Kit', style: 'realistic', quality: 'low', ...base,
  player: { ...base.player, spawn: [0, 10], yaw: 0, regen: 0 },
  enemies: { ...base.enemies, accuracy: 0, damage: 1, drop: 0, place: [{ pos: [0, -8], yaw: 0, hold: true }] },
  rules: { mode: 'free' },
  world: { size: 40, seed: 3, ground: 'lib:beton_roh', cover: 0,
    light: { elevation: 34, azimuth: 150, color: 0xfff0dc, intensity: 3.4 },
    blocks: [
      { pos: [3.5, 1], size: [2.4, 1.15, 0.6], mat: 'lib:beton_glatt' },
      { pos: [-4, 2], size: [1.2, 1.2, 1.2], mat: 'crate' }, { pos: [-4, 2], y: 1.8, size: [1.2, 1.2, 1.2], yaw: 20, mat: 'crate', cover: false },
      { pos: [-8, -3], size: [6, 2.6, 2.4], mat: 'lib:wellblech' },
      { type: 'stairs', pos: [10, 8], yaw: 180, steps: 7, rise: 0.18, run: 0.32, width: 2, mat: 'lib:beton_roh' },
      { pos: [10, 5], size: [2, 1.26, 2], mat: 'lib:beton_roh', cover: false },
    ] },
}`
// Rezept-Beispiel (docs/rezepte/ego-shooter.md): Viertel + Wellen, ohne player.spawn/enemies.spawns, ohne teleport
const SPEC_STADT = `
import { footSetup } from ${JSON.stringify(resolve('src/kit/foot/data.js'))}
const base = footSetup({ main: 'gewehr', weapons: ['gewehr', 'pistole', 'schrotflinte', 'granate'], on: ['griff'] })
export default { title: 'Straßenkampf', pitch: 'Rezept-Test', style: 'realistic', quality: 'low', ...base,
  enemies: { ...base.enemies, accuracy: 0, damage: 0, waves: { count: '2+wave', max: 8 } },
  world: { zeit: 'abend', ground: { texture: 'lib:asphalt_alt', tile: 4 }, viertel: { seed: 3, bloecke: [3, 3], begehbar: 0.3, maxBegehbar: 6 } } }`
// Ein einzelnes Haus bei Nacht (world.haeuser ohne Viertel), Wellen
const SPEC_HAUS = `
import { footSetup } from ${JSON.stringify(resolve('src/kit/foot/data.js'))}
const base = footSetup({ main: 'pistole' })
export default { title: 'Ein Haus', pitch: 'Haus-Test', style: 'realistic', quality: 'low', ...base,
  enemies: { ...base.enemies, accuracy: 0, damage: 0, waves: { count: 2, max: 2 } },
  world: { zeit: 'nacht', ground: 'lib:gras_kurz', haeuser: [{ seed: 2, x: 0, z: 0, yaw: 0, etagen: 2 }] } }`
// Hub-Quelle beim Bauen anpassen: Test-Spiel eintragen, Laufzeit 'foot' laden (falls main.js das noch nicht kann)
const patch = {
  name: 'foot-test', setup(b) {
    b.onResolve({ filter: /^three$/ }, () => ({ path: resolve('node_modules/three/build/three.webgpu.js') }))
    b.onResolve({ filter: /^foot-test-spec(-\w+)?$/ }, a => ({ path: a.path, namespace: 'foot-test' }))
    // Studio-Projektliste des Hubs (tools/build.mjs liefert sie sonst): hier die drei Test-Spiele als „Meine Projekte“,
    // damit die Bibliothek (home.js) für sie kein Titelbild und keinen Baukasten-Eintrag verlangt
    b.onResolve({ filter: /^studio:projects$/ }, () => ({ path: 'projects', namespace: 'foot-test-studio' }))
    b.onLoad({ filter: /.*/, namespace: 'foot-test-studio' }, () => ({ contents: "export default { 'fuss-test': { title: 'Fuß-Test', load: () => import('foot-test-spec') }, 'fuss-stadt': { title: 'Straßenkampf', load: () => import('foot-test-spec-stadt') }, 'fuss-haus': { title: 'Ein Haus', load: () => import('foot-test-spec-haus') } }", loader: 'js', resolveDir: resolve('.') }))
    b.onLoad({ filter: /.*/, namespace: 'foot-test' }, a => ({ contents: { 'foot-test-spec': SPEC, 'foot-test-spec-stadt': SPEC_STADT, 'foot-test-spec-haus': SPEC_HAUS }[a.path], loader: 'js', resolveDir: resolve('.') }))
    b.onLoad({ filter: /src[\\/]hub[\\/]main\.js$/ }, a => {
      let s = readFileSync(a.path, 'utf8')
      s = s.replace(/const GAMES = \{/, "import __fussTest from 'foot-test-spec'\nimport __fussStadt from 'foot-test-spec-stadt'\nimport __fussHaus from 'foot-test-spec-haus'\nconst GAMES = { 'fuss-test': __fussTest, 'fuss-stadt': __fussStadt, 'fuss-haus': __fussHaus, ")
      if (!/foot\/index\.js/.test(s)) s = s.replace(/game\.runtime === 'moto' \?/, "game.runtime === 'foot' ? import('../kit/foot/index.js').then(m => m.runFoot) : game.runtime === 'moto' ?")
      if (!/fuss-test/.test(s) || !/foot\/index\.js/.test(s)) throw new Error('main.js ließ sich für den Test nicht anpassen')
      return { contents: s, loader: 'js' }
    })
  },
}
rmSync(OUT, { recursive: true, force: true }); mkdirSync(OUT, { recursive: true })
const r = await esbuild.build({ entryPoints: { hub: 'src/hub/main.js' }, bundle: true, splitting: true, format: 'esm', target: 'es2022', outdir: OUT, entryNames: '[name]', chunkNames: 'chunk.[hash]', logLevel: 'warning', plugins: [patch] })
if (r.errors.length) process.exit(1)
writeFileSync(join(OUT, 'index.html'), readFileSync('src/hub/index.html', 'utf8').replace('__MAIN__', './hub.js'))
writeFileSync(join(OUT, 'hub.css'), readFileSync('src/hub/hub.css', 'utf8'))

const types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.jpg': 'image/jpeg', '.json': 'application/json', '.hdr': 'application/octet-stream' }
// Erst dist/foot-test, dann dist/hub (Textur-Bibliothek kommt aus dem normalen Bau)
const srv = createServer((q, s) => {
  const p = decodeURIComponent(q.url.split('?')[0].split('#')[0]).replace(/^\/$/, '/index.html')
  const f = [join(OUT, p), join('dist/hub', p)].find(existsSync)
  if (!f) { s.writeHead(404); return s.end() }
  s.writeHead(200, { 'content-type': types[extname(f)] || 'application/octet-stream' }); s.end(readFileSync(f))
}).listen(0)
const url = `http://127.0.0.1:${srv.address().port}/index.html`
const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] })
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const f1 = n => Number(n).toFixed(1)

async function run(name, opts, hash, fn, { live = false, game = 'fuss-test' } = {}) {
  if (process.env.ONLY && !new RegExp(process.env.ONLY).test(name)) return
  const ctx = await browser.newContext(opts); const page = await ctx.newPage()
  await page.addInitScript(game => { try { localStorage.setItem('spielwerk-spiel', game); localStorage.setItem('spielwerk-gpu-hinweis', '"aus"') } catch { } }, game)
  const errors = []; page.on('pageerror', e => errors.push(String(e))); page.on('console', m => { if (m.type() === 'error') errors.push(m.text()) })
  await page.route('https://fonts.googleapis.com/**', r => r.abort())
  await page.goto(url + hash)
  try { await page.waitForFunction(() => window.__hub?.ready || window.__hub?.error, null, { timeout: 90000 }) } catch { }
  const err = await page.evaluate(() => window.__hub?.error)
  check(!err, `${name}: startet ohne Fehler ${err ? err.slice(0, 300) : ''}`)
  if (!err) { if (!live) await page.evaluate(() => { window.__hub.manual = true }); await fn(page) }
  const left = errors.filter(e => !/fonts|ERR_FAILED|pointer ?lock/i.test(e))
  check(left.length === 0, `${name}: keine Seitenfehler ${left.slice(0, 3).join(' | ').slice(0, 400)}`)
  await ctx.close()
}
const st = page => page.evaluate(() => window.__hub.state().player)
const steps = (page, n, inp = {}) => page.evaluate(([n, inp]) => window.__hub.stepFrames(n, inp), [n, inp])

await run('Zu Fuß Desktop', { viewport: { width: 1280, height: 720 } }, '#webgl&q=low', async page => {
  const info = await page.evaluate(() => { const a = window.__hub.game(); return { cams: a.cameras, w: a.weapon().id, en: a.g.enemies().length, foot: !!a.foot?.addCollider, hud: !!document.querySelector('.foot-hud'), ammo: document.querySelector('.fh-ammo .n')?.textContent } })
  check(info.cams.join() === 'ego' && info.w === 'gewehr' && info.en === 1 && info.foot && info.hud, `Spiel läuft: Ego, Sturmgewehr, 1 Gegner, HUD, foot.addCollider (${JSON.stringify(info)})`)
  check(/^30\s*\/\s*150$/.test(info.ammo || ''), `Munitionsanzeige „30 / 150“ (${info.ammo})`)
  // Regler aus footSetup stehen in der linken Spalte (Waffe, Aufsätze, Spieler, Gegner)
  const groups = await page.evaluate(() => [...document.querySelectorAll('#tune .tgroup')].map(s => s.textContent))
  check(['Waffe', 'Aufsätze', 'Spieler'].every(g => groups.some(t => t.includes(g))) && groups.some(t => t.includes('Griff')), `Regler: Waffe · Aufsätze · Spieler (${groups.length} Gruppen)`)

  // Laufen
  const p0 = await st(page)
  await steps(page, 60, { moveY: 1 })
  const p1 = await st(page)
  const walked = p0.p[2] - p1.p[2]
  check(walked > 2.5 && walked < 6, `läuft vorwärts (${f1(walked)} m in 1 s)`)
  await steps(page, 60, { moveY: 1, sprint: true })
  const p2 = await st(page)
  check(p1.p[2] - p2.p[2] > walked * 1.3, `sprintet schneller (${f1(p1.p[2] - p2.p[2])} m in 1 s)`)
  // Springen
  await steps(page, 1, { jump: true }); await steps(page, 14)
  const pj = await st(page)
  check(pj.p[1] - p2.p[1] > 0.5 && !pj.grounded, `springt (${f1(pj.p[1] - p2.p[1])} m hoch)`)
  await steps(page, 60)
  const pl = await st(page)
  check(pl.grounded && Math.abs(pl.p[1] - p2.p[1]) < 0.05, `landet wieder (y ${pl.p[1].toFixed(2)})`)
  // Ducken
  await steps(page, 20, { crouch: true })
  const pc = await st(page); check(pc.crouch, 'duckt sich')
  await steps(page, 20)
  check(!(await st(page)).crouch, 'steht wieder auf')

  // Treppe hoch auf das Podest (Treppe läuft von z=8 Richtung −z zum Podest bei z=5)
  await page.evaluate(() => { const a = window.__hub.game(), p = a.player(); p.body.setTranslation({ x: 10, y: 1.0, z: 11 }, true); p.pos.set(10, 0.1, 11); p.vel.set(0, 0, 0); p.yaw = 0; p.pitch = 0 })
  await steps(page, 2)
  await steps(page, 100, { moveY: 1 })
  const ps = await st(page)
  check(ps.p[1] > 1.0 && ps.p[2] < 7, `Treppe hoch (Höhe ${ps.p[1].toFixed(2)} m, z ${f1(ps.p[2])})`)
  await page.evaluate(() => { const p = window.__hub.game().player(); p.body.setTranslation({ x: 0, y: 1.0, z: 6 }, true); p.pos.set(0, 0.1, 6); p.vel.set(0, 0, 0) })
  await steps(page, 30)

  // Schießen (Gewehr, Dauerfeuer) – in die Luft, Gegner bleibt
  await page.evaluate(() => window.__hub.game().aimAt(6, 4, 0))
  const a0 = await page.evaluate(() => window.__hub.game().weapon().ammo)
  await steps(page, 60, { fire: true }); await steps(page, 2)
  const a1 = await page.evaluate(() => window.__hub.game().weapon().ammo)
  check(a0.mag - a1.mag >= 10 && a0.mag - a1.mag <= 13, `Dauerfeuer: ${a0.mag - a1.mag} Schuss in 1 s (680/min)`)
  // Nachladen
  await steps(page, 1, { reload: true })
  const rl = await page.evaluate(() => window.__hub.game().player().reloadT)
  check(rl > 1, `Nachladen startet (${f1(rl)} s)`)
  await steps(page, 140)
  const a2 = await page.evaluate(() => window.__hub.game().weapon().ammo)
  check(a2.mag === 30 && a2.reserve === a1.reserve - (30 - a1.mag), `nachgeladen: ${a2.mag} / ${a2.reserve}`)
  // Waffe wechseln (Taste 1 = Pistole) + Einzelfeuer
  await steps(page, 1, { weapon: 'pistole' }); await steps(page, 40)
  const w1 = await page.evaluate(() => window.__hub.game().weapon())
  check(w1.id === 'pistole', `Wechsel auf Pistole (${w1.id})`)
  await steps(page, 20, { fire: true }); await steps(page, 2)
  const w2 = await page.evaluate(() => window.__hub.game().weapon())
  check(w1.ammo.mag - w2.ammo.mag === 1, `Pistole schießt einzeln (${w1.ammo.mag - w2.ammo.mag} Schuss bei gehaltener Taste)`)
  // Zielen (ADS): Sichtfeld wird enger
  await steps(page, 30, { aim: true })
  const ads = await page.evaluate(() => ({ ads: window.__hub.state().player.ads }))
  check(ads.ads > 0.95, `Zielen mit rechter Maus (ADS ${ads.ads.toFixed(2)})`)
  await steps(page, 20)

  // Granate: Wurfbahn beim Halten, Wurf beim Loslassen
  await steps(page, 1, { weapon: 'granate' }); await steps(page, 40)
  await steps(page, 10, { fire: true })
  const arc = await page.evaluate(() => window.__hub.game().player().nadeHeld)
  check(arc, 'Granate gehalten (Wurfbahn sichtbar)')
  const n0 = await page.evaluate(() => window.__hub.game().weapon().ammo)
  await steps(page, 2)
  const n1 = await page.evaluate(() => window.__hub.game().weapon().ammo)
  check(n0.mag + n0.reserve - (n1.mag + n1.reserve) === 1, `Granate geworfen (${n1.mag + n1.reserve} übrig)`)
  await steps(page, 180)

  // Aufsätze per Regler: Griff an → weniger Rückstoß, Schalldämpfer → leiser; Waffe neu aufgebaut
  await steps(page, 1, { weapon: 'gewehr' }); await steps(page, 40)
  const k0 = await page.evaluate(() => window.__hub.game().weapon().kick[0])
  await page.evaluate(() => { const s = window.__hub.spec(); s.loadout.gewehr.griff = true; s.loadout.gewehr.schalldaempfer = true; window.__hub.game().retune('loadout.gewehr.griff', true) })
  await steps(page, 2)
  const wk = await page.evaluate(() => { const w = window.__hub.game().weapon(); return { kick: w.kick[0], loud: w.loud, attach: w.attach, hud: document.querySelector('.fh-ammo .a').textContent, gun: window.__hub.game().player() && document.querySelector('.foot-hud') && true } })
  check(wk.kick < k0 * 0.7 && wk.loud < 0.5 && wk.attach.includes('griff'), `Aufsätze wirken: Rückstoß ${(wk.kick / k0 * 100).toFixed(0)} %, Lautstärke ${(wk.loud * 100).toFixed(0)} % (${wk.hud})`)
  // Regler Schaden live
  await page.evaluate(() => { window.__hub.spec().weapons.gewehr.dmg = 60; window.__hub.game().retune('weapons.gewehr.dmg', 60) })
  check(await page.evaluate(() => Math.round(window.__hub.game().weapon().dmg)) === 54, 'Regler Schaden wirkt live (60 × 0,9 Schalldämpfer)')

  // Gegner besiegen: zielen auf den Kopf, schießen bis er fällt
  const kill = await page.evaluate(() => {
    const H = window.__hub, a = H.game(), e = a.g.enemies()[0]
    let n = 0
    for (; n < 240 && e.alive; n++) { a.aimAt(e.pos.x, e.pos.y + (e.crouched ? 1.05 : 1.62), e.pos.z); H.stepFrames(1, { fire: true }) }
    return { dead: !e.alive, n, score: a.g.score, left: a.g.enemies().length, feed: document.querySelector('.fh-feed')?.textContent || '' }
  })
  check(kill.dead && kill.left === 0 && kill.score > 0, `Gegner besiegt nach ${kill.n} Schritten (Punkte ${kill.score})`)
  check(/Soldat/.test(kill.feed), `Abschussmeldung im HUD (${kill.feed.slice(0, 60)})`)
  await steps(page, 50)
  // Neuen Gegner holen (g.spawnEnemy) und per Hook-Weg Schaden geben
  const sp = await page.evaluate(() => { const a = window.__hub.game(); const e = a.g.spawnEnemy({ pos: [6, -10] }); window.__hub.stepFrames(5); return { n: a.g.enemies().length, hp: e.hp } })
  check(sp.n === 1 && sp.hp > 0, `g.spawnEnemy setzt neuen Soldaten (${sp.n})`)

  // Bau-Kit-Schnittstelle: eigene Box mit solid → Kollision und Boden-Höhe
  const col = await page.evaluate(() => {
    const a = window.__hub.game(), T = a.g.THREE, m = new T.Mesh(new T.BoxGeometry(3, 2, 3)); m.userData.role = 'wall'
    a.g.add(m, { x: -12, z: 12, y: 1, solid: true }); window.__hub.stepFrames(1)
    const y = a.foot.groundY(-12, 12)
    const b = a.foot.addCollider({ x: -12, z: 6, w: 2, h: 0.5, d: 2, mesh: true }); window.__hub.stepFrames(1)
    return { y, y2: a.foot.groundY(-12, 6), ok: !!b.collider }
  })
  check(Math.abs(col.y - 2) < 0.05 && Math.abs(col.y2 - 0.5) < 0.05 && col.ok, `g.add(solid) + foot.addCollider: Kollision (${f1(col.y)} m / ${f1(col.y2)} m)`)

  // Bilder: Realistisch auf Mittel (Waffe, HUD, Gegner)
  await page.evaluate(() => { const a = window.__hub.game(); a.g.spawnEnemy({ pos: [1.5, -2], yaw: 180 }); window.__hub.setTier('medium') })
  await page.evaluate(() => { const a = window.__hub.game(), p = a.player(); p.body.setTranslation({ x: 0, y: 1, z: 6 }, true); p.pos.set(0, 0.1, 6); window.__hub.stepFrames(10); a.aimAt(1, 1.2, -4) })
  await steps(page, 20)
  await page.evaluate(() => window.__hub.stepFrames(1, { aim: false }))
  await page.screenshot({ path: 'dist/shot-foot-realistisch.png' })
  await steps(page, 30, { aim: true })
  await page.screenshot({ path: 'dist/shot-foot-zielen.png' })
  await steps(page, 1, { weapon: 'scharfschuetze' }); await steps(page, 40); await steps(page, 30, { aim: true })
  const sc = await page.evaluate(() => getComputedStyle(document.querySelector('.fh-scope')).display)
  check(sc === 'block', `Zielfernrohr-Bild beim Scharfschützengewehr (${sc})`)
  await page.screenshot({ path: 'dist/shot-foot-fernrohr.png' })
  await steps(page, 10)
  // Stile wechseln: Toon + Low-Poly ohne Fehler
  for (const s of ['toon', 'lowpoly', 'realistic']) { await page.evaluate(s => window.__hub.game().setStyle(s), s); await steps(page, 2) }
  await page.evaluate(() => window.__hub.game().setStyle('toon')); await steps(page, 1, { weapon: 'schrotflinte' }); await steps(page, 40)
  await page.screenshot({ path: 'dist/shot-foot-toon.png' })
  await page.evaluate(() => window.__hub.game().setStyle('realistic'))
  // Boden live tauschen (Assets-Reiter „Sofort anwenden“)
  await page.evaluate(() => window.__hub.live.apply('ground', 'lib:gras_kurz'))
  const gr = await page.evaluate(() => window.__hub.game().world().ground)
  check(/gras_kurz/.test(gr || ''), `Boden live: ${gr}`)
  // Neustart
  await page.evaluate(() => window.__hub.restart()); await page.waitForFunction(() => window.__hub.game()?.player()); await steps(page, 5)
  const rs = await page.evaluate(() => ({ en: window.__hub.game().g.enemies().length, hp: window.__hub.state().player.hp, n: document.querySelectorAll('.foot-hud').length }))
  check(rs.en === 1 && rs.hp === 100 && rs.n === 1, `Neustart: frisch, ein HUD (${JSON.stringify(rs)})`)

  // Waffen-Feinheiten: Wechsel vergisst das automatische Nachladen, ein Klick während des Wechsels geht nicht verloren, G bricht das Nachladen nicht ab
  await steps(page, 1, { weapon: 'gewehr' }); await steps(page, 40)
  const fein = await page.evaluate(() => {
    const H = window.__hub, a = H.game(), p = a.player(), W = n => p.weapons.indexOf(n)
    const nimm = n => { while (p.cur !== W(n)) { H.stepFrames(1, { weapon: n }); H.stepFrames(40) } }
    nimm('pistole'); const mag = p.ammo.pistole.mag; p.ammo.pistole.mag = Math.max(1, mag - 3)
    nimm('gewehr'); p.autoReload = 0.1 // wie nach dem letzten Schuss im Magazin
    H.stepFrames(1, { weapon: 'pistole' }); const auto = p.autoReload
    H.stepFrames(5); const vor = p.ammo.pistole.mag
    H.stepFrames(1, { fire: true }); H.stepFrames(40); const nach = p.ammo.pistole.mag, laedt = p.reloadT > 0
    H.stepFrames(1, { reload: true }); const r0 = p.reloadT
    p.ammo.granate.mag = 1; p.fireCd = 0; H.stepFrames(1, { nade: true }); const r1 = p.reloadT, geworfen = p.ammo.granate.mag + p.ammo.granate.reserve
    H.stepFrames(200)
    return { auto, vor, nach, laedt, r0, r1, geworfen, voll: p.ammo.pistole.mag }
  })
  check(fein.auto === null && !fein.laedt, `Waffenwechsel: das Nachladen der alten Waffe startet nicht bei der neuen (${JSON.stringify(fein)})`)
  check(fein.vor - fein.nach === 1, `Klick während des Waffenwechsels: der Schuss fällt danach (${fein.vor} → ${fein.nach})`)
  check(fein.r0 > 0 && fein.r1 > 0 && fein.r1 < fein.r0 && fein.voll > fein.nach, `Granate mit G: das Nachladen läuft weiter (${fein.r0.toFixed(2)} → ${fein.r1.toFixed(2)} s, danach ${fein.voll} Schuss)`)
  // Tasten in der Pause bleiben ohne Folgen; verliert das Fenster den Fokus, sind gehaltene Tasten vergessen
  const nade = () => page.evaluate(() => { const g = window.__hub.game().player().ammo.granate; return g.mag + g.reserve })
  await page.evaluate(() => { window.__hub.game().g.paused = true }); const n00 = await nade()
  await page.keyboard.press('KeyG'); await page.keyboard.press('KeyC')
  await page.evaluate(() => { window.__hub.game().g.paused = false }); await steps(page, 3)
  check(await nade() === n00 && !(await page.evaluate(() => window.__hub.game().player().crouched)), `G und C in der Pause: keine Granate und kein Ducken beim Weiterspielen (${n00})`)
  await page.keyboard.down('KeyW'); await steps(page, 10)
  const lauf = await page.evaluate(() => { const H = window.__hub, p = H.game().player(), z0 = p.pos.z; H.stepFrames(10); const mit = Math.abs(p.pos.z - z0); dispatchEvent(new Event('blur')); H.stepFrames(40); const z1 = p.pos.z; H.stepFrames(20); return { mit, ohne: Math.abs(p.pos.z - z1) } })
  await page.keyboard.up('KeyW')
  check(lauf.mit > 0.2 && lauf.ohne < 0.05, `Fenster ohne Fokus: gehaltenes W läuft nicht weiter (${lauf.mit.toFixed(2)} m, danach ${lauf.ohne.toFixed(2)} m)`)
  await page.evaluate(() => window.__hub.restart()); await page.waitForFunction(() => window.__hub.game()?.player()); await steps(page, 5) // wieder am Startpunkt

  // Rutschen: im Sprint ducken → die Figur gleitet geduckt weiter, bis die Reibung sie bremst
  await steps(page, 40, { moveY: 1, sprint: true })
  const rutsch = await page.evaluate(() => {
    const H = window.__hub, p = H.game().player(), z0 = p.pos.z
    H.stepFrames(1, { moveY: 1, sprint: true, crouch: true })
    const t = p.slideT, geduckt = p.crouched
    let n = 1
    for (; n < 90 && p.slideT > 0; n++) H.stepFrames(1, { moveY: 1, crouch: true })
    return { t, geduckt, n, weg: z0 - p.pos.z, aus: p.slideT }
  })
  check(rutsch.t > 0 && rutsch.geduckt && rutsch.weg > 3 && rutsch.aus <= 0, `Rutschen: Ducken im Sprint gleitet ${f1(rutsch.weg)} m in ${rutsch.n} Schritten (slideT ${rutsch.t.toFixed(2)} s)`)
  await steps(page, 30)
  // Lehnen: beim Zielen zur Seite, das Auge wandert mit; losgelassen geht es zurück
  await steps(page, 30, { aim: true, lean: 1 })
  const lehn = await page.evaluate(() => { const p = window.__hub.game().player(); return { lean: p.lean, off: p.leanOff } })
  await steps(page, 30)
  const gerade = await page.evaluate(() => window.__hub.game().player().lean)
  check(lehn.lean > 0.8 && lehn.off > 0.25 && Math.abs(gerade) < 0.05, `Lehnen: ${lehn.lean.toFixed(2)} nach rechts, Auge ${lehn.off.toFixed(2)} m versetzt, danach wieder gerade (${gerade.toFixed(2)})`)
  // Ereignis-Bus: g.on('kill') hört neben dem Hook mit, abmelden wirkt, kein Fehler bleibt hängen
  const bus = await page.evaluate(() => {
    const H = window.__hub, a = H.game(), g = a.g, gehoert = []
    const ab = g.on('kill', k => gehoert.push(k))
    const e1 = g.enemies()[0]; g.damage(e1, 1e4); H.stepFrames(1)
    ab()
    const e2 = g.spawnEnemy({ pos: [6, -10] }); H.stepFrames(1); g.damage(e2, 1e4); H.stepFrames(1)
    return { n: gehoert.length, ziel: gehoert[0]?.target === e1, pos: Number.isFinite(gehoert[0]?.pos?.x), tot: !e1.alive && !e2.alive, fehler: a.errors().length, hub: H.errors().length }
  })
  check(bus.n === 1 && bus.ziel && bus.pos && bus.tot && bus.fehler === 0 && bus.hub === 0, `Bus: g.on('kill') feuert einmal mit Ziel und Ort, nach dem Abmelden nicht mehr, errors() leer (${JSON.stringify(bus)})`)
  // Schwierigkeit: rules.difficulty wirkt je Schritt auf g.schwierigkeit, die Zahlen im Spec bleiben stehen
  const stufe = await page.evaluate(() => {
    const H = window.__hub, g = H.game().g, s = H.spec(), vorher = g.schwierigkeit, dmg = s.enemies.damage, alt = s.rules.difficulty
    s.rules.difficulty = 'schwer'; H.stepFrames(1)
    const r = { vorher, jetzt: g.schwierigkeit, gleich: s.enemies.damage === dmg, dmg }
    s.rules.difficulty = 'unsinn'; r.unbekannt = g.schwierigkeit
    if (alt === undefined) delete s.rules.difficulty; else s.rules.difficulty = alt
    return r
  })
  check(stufe.vorher === 'normal' && stufe.jetzt === 'schwer' && stufe.gleich && stufe.unbekannt === 'normal', `Schwierigkeit: rules.difficulty 'schwer' → g.schwierigkeit ${stufe.jetzt}, enemies.damage im Spec bleibt ${stufe.dmg}`)
})

// Fotomodus (echte Hub-Taste F): Waffe + HUD weg, Spiel pausiert, Esc zurück
await run('Zu Fuß Fotomodus', { viewport: { width: 960, height: 540 } }, '#webgl&q=medium', async page => {
  await steps(page, 20)
  await page.keyboard.press('KeyF'); await page.waitForTimeout(400)
  const on = await page.evaluate(() => { const a = window.__hub.game(), vm = a.g.scene.parent.children.find(o => o.isCamera)?.children[0]; return { on: window.__hub.photo.on, paused: a.g.paused, hud: getComputedStyle(document.querySelector('.foot-hud')).display, waffe: vm?.visible } })
  check(on.on && on.paused && on.hud === 'none' && on.waffe === false, `Fotomodus an: Pause, HUD + Waffe weg (${JSON.stringify(on)})`)
  await page.screenshot({ path: 'dist/shot-foot-foto.png' })
  await page.keyboard.press('Escape')
  const off = await page.evaluate(() => ({ on: window.__hub.photo.on, paused: window.__hub.game().g.paused, hud: getComputedStyle(document.querySelector('.foot-hud')).display }))
  check(!off.on && !off.paused && off.hud !== 'none', `Esc: zurück im Spiel (${JSON.stringify(off)})`)
}, { live: true })

// Handy: Stick links, Blick ziehen rechts, Knöpfe
await run('Zu Fuß Handy', { viewport: { width: 844, height: 390 }, isMobile: true, hasTouch: true, deviceScaleFactor: 2 }, '#webgl&q=low', async page => {
  const ui = await page.evaluate(() => ['fire', 'aim', 'jump', 'crouch', 'reload', 'swap', 'nade'].filter(c => document.querySelector('.foot-touch .' + c)))
  check(ui.length === 7, `Handy-Knöpfe da (${ui.join(', ')})`)
  const hidden = await page.evaluate(() => [...document.querySelectorAll('#touchRoot > *')].every(e => getComputedStyle(e).display === 'none'))
  check(hidden, 'Auto-Steuerung (Joystick/MG-Knöpfe) ausgeblendet')
  const ptr = (sel, type, x, y, id) => page.evaluate(([sel, type, x, y, id]) => { const el = document.querySelector(sel); const r = el.getBoundingClientRect(); el.dispatchEvent(new PointerEvent(type, { bubbles: true, cancelable: true, pointerId: id, pointerType: 'touch', clientX: r.left + (x ?? r.width / 2), clientY: r.top + (y ?? r.height / 2), isPrimary: id === 1 })) }, [sel, type, x, y, id])
  // Stick nach oben ziehen und halten → läuft
  const p0 = await st(page)
  await ptr('.ft-stick', 'pointerdown', 80, 150, 1); await ptr('.ft-stick', 'pointermove', 80, 90, 1)
  await steps(page, 45)
  await ptr('.ft-stick', 'pointerup', 80, 90, 1)
  const p1 = await st(page)
  check(Math.hypot(p1.p[0] - p0.p[0], p1.p[2] - p0.p[2]) > 1.5, `Stick: läuft (${f1(Math.hypot(p1.p[0] - p0.p[0], p1.p[2] - p0.p[2]))} m)`)
  // Blick: rechts ziehen dreht
  await ptr('.ft-look', 'pointerdown', 100, 100, 2); await ptr('.ft-look', 'pointermove', 160, 100, 2); await steps(page, 1); await ptr('.ft-look', 'pointerup', 160, 100, 2)
  const p2 = await st(page)
  check(Math.abs(p2.yaw - p1.yaw) > 0.1, `Wischen dreht die Sicht (${f1((p2.yaw - p1.yaw) * 57.3)}°)`)
  // Feuer halten
  const a0 = await page.evaluate(() => window.__hub.game().weapon().ammo.mag)
  await ptr('.foot-touch .fire', 'pointerdown', null, null, 3); await steps(page, 20); await ptr('.foot-touch .fire', 'pointerup', null, null, 3)
  const a1 = await page.evaluate(() => window.__hub.game().weapon().ammo.mag)
  check(a0 - a1 >= 3, `FEUER-Knopf schießt (${a0 - a1} Schuss)`)
  await ptr('.foot-touch .reload', 'pointerdown', null, null, 4); await steps(page, 2); await ptr('.foot-touch .reload', 'pointerup', null, null, 4)
  check(await page.evaluate(() => window.__hub.game().player().reloadT > 0), 'LADEN-Knopf lädt nach')
  await ptr('.foot-touch .jump', 'pointerdown', null, null, 5); await steps(page, 10); await ptr('.foot-touch .jump', 'pointerup', null, null, 5)
  check(!(await st(page)).grounded, 'Sprung-Knopf springt')
  await steps(page, 60)
  await ptr('.foot-touch .swap', 'pointerdown', null, null, 6); await steps(page, 2); await ptr('.foot-touch .swap', 'pointerup', null, null, 6); await steps(page, 2)
  check(await page.evaluate(() => window.__hub.game().weapon().id) !== 'gewehr', 'WAFFE-Knopf wechselt')
  await steps(page, 30)
  await page.screenshot({ path: 'dist/shot-foot-handy.png' })
})

// Der Ring steckt mit im Stadt-Netz (ein Mesh je Material): an jeder Außenseite die gezeichneten Flächen über 6 m Höhe auf die
// Seite legen und die größte Lücke messen (im Browser ausgeführt)
function haeuserringLuecken() {
  const stadt = window.__hub.game().g.scene.getObjectByName('stadt'); if (!stadt) return null
  const T = [], R = { x0: 1e9, x1: -1e9, z0: 1e9, z1: -1e9 }
  for (const m of stadt.children) {
    if (!m.isMesh || !m.visible || m.name === 'schatten') continue
    const I = m.geometry.index.array, P = m.geometry.attributes.position.array, dr = m.geometry.drawRange, n = Math.min(I.length, dr.start + dr.count)
    for (let i = dr.start; i + 2 < n; i += 3) {
      const v = [I[i] * 3, I[i + 1] * 3, I[i + 2] * 3], x = v.map(k => P[k]), y = v.map(k => P[k + 1]), z = v.map(k => P[k + 2])
      if (Math.max(...y) < 6) continue
      const t = { x0: Math.min(...x), x1: Math.max(...x), z0: Math.min(...z), z1: Math.max(...z) }; T.push(t)
      R.x0 = Math.min(R.x0, t.x0); R.x1 = Math.max(R.x1, t.x1); R.z0 = Math.min(R.z0, t.z0); R.z1 = Math.max(R.z1, t.z1)
    }
  }
  const D = 15 // so tief ist der Ring
  const seite = (nah, a, b, von, bis) => {
    let ende = von, max = 0
    for (const t of T.filter(nah).sort((p, q) => p[a] - q[a])) { max = Math.max(max, t[a] - ende); ende = Math.max(ende, t[b]) }
    return Math.max(max, bis - ende)
  }
  return [seite(t => t.z1 <= R.z0 + D, 'x0', 'x1', R.x0, R.x1), seite(t => t.z0 >= R.z1 - D, 'x0', 'x1', R.x0, R.x1), seite(t => t.x1 <= R.x0 + D, 'z0', 'z1', R.z0, R.z1), seite(t => t.x0 >= R.x1 - D, 'z0', 'z1', R.z0, R.z1)]
}
// Rezept-Beispiel 1:1: Spieler und Wellen-Gegner auf der Straße (nicht auf Dächern), Häuserring am Rand, Neustart gibt Geometrie frei
await run('Rezept Stadt', { viewport: { width: 960, height: 540 } }, '#webgl&q=low', async page => {
  await steps(page, 30)
  const r = await page.evaluate(() => { const a = window.__hub.game(), g = a.g; return { p: a.state().player.p, ys: g.enemies().map(e => +e.pos.y.toFixed(2)), info: g.info } })
  const luecken = await page.evaluate(haeuserringLuecken)
  check(r.p[1] < 1, `Rezept Stadt: Spieler startet auf der Straße (y ${f1(r.p[1])})`)
  check(r.ys.length >= 2 && r.ys.every(y => y < 1), `Rezept Stadt: Wellen-Gegner am Boden (y ${r.ys.join(', ')})`)
  check(luecken && luecken.every(l => l < 2), `Rezept Stadt: Häuserring schließt die Straßen am Rand (größte Lücke N/S/W/O: ${luecken?.map(f1).join(' / ')} m)`)
  await page.screenshot({ path: 'dist/shot-foot-rezept.png' })
  const geos = await page.evaluate(() => { const seen = new Set(); window.__disp = 0; window.__hub.game().g.scene.traverse(o => { if (o.geometry && !seen.has(o.geometry)) { seen.add(o.geometry); o.geometry.addEventListener('dispose', () => window.__disp++) } }); return seen.size })
  await page.evaluate(() => window.__hub.restart()); await page.waitForFunction(() => window.__hub.game()?.player()); await steps(page, 5)
  const disp = await page.evaluate(() => window.__disp)
  check(disp > geos * 0.6, `Neustart gibt Geometrie frei (${disp} von ${geos})`)
}, { game: 'fuss-stadt' })

// Nur ein Haus (world.haeuser ohne Viertel): Start vor der Haustür, Platz ringsum, hineinlaufen
await run('Ein Haus', { viewport: { width: 960, height: 540 } }, '#webgl&q=low', async page => {
  await steps(page, 10)
  const r = await page.evaluate(() => {
    const a = window.__hub.game(), g = a.g, h = g.houses[0], d = h.doors.find(x => x.kind === 'haustuer'), p = a.state().player.p, b = g.bounds
    const cx = h.group.position.x, cz = h.group.position.z, ox = d.center[0] - cx, oz = d.center[2] - cz, l = Math.hypot(ox, oz)
    a.aimAt(d.center[0] - ox / l * 3, 1.5, d.center[2] - oz / l * 3)
    window.__hub.__h = h
    return { dist: Math.hypot(p[0] - d.center[0], p[2] - d.center[2]), w: b.x1 - b.x0, inside: h.inside, en: g.enemies().length }
  })
  check(r.dist < 4 && !r.inside && r.w > 40, `Ein Haus: Start vor der Haustür (${f1(r.dist)} m), Platz ${f1(r.w)} m breit, ${r.en} Gegner`)
  for (let k = 0; k < 10 && !(await page.evaluate(() => window.__hub.__h.inside)); k++) await steps(page, 15, { moveY: 1 })
  const inn = await page.evaluate(() => ({ inside: window.__hub.__h.inside, p: window.__hub.state().player.p }))
  check(inn.inside, `Ein Haus: Spieler kommt hinein (${inn.p.map(f1).join(', ')})`)
  await steps(page, 5); await page.screenshot({ path: 'dist/shot-foot-haus.png' })
}, { game: 'fuss-haus' })

await browser.close(); srv.close()
rmSync(OUT, { recursive: true, force: true })
console.log(fail ? `\n${fail} FEHLER (Zu Fuß)` : '\nZU FUSS GRÜN'); process.exit(fail ? 1 : 0)
