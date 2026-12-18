// Selbsttest Bau-Kit (src/kit/bau): Haus + Viertel in Node prüfen (Räume, Türdurchgänge, Treppe, Seed, Draw-Calls)
// und im Browser (WebGL2/SwiftShader) fotografieren: dist/shot-bau-*.png (SHOTS=<ordner> legt Kopien dort ab).
// Allein: node tests/e2e/bau.mjs   (braucht vorher npm run build für die Bibliothek in dist/hub/assets)
import * as esbuild from 'esbuild'
import { createServer } from 'node:http'
import { readFileSync, existsSync, mkdirSync, writeFileSync, copyFileSync } from 'node:fs'
import { join, extname, resolve } from 'node:path'
import { createRequire } from 'node:module'
import { pathToFileURL } from 'node:url'

let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const three = { name: 'three-webgpu', setup(b) { b.onResolve({ filter: /^three$/ }, () => ({ path: resolve('node_modules/three/build/three.webgpu.js') })) } }
mkdirSync('dist/bau', { recursive: true })

// ---------- Node: Bauteile prüfen ----------
await esbuild.build({ entryPoints: ['src/kit/bau/index.js'], bundle: true, platform: 'node', format: 'esm', outfile: 'dist/bau/bau-node.mjs', logLevel: 'warning', plugins: [three] })
// Bilder lädt Node nicht: Ladeversuche ins Leere laufen lassen
globalThis.document = { createElementNS: () => ({ addEventListener() { }, removeEventListener() { }, style: {} }), createElement: () => ({ getContext: () => null, style: {} }) }
const B = await import(pathToFileURL(resolve('dist/bau/bau-node.mjs')).href + '?' + Date.now())
const T = await import(pathToFileURL(resolve('node_modules/three/build/three.webgpu.js')).href)

// Kollisionskasten → { c, h, q, inv } ; Strahl- und Überlappungstests ohne Rapier
const prep = d => { const q = new T.Quaternion(...(d.quat || [0, Math.sin((d.rotationY || 0) / 2), 0, Math.cos((d.rotationY || 0) / 2)])); return { d, c: new T.Vector3(...d.center), h: d.halfExtents, q, inv: q.clone().invert() } }
function rayDown(boxes, x, y, z, maxD = 4) { // höchster Treffer unterhalb von (x,y,z)
  let best = -Infinity
  const o = new T.Vector3(), dir = new T.Vector3()
  for (const b of boxes) {
    o.set(x, y, z).sub(b.c).applyQuaternion(b.inv); dir.set(0, -1, 0).applyQuaternion(b.inv)
    let t0 = 0, t1 = maxD
    for (const k of ['x', 'y', 'z']) {
      const i = { x: 0, y: 1, z: 2 }[k], h = b.h[i]
      if (Math.abs(dir[k]) < 1e-9) { if (o[k] < -h || o[k] > h) { t0 = 1; t1 = 0 } continue }
      let a = (-h - o[k]) / dir[k], c = (h - o[k]) / dir[k]; if (a > c) [a, c] = [c, a]
      t0 = Math.max(t0, a); t1 = Math.min(t1, c)
    }
    if (t0 <= t1) best = Math.max(best, y - t0)
  }
  return best
}
function rayUp(boxes, x, y, z, maxD = 4) {
  let best = Infinity
  const o = new T.Vector3(), dir = new T.Vector3()
  for (const b of boxes) {
    o.set(x, y, z).sub(b.c).applyQuaternion(b.inv); dir.set(0, 1, 0).applyQuaternion(b.inv)
    let t0 = 0, t1 = maxD
    for (const k of ['x', 'y', 'z']) {
      const i = { x: 0, y: 1, z: 2 }[k], h = b.h[i]
      if (Math.abs(dir[k]) < 1e-9) { if (o[k] < -h || o[k] > h) { t0 = 1; t1 = 0 } continue }
      let a = (-h - o[k]) / dir[k], c = (h - o[k]) / dir[k]; if (a > c) [a, c] = [c, a]
      t0 = Math.max(t0, a); t1 = Math.min(t1, c)
    }
    if (t0 <= t1) best = Math.min(best, t0)
  }
  return best
}
// Überlappung Quader (achsparallel: Mitte p, halbe Größe e) mit gedrehtem Quader b – Trennachsen-Test (Ecken + Achsen)
function overlaps(p, e, b) {
  const corners = box => { const out = []; for (const sx of [-1, 1]) for (const sy of [-1, 1]) for (const sz of [-1, 1]) out.push(box(sx, sy, sz)); return out }
  const A = corners((sx, sy, sz) => new T.Vector3(p[0] + sx * e[0], p[1] + sy * e[1], p[2] + sz * e[2]))
  const Bc = corners((sx, sy, sz) => new T.Vector3(sx * b.h[0], sy * b.h[1], sz * b.h[2]).applyQuaternion(b.q).add(b.c))
  const axes = [new T.Vector3(1, 0, 0), new T.Vector3(0, 1, 0), new T.Vector3(0, 0, 1), ...[[1, 0, 0], [0, 1, 0], [0, 0, 1]].map(a => new T.Vector3(...a).applyQuaternion(b.q))]
  for (const ax of [...axes]) for (const bx of axes.slice(3)) { const c = ax.clone().cross(bx); if (c.lengthSq() > 1e-6) axes.push(c.normalize()) }
  for (const ax of axes) {
    const pa = A.map(v => v.dot(ax)), pb = Bc.map(v => v.dot(ax))
    if (Math.max(...pa) < Math.min(...pb) + 1e-4 || Math.max(...pb) < Math.min(...pa) + 1e-4) return false
  }
  return true
}

