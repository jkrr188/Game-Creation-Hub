// Wird von tests/viertel.mjs gebündelt (esbuild) und dann ausgeführt: Straßenkampf im Viertel ohne Browser.
import * as THREE from 'three/webgpu'
import { initPhysics } from '../../src/kit/physics.js'
import { createBewegung } from '../../src/kit/foot/bewegung.js'
import { grp, G_WORLD } from '../../src/kit/foot/kontext.js'
import { viertel, Batch, seeded, BAU_MATS } from '../../src/kit/bau/index.js'
import { szene, szenen } from '../../src/kit/bau/aufstand.js'
import { autoForm } from '../../src/kit/bau/wagen.js'
import SPIEL from '../../games/haeuserkampf/game.js'
import m1 from '../../games/haeuserkampf/missionen/m1.js'
import m2 from '../../games/haeuserkampf/missionen/m2.js'
import m3 from '../../games/haeuserkampf/missionen/m3.js'
import m4 from '../../games/haeuserkampf/missionen/m4.js'
import m5 from '../../games/haeuserkampf/missionen/m5.js'
import m6 from '../../games/haeuserkampf/missionen/m6.js'

THREE.TextureLoader.prototype.load = () => new THREE.Texture() // ohne DOM keine Bilder
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }

// ---------- 1. Zwischen Parkauto und Bordstein bleibt niemand hängen (echte bewegung.js mit Rapier) ----------
const R = await initPhysics()
function spalt(bord) {
  const world = new R.World({ x: 0, y: -9.81, z: 0 }), fest = world.createRigidBody(R.RigidBodyDesc.fixed()), leer = new Proxy({}, { get: () => () => {} })
  const box = (x, y, z, w, h, d) => world.createCollider(R.ColliderDesc.cuboid(w / 2, h / 2, d / 2).setFriction(0.8).setTranslation(x, y, z).setCollisionGroups(grp(G_WORLD)), fest)
  world.timestep = 1 / 60; box(0, -0.5, 0, 60, 1, 60); if (bord) box(15.5, 0.075, 0, 20, 0.15, 60) // Gehweg ab x = 5,5
  const autos = [[1.8, 4.4, -7], [1.85, 4.7, -0.7], [1.7, 3.7, 5.6]].map(([w, l, z]) => { box(4.35, 0.46, z, w, 0.92, l); box(4.35, 1.18, z, w - 0.22, 0.52, l * 0.6); return { l, z } })
  const S = { R, world, spec: {}, hud: leer, fx: leer, sfx: leer, fhud: leer, g: { time: 0 }, rnd: () => 0.5, P: () => ({ speed: 4.4, sprint: 1.6, jump: 5.2, gravity: 15, crouch: 0.5, stamina: 0, hp: 100, yaw: 0, spawn: [0, 0] }), call: () => {}, later: () => {}, spawn: { x: 0, z: 0, yaw: 0 }, viewEye: new THREE.Vector3(), view: {}, stats: {}, frei: () => true, loadout: () => ['gewehr'], viewmodel: {}, bild: { keepPrev: () => {} }, welt: { underfoot: () => 'stein', groundY: (x, z, f = 60) => { const h = world.castRay(new R.Ray({ x, y: f, z }, { x: 0, y: -1, z: 0 }), f + 60, true); return h ? f - h.timeOfImpact : 0 } } }
  world.step(); const b = createBewegung(S); b.makePlayer(); world.step()
  let n = 0, fest_ = 0
  for (const a of autos) for (const seite of [-1, 1]) for (const x of [4.6, 4.9, 5.1, 5.3, 5.6]) for (const grad of [15, 30, 50, 70, 85]) {
    const z0 = a.z + seite * (a.l / 2 + 0.45), w = grad * Math.PI / 180, dx = Math.sin(w), dz = -seite * Math.cos(w)
    b.teleport(x, x > 5.5 && bord ? 0.15 : 0, z0); world.step()
    for (let i = 0; i < 60; i++) { S.pl.yaw = Math.atan2(-dx, -dz); b.movePlayer(1 / 60, { mx: 0, my: 1 }); world.step() }
    n++; if (Math.hypot(S.pl.pos.x - x, S.pl.pos.z - z0) < 4.4 * Math.max(0.15, dx) * 0.45) fest_++
  }
  return [fest_, n]
}
{
  const [a, n] = spalt(true), [b] = spalt(false)
  check(a <= n * 0.03, `Parkauto + Bordstein: ${a} von ${n} Anläufen bleiben hängen (flacher Boden: ${b})`)
}