{
  let reach = 0, reachAll = 0, badReach = '', rooms = 0, doorsOk = 0, doorsAll = 0, stairsOk = 0, stairsAll = 0, badDoor = '', badStair = ''
  for (const [seed, etagen] of [[1, 2], [2, 3], [3, 1], [4, 2], [7, 3], [2, 2], [11, 2], [12, 3], [13, 1], [14, 2]]) {
    const h = B.haus({ seed, etagen, moebel: true, tueren: 'taste' })
    const P = h.plan, Y0 = h.group.position.y
    const per = P.rooms.filter(q => q.etage === 0).length
    rooms = Math.min(rooms || 99, per)
    // Alle Türen ganz öffnen (Seite: vom Flur weg) und Kollisionen nachziehen
    for (const d of h.doors) d.open()
    for (let i = 0; i < 90; i++) h.update(1 / 60)
    const boxes = h.colliders.map(prep)
    // Jede Tür-/Durchgangsöffnung: Probe 0,6 m breit, 0,15–2,0 m hoch, durch die Wand + 0,35 m je Seite
    for (const wl of P.walls) for (const op of wl.openings) {
      if (op.kind === 'fenster') continue
      doorsAll++
      const fl = Y0 + wl.etage * B.GESCHOSS, depth = wl.t / 2 + 0.35
      const p = wl.axis === 'x' ? [op.at, fl + 1.075, wl.c] : [wl.c, fl + 1.075, op.at]
      const e = wl.axis === 'x' ? [0.3, 0.925, depth] : [depth, 0.925, 0.3]
      const hit = boxes.filter(b => !['boden', 'decke'].includes(b.d.tag) && overlaps(p, e, b))
      if (!hit.length) doorsOk++; else if (!badDoor) badDoor = `Haus ${seed}: ${op.kind} E${wl.etage} bei ${op.at.toFixed(2)} blockiert von ${hit.map(b => b.d.tag).join(',')}`
    }
    // Jeder Raum erreichbar: vom Flur über Türen/Durchgänge (Öffnung liegt ganz auf der Raumkante)
    for (let e = 0; e < P.etagen; e++) {
      const rs = P.rooms.filter(q => q.etage === e), links = []
      for (const wl of P.walls) if (wl.etage === e) for (const op of wl.openings) {
        if (op.kind === 'fenster' && !op.tuer) continue
        const touch = rs.filter(q => wl.axis === 'x'
          ? op.at - op.w / 2 >= q.x0 - 0.01 && op.at + op.w / 2 <= q.x1 + 0.01 && (Math.abs(wl.c - wl.t / 2 - q.z1) < 0.02 || Math.abs(wl.c + wl.t / 2 - q.z0) < 0.02)
          : op.at - op.w / 2 >= q.z0 - 0.01 && op.at + op.w / 2 <= q.z1 + 0.01 && (Math.abs(wl.c - wl.t / 2 - q.x1) < 0.02 || Math.abs(wl.c + wl.t / 2 - q.x0) < 0.02))
        if (touch.length === 2) links.push(touch)
      }
      const seen = new Set(rs.filter(q => q.name === 'Flur' || q.name === 'Treppenhaus')), todo = [...seen]
      while (todo.length) { const q = todo.pop(); for (const [a, b] of links) for (const [x, y] of [[a, b], [b, a]]) if (x === q && !seen.has(y)) { seen.add(y); todo.push(y) } }
      reachAll += rs.length; reach += seen.size
      if (seen.size < rs.length && !badReach) badReach = `Haus ${seed} E${e}: ${rs.filter(q => !seen.has(q)).map(q => q.name).join(', ')} ohne Tür`
    }
    // Treppe: Lauf 1 hoch, Podest, Lauf 2 hoch bis ins nächste Geschoss – Stufenhöhe ≤ 0,35 m, Kopffreiheit ≥ 1,9 m
    if (P.stair) for (let e = 0; e < P.etagen - 1; e++) {
      stairsAll++
      const S = P.stair, fl = Y0 + e * B.GESCHOSS, x1 = (S.lauf1.x0 + S.lauf1.x1) / 2, x2 = (S.lauf2.x0 + S.lauf2.x1) / 2, zp = (S.zb + S.zp) / 2
      const path = []
      for (let z = S.zt + 0.8; z >= zp; z -= 0.05) path.push([x1, z])
      for (let x = x1; x <= x2; x += 0.05) path.push([x, zp])
      for (let z = zp; z <= S.zt + 0.8; z += 0.05) path.push([x2, z])
      let y = fl, ok = true, why = ''
      for (const [x, z] of path) {
        const loc = [x, z], wx = loc[0], wz = loc[1]
        const yy = rayDown(boxes, wx, y + 0.5, wz, 1.5)
        if (!(yy > -Infinity) || Math.abs(yy - y) > 0.35) { ok = false; why = `Sprung ${y.toFixed(2)}→${yy.toFixed(2)} bei z=${z.toFixed(2)}`; break }
        const head = rayUp(boxes, wx, yy + 0.05, wz, 3)
        if (head < 1.9) { ok = false; why = `Kopf stößt an (${head.toFixed(2)} m) bei x=${x.toFixed(2)} z=${z.toFixed(2)}`; break }
        y = yy
      }
      if (ok && Math.abs(y - Y0 - (e + 1) * B.GESCHOSS) > 0.06) { ok = false; why = `endet bei ${y.toFixed(2)} statt ${Y0 + (e + 1) * B.GESCHOSS}` }
      if (ok) stairsOk++; else if (!badStair) badStair = `Haus ${seed} Treppe E${e}: ${why}`
    }
  }
  check(rooms >= 5, `Haus: mindestens 5 Räume je Geschoss (${rooms})`)
  check(reach === reachAll, `Haus: jeder Raum über Türen erreichbar (${reach}/${reachAll}) ${badReach}`)
  check(doorsOk === doorsAll && doorsAll > 10, `Haus: jede Tür-/Durchgangsöffnung begehbar (${doorsOk}/${doorsAll}) ${badDoor}`)
  check(stairsOk === stairsAll && stairsAll >= 4, `Haus: Treppen führen ins nächste Geschoss (${stairsOk}/${stairsAll}) ${badStair}`)
  // Geschlossene Haustür sperrt
  const h = B.haus({ seed: 5, etagen: 2, tueren: 'taste' })
  const ht = h.doors.find(d => d.kind === 'haustuer'); h.update(1 / 60)
  const wl = h.plan.walls.find(w => w.etage === 0 && w.seite === 'vorne'), op = wl.openings.find(o => o.kind === 'haustuer')
  check(overlaps([op.at, h.group.position.y + 1.075, wl.c], [0.3, 0.925, 0.5], prep(ht.collider)), 'Haus: geschlossene Haustür sperrt den Durchgang')
  // Tür geht beim Herangehen auf (auto) und dreht sich vom Spieler weg
  const h2 = B.haus({ seed: 5, etagen: 2 }), d2 = h2.doors.find(d => d.kind === 'haustuer')
  const from = { x: d2.center[0], y: 0.9, z: d2.center[2] + 1.2 }
  for (let i = 0; i < 60; i++) h2.update(1 / 60, from)
  const awayZ = d2.collider.center[2] < d2.center[2] - 0.2
  check(d2.angle > 1.3 && awayZ, `Haus: Tür öffnet beim Herangehen vom Spieler weg (Winkel ${d2.angle.toFixed(2)})`)
  // Jede Tür schwingt von der Seite weg, von der man kommt
  let swingOk = 0, swingAll = 0
  for (const [seed, et] of [[1, 2], [2, 3], [3, 1]]) {
    const hh = B.haus({ seed, etagen: et, tueren: 'taste' })
    for (const d of hh.doors) for (const sg of [1, -1]) {
      swingAll++
      d.close(); d.angle = 0; d.target = 0
      const n = [d.normal[0], d.normal[1]], p = { x: d.center[0] + n[0] * sg * 1.2, y: d.center[1], z: d.center[2] + n[1] * sg * 1.2 }
      d.open(p); for (let i = 0; i < 80; i++) hh.update(1 / 60)
      const rel = (d.collider.center[0] - d.center[0]) * n[0] + (d.collider.center[2] - d.center[2]) * n[1]
      if (rel * sg < -0.2) swingOk++
      d.close(); for (let i = 0; i < 80; i++) hh.update(1 / 60)
    }
  }
  check(swingOk === swingAll, `Haus: Türen schwingen vom Spieler weg (${swingOk}/${swingAll})`)
  check(h2.spawns.length >= 5 && h2.lights.length >= 5, `Haus: Spawns (${h2.spawns.length}) und Lampen (${h2.lights.length})`)
  // Möbel-Katalog einzeln
  const bad = B.moebel.liste.filter(n => { try { const g = B.moebel[n](); let m = 0; g.traverse(o => { if (o.isMesh) m++ }); return m === 0 } catch { return true } })
  check(bad.length === 0 && B.moebel.liste.length >= 25, `Möbel: ${B.moebel.liste.length} Teile einzeln baubar ${bad.join(',')}`)
}
{ // Rapier: Beschreibungen → Körper; Strahl trifft Treppe und Boden richtig, Tür-Körper folgt der Tür
  const R = (await import('@dimforge/rapier3d-compat')).default; await R.init()
  const world = new R.World({ x: 0, y: -9.81, z: 0 }); world.timestep = 1 / 60
  const h = B.haus({ seed: 2, etagen: 2, x: 20, z: -10, yaw: 0.7, tueren: 'taste' })
  const phys = B.bauRapier(R, world, h)
  world.step()
  const S = h.plan.stair, Y0 = h.group.position.y
  const toW = (lx, lz) => [20 + lx * Math.cos(0.7) + lz * Math.sin(0.7), -10 - lx * Math.sin(0.7) + lz * Math.cos(0.7)]
  const cast = (lx, ly, lz) => { const [x, z] = toW(lx, lz); const hit = world.castRay(new R.Ray({ x, y: ly, z }, { x: 0, y: -1, z: 0 }), 5, true); return hit ? ly - hit.timeOfImpact : null }
  const zMid = S.zt - 3.5 * S.tiefe, x1 = (S.lauf1.x0 + S.lauf1.x1) / 2
  const yStair = cast(x1, Y0 + 2.5, zMid), want = Y0 + 4 * S.rise
  const sp = h.spawns.find(q => q.room === 'Wohnzimmer'), yFloor = cast(sp.local[0], Y0 + 1, sp.local[2])
  const d = h.doors.find(q => q.kind === 'tuer'), c0 = [...d.collider.center]
  d.open(); for (let i = 0; i < 90; i++) { h.update(1 / 60); phys.sync(); world.step() }
  const body = phys.tueren.find(q => q.d === d.collider)?.body, t = body?.translation()
  const moved = t && Math.hypot(t.x - c0[0], t.z - c0[2]) > 0.3 && Math.hypot(t.x - d.collider.center[0], t.z - d.collider.center[2]) < 0.02
  check(Math.abs(yStair - want) < 0.12 && Math.abs(yFloor - Y0) < 0.02 && moved, `Rapier: Treppe ${yStair?.toFixed(2)} (soll ${want.toFixed(2)}), Boden ${yFloor?.toFixed(2)}, Tür-Körper folgt (${!!moved}), ${phys.colliders.length} Kollisionen`)
  phys.dispose(); world.free()
}
let budget6 = null
{
  const sig = v => JSON.stringify(v.colliders.map(c => c.center.map(n => n.toFixed(3)).join(',') + c.tag)) + JSON.stringify(v.stats)
  const a = B.viertel({ seed: 9, bloecke: [3, 3] }), b = B.viertel({ seed: 9, bloecke: [3, 3] }), c = B.viertel({ seed: 10, bloecke: [3, 3] })
  check(sig(a) === sig(b) && sig(a) !== sig(c), `Viertel: gleicher Seed = gleiches Viertel, anderer Seed = anderes (${a.colliders.length} Kollisionen)`)
  check(a.haeuser.length >= 1 && a.stats.huellen > 20, `Viertel 3×3: ${a.haeuser.length} begehbare Häuser, ${a.stats.huellen} Fassaden-Hüllen`)
  const t0 = performance.now(), v6 = B.viertel({ seed: 1, bloecke: [6, 6], begehbar: 0.2 }), ms = performance.now() - t0
  budget6 = v6.stats
  check(v6.stats.meshesAussen <= 300, `Viertel 6×6: ${v6.stats.meshesAussen} Meshes außen (≤ 300), ${v6.haeuser.length} begehbar, ${(v6.stats.dreieckeAussen / 1e6).toFixed(2)} Mio. Dreiecke, gebaut in ${ms.toFixed(0)} ms`)
  const lst = B.viertel({ seed: 2, bloecke: [2, 2], begehbar: [1, 4] })
  check(lst.grundstuecke.filter(l => l.haus).every(l => [1, 4].includes(l.idx)), `Viertel: begehbar als Liste (${lst.haeuser.length} Häuser an Grundstück ${lst.grundstuecke.filter(l => l.haus).map(l => l.idx).join(',')})`)
}

// ---------- Browser: Vorschau-Seite bauen und fotografieren ----------
if (process.env.BAU_NODE) { console.log(fail ? `BAU ROT (${fail})` : 'BAU GRÜN (nur Node)'); process.exit(fail ? 1 : 0) }
if (!existsSync('dist/hub/assets/library')) { check(false, 'dist/hub fehlt – erst npm run build'); process.exit(1) }
await esbuild.build({ entryPoints: { vorschau: 'src/kit/bau/vorschau.js' }, bundle: true, format: 'esm', target: 'es2022', outdir: 'dist/bau', minify: true, logLevel: 'warning', plugins: [three] })
writeFileSync('dist/bau/index.html', '<!doctype html><meta charset="utf-8"><title>Bau-Vorschau</title><style>html,body{margin:0;height:100%;overflow:hidden;background:#000}canvas{width:100%;height:100%;display:block}</style><canvas></canvas><script type="module" src="./vorschau.js"></script>')
const types = { '.html': 'text/html', '.js': 'text/javascript', '.jpg': 'image/jpeg', '.json': 'application/json', '.hdr': 'application/octet-stream' }
const srv = createServer((q, s) => {
  let p = decodeURIComponent(q.url.split('?')[0].split('#')[0])
  p = p.includes('/assets/library/') ? join('dist/hub', p.slice(p.indexOf('/assets/library/'))) : join('dist/bau', p.replace(/^\/bau/, '').replace(/^\/?$/, '/index.html'))
  if (!existsSync(p)) { s.writeHead(404); return s.end() }
  s.writeHead(200, { 'content-type': types[extname(p)] || 'application/octet-stream' }); s.end(readFileSync(p))
}).listen(0)
const base = `http://127.0.0.1:${srv.address().port}/bau/index.html`
const require = createRequire(import.meta.url)
const { chromium } = require('playwright')
const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] })
const shots = process.env.SHOTS
const shot = async (page, name) => { const f = `dist/shot-bau-${name}.png`; await page.screenshot({ path: f }); if (shots) { mkdirSync(shots, { recursive: true }); copyFileSync(f, join(shots, `bau-${name}.png`)) } }
async function open(hash, w = 1280, h = 720) {
  const page = await browser.newPage({ viewport: { width: w, height: h } })
  const errors = []; page.on('pageerror', e => errors.push(String(e))); page.on('console', m => { if (m.type() === 'error') errors.push(m.text()) })
  await page.goto(base + hash)
  await page.waitForFunction(() => window.__bau?.ready, null, { timeout: 120000 })
  await page.evaluate(() => window.__bau.view([0, 1.7, 0], [0, 1.7, -1], 1)) // einmal malen → Bilder werden angefordert
  try { await page.waitForFunction(() => window.__bau.texturesPending() === 0, null, { timeout: 60000, polling: 500 }) } catch { console.log('Hinweis: nicht alle Bilder geladen', await page.evaluate(() => window.__bau.texturesPending())) }
  await page.waitForTimeout(500)
  return { page, errors }
}
const q = process.env.BAU_Q || 'medium'
{
  const { page, errors } = await open(`#haus&seed=${process.env.BAU_SEED || 2}&etagen=2&dach=sattel&fassade=putz_creme&still&q=${q}`)
  const P = await page.evaluate(() => { const p = window.__bau.built.plan; return { w: p.w, d: p.d, rooms: p.rooms.map(r => ({ n: r.name, e: r.etage, x: (r.x0 + r.x1) / 2, z: (r.z0 + r.z1) / 2, x0: r.x0, x1: r.x1, z0: r.z0, z1: r.z1 })), stair: p.stair } })
  await page.evaluate(([w, d]) => window.__bau.view([w * 0.75, 3.2, d * 1.15], [0, 3.4, 0]), [P.w, P.d]); await shot(page, 'haus-aussen')
  for (const [n, e, f] of [['Wohnzimmer', 0, 'wohnzimmer'], ['Küche', 0, 'kueche'], ['Schlafzimmer', null, 'schlafzimmer'], ['Bad', null, 'bad'], ['Flur', 0, 'flur'], ['Kinderzimmer', null, 'kinderzimmer'], ['Arbeitszimmer', null, 'arbeitszimmer']]) {
    const v = await page.evaluate(([n, e]) => window.__bau.roomCam(n, e), [n, e])
    if (v) { await page.evaluate(v => window.__bau.view(v[0], v[1]), v); await shot(page, 'haus-' + f) }
  }
  if (P.stair) { const S = P.stair; await page.evaluate(S => window.__bau.view([S.sx1 - 0.3, 1.7, S.zt + 2.4], [(S.sx0 + S.sx1) / 2, 2.4, S.zb]), S); await shot(page, 'haus-treppe') }
  const calls = await page.evaluate(() => window.__bau.calls())
  check(calls.drawCalls > 0, `Vorschau Haus: ${calls.drawCalls} Draw-Calls, ${(calls.triangles / 1000).toFixed(0)} k Dreiecke (Wohnzimmer-Blick)`)
  check(errors.length === 0, `Vorschau Haus: keine Seitenfehler ${errors.slice(0, 2).join(' | ').slice(0, 300)}`)
  await page.close()
}
{
  const { page, errors } = await open(`#viertel&n=6&seed=1&still&q=${q}`)
  const b = await page.evaluate(() => window.__bau.built.bounds)
  await page.evaluate(b => window.__bau.view([b.x1 * 0.55, 95, b.z1 * 1.05], [0, 0, b.z1 * 0.1]), b); await shot(page, 'viertel-oben')
  const callsTop = await page.evaluate(() => window.__bau.calls())
  const sv = await page.evaluate(() => window.__bau.streetCam())
  await page.evaluate(v => window.__bau.view(v[0], v[1]), sv); await shot(page, 'viertel-strasse')
  const callsStreet = await page.evaluate(() => window.__bau.calls())
  check(callsTop.drawCalls <= 900 && callsStreet.drawCalls <= 900, `Vorschau Viertel 6×6: Draw-Calls von oben ${callsTop.drawCalls}, Straße ${callsStreet.drawCalls} (inkl. Schatten/Nachbearbeitung, ≤ 900; Meshes ${budget6?.meshesAussen})`)
  const car = await page.evaluate(() => window.__bau.built.colliders.find(c => c.tag === 'auto' && Math.hypot(c.center[0], c.center[2]) < 60)?.center)
  if (car) { await page.evaluate(c => window.__bau.view([c[0] + 3.2, 1.7, c[2] + 4.5], [c[0], 0.6, c[2]]), car); await shot(page, 'viertel-auto') }
  // Begehbares Haus im Viertel von innen
  const hv = await page.evaluate(() => window.__bau.roomCam('Wohnzimmer', 0, 0) || window.__bau.roomCam('Küche', 0, 0))
  if (hv) { await page.evaluate(v => window.__bau.view(v[0], v[1]), hv); await shot(page, 'viertel-innen') }
  check(errors.length === 0, `Vorschau Viertel: keine Seitenfehler ${errors.slice(0, 2).join(' | ').slice(0, 300)}`)
  await page.close()
}
{ // Niedrig (Handy/Software): Viertel 6×6 mit flachen Fenstern, ohne Schatten – Bildzeit messen
  const { page, errors } = await open(`#viertel&n=6&seed=1&still&q=low`, 960, 540)
  const sv = await page.evaluate(() => window.__bau.streetCam())
  await page.evaluate(v => window.__bau.view(v[0], v[1]), sv)
  const t = await page.evaluate(async () => { const t0 = performance.now(); for (let i = 0; i < 5; i++) await window.__bau.view(window.__bau.cam.p.toArray(), [0, 2, 0], 1); return (performance.now() - t0) / 15 })
  const c = await page.evaluate(() => window.__bau.calls())
  await shot(page, 'viertel-niedrig')
  check(errors.length === 0 && c.drawCalls > 0, `Niedrig (SwiftShader): Viertel 6×6 ${c.drawCalls} Draw-Calls, ${(c.triangles / 1e6).toFixed(2)} Mio. Dreiecke, ~${t.toFixed(0)} ms/Bild ${errors.slice(0, 1).join('').slice(0, 200)}`)
  await page.close()
}
if (process.env.BAU_NACHT) {
  const { page } = await open(`#viertel&n=3&seed=4&still&nacht&q=${q}`)
  const sv = await page.evaluate(() => window.__bau.streetCam())
  await page.evaluate(v => window.__bau.view(v[0], v[1]), sv); await shot(page, 'viertel-nacht')
  await page.close()
}
await browser.close(); srv.close()
console.log(fail ? `BAU ROT (${fail})` : 'BAU GRÜN')
process.exit(fail ? 1 : 0)