// ---------- 2. Autos und Szenen: bekannte Materialien, im Rahmen der Stufen, Maße der Kollision ----------
{
  const bau = (fn, grob) => { const b = new Batch(); b.grob = grob; fn(b); return b }
  for (const [n, L, W, H, art] of [['auto', 4.4, 1.8, 1.45, 0], ['kombi', 4.7, 1.85, 1.5, 1], ['klein', 3.7, 1.7, 1.5, 2]]) {
    const box = new THREE.Box3(), v = new THREE.Vector3(), b = bau(q => autoForm(q, L, W, H, art))
    for (const [k, q] of b.buckets) if (k !== 'fleck') for (let i = 0; i < q.pos.length; i += 3) box.expandByPoint(v.set(q.pos[i], q.pos[i + 1], q.pos[i + 2]))
    const s = box.getSize(v)
    check(Math.abs(s.z - L) < 0.2 && s.x > W - 0.12 && s.x < W + 0.42 && Math.abs(s.y - H) < 0.12, `Auto ${n}: Form ${s.x.toFixed(2)} × ${s.y.toFixed(2)} × ${s.z.toFixed(2)} m passt zur Kollision ${W} × ${H} × ${L}`)
    const nah = b.tris, fern = bau(q => autoForm(q, L, W, H, art), true).tris
    check(nah < 4200 && fern < 950, `Auto ${n}: ${nah} Dreiecke nah, ${fern} fern`)
  }
  for (const n of szenen) {
    const hoch = szene(n, { tier: 'high', x: 10, z: -4, yaw: 0.7 }), low = szene(n, { tier: 'low' })
    const fremd = [...hoch.b.buckets.keys()].filter(k => !BAU_MATS[k])
    check(!fremd.length && hoch.b.tris < 60000 && low.b.tris < 16000 && hoch.colliders.length > 0, `Szene ${n}: ${hoch.b.tris} Dreiecke hoch, ${low.b.tris} niedrig, ${hoch.colliders.length} Kollisionskästen${fremd.length ? ', unbekannt: ' + fremd : ''}`)
  }
}

// ---------- 3. Jede Mission stellt ihren Merkort, ohne in Autos zu stehen und ohne die Straße zu schließen ----------
const MERK = { m1: 'gekippt', m2: 'posten', m3: 'wand', m4: 'turm', m5: 'sprecher', m6: 'bus' }
for (const m of [m1, m2, m3, m4, m5, m6]) for (const seed of [null, 2, 5]) {
  const V = { ...SPIEL.world.viertel, ...(m.patch?.world?.viertel || {}), ...(seed ? { seed } : {}) }
  const city = viertel({ tier: 'low', ...V }), da = []
  const alles = f => new Proxy(function () {}, { get: (_, k) => k in f ? f[k] : alles({}), apply: () => alles({}) })
  const kreuze = [], g = {
    city, houses: city.haeuser, bounds: city.bounds, rnd: seeded(4), spec: { ...SPIEL, world: { ...SPIEL.world, viertel: V }, mission: {} }, cars: city.autos.map(a => Object.assign(a, { state: a.wrack ? 'wrack' : 'heil', hp: 400 })), player: { pos: { x: 0, y: 0, z: 0 } },
    szenen: l => { da.push(...l) }, addBox: () => {}, enemies: () => [], toast: t => { }, on: () => {}, hud: {}, fx: {}, give: () => {}, spawnEnemy: () => ({}), add: () => {}, THREE: null, marker: () => {},
  }
  const orte = {}, M = { ort: (id, p) => { orte[id] = p }, ring: () => {}, start: p => { orte.start = p }, nach: () => {}, trupp: (n, f) => [f(0)], tag: e => e, geisel: () => ({}), stufe: { anzahl: 1 }, lebend: () => 1, fortgesetzt: false }
  let fehler = ''
  try { m.aufbau(g, M) } catch (e) { fehler = String(e.stack).split('\n').slice(0, 3).join(' ') }
  if (process.env.LISTE && !seed) console.log(m.id, JSON.stringify(da), JSON.stringify(orte))
  const merk = da.find(s => s.name === MERK[m.id])
  // Kollision der Szenen gegen parkende Autos und gegen Start-/Zielpunkte
  const kasten = da.flatMap(s => szene(s.name, { tier: 'low', ...s, yaw: (s.yaw || 0) * Math.PI / 180 }).colliders)
  const steht = (x, z, r) => kasten.filter(c => { const dx = x - c.center[0], dz = z - c.center[2], co = Math.cos(c.rotationY), si = Math.sin(c.rotationY); return Math.abs(dx * co - dz * si) < c.halfExtents[0] + r && Math.abs(dx * si + dz * co) < c.halfExtents[2] + r }).length
  const imAuto = city.autos.filter(a => steht(a.x, a.z, 0.4)).length
  const p = q => Array.isArray(q) ? (q.length > 2 ? [q[0], q[2]] : q) : [q.x, q.z]
  const imOrt = Object.entries(orte).filter(([id, q]) => q && !['abschnitt1', 'abschnitt2', 'kreuzung'].includes(id) && steht(...p(q), 0.5)).map(q => q[0])
  // Wegenetz im Kleinen: Fluten von Start aus über freie 0,5-m-Felder zwischen den Häusern
  const b = city.bounds, voll = (x, z) => steht(x, z, 0.34) || city.autos.some(a => { const dx = x - a.x, dz = z - a.z, c = Math.cos(a.yaw), s = Math.sin(a.yaw); return Math.abs(dx * c - dz * s) < a.w / 2 + 0.34 && Math.abs(dx * s + dz * c) < a.l / 2 + 0.34 }) || city.grundstuecke.some(l => { const dx = x - l.x, dz = z - l.z, c = Math.cos(l.yaw), s = Math.sin(l.yaw); return Math.abs(dx * c - dz * s) < l.w / 2 + 0.3 && Math.abs(dx * s + dz * c) < l.d / 2 + 0.3 })
  const nx = Math.ceil((b.x1 - b.x0) * 2), nz = Math.ceil((b.z1 - b.z0) * 2), sah = new Uint8Array(nx * nz), i0 = q => Math.round((p(q)[0] - b.x0) * 2) + nx * Math.round((p(q)[1] - b.z0) * 2)
  const st = [i0(orte.start || { x: 0, z: 0 })]; sah[st[0]] = 1
  while (st.length) { const i = st.pop(), x = i % nx, z = (i / nx) | 0; for (const [u, v] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) { const X = x + u, Z = z + v, j = X + nx * Z; if (X < 1 || Z < 1 || X >= nx - 1 || Z >= nz - 1 || sah[j]) continue; if (voll(b.x0 + X / 2, b.z0 + Z / 2)) { sah[j] = 2; continue } sah[j] = 1; st.push(j) } }
  const ks = new Set(city.strassen.flatMap(s => [s.a, s.b]).map(q => q.join())), zu = [...ks].filter(k => { const [x, z] = k.split(',').map(Number); let ok = false; for (let u = -8; u <= 8; u++) for (let v = -8; v <= 8; v++) if (sah[i0([x + u / 2, z + v / 2])] === 1) ok = true; return !ok })
  check(!fehler && merk && !imAuto && !imOrt.length && !zu.length, `${m.id} Seed ${V.seed}: ${da.map(s => s.name).join(', ')}${merk ? '' : ' – MERKORT FEHLT'}${imAuto ? `, ${imAuto} in Autos` : ''}${imOrt.length ? ', auf Ziel: ' + imOrt : ''}${zu.length ? `, ${zu.length} Kreuzungen abgeschnitten` : ''}${fehler}`)
}
export default fail
