// Zu-Fuß-/Ego-Shooter-Laufzeit (runtime: 'foot'): Rapier-Charakter-Controller, Waffen mit Aufsätzen,
// Soldaten-KI (Patrouille → Alarm → Deckung/Seitwärts → Feuer), deutsches HUD, Handy-Steuerung.
// Gleicher Vertrag wie runGame/runMoto (init/step/render/setInput/…/retune/setGround/setSky/world/dispose).
import * as THREE from 'three/webgpu'
import { createWorld } from '../physics.js'
import { applyStyle, styleBase } from '../styles.js'
import { PREFS, shadowsOn } from '../prefs.js'
import { createFx } from '../fx.js'
import { BUILD } from '../models.js'
import { loadModel, modelSpec, reportModelError, loadTextureSet, groundSpec, loadSky, collectTriangles } from '../assets.js'
import { WEAPONS, ATTACHMENTS, ATTACHMENT_IDS, attachmentsOf, weaponStats, schrankIds, setzeAufsatz, packe, PLAYER, ENEMY, TYPEN, evalCount, ZEITEN } from './data.js'
import { buildBau } from './stadt.js'
import { fmat, fmesh, restyle, boxGeo, settleMat, settleTree } from './mats.js'
import { Parts } from './parts.js'
import { buildGun, buildProjectile } from './guns.js'
import { buildSoldier, pose, setSquad } from './soldier.js'
import { createSfx } from './sfx.js'
import { createFootHud } from './hud.js'

export { footSetup, WEAPONS, ATTACHMENTS, weaponStats, ZEITEN } from './data.js'
export const defineGame = spec => spec

// Kollisionsgruppen (Bit je Art); Abfragen nutzen (alle << 16) | Maske
const G_WORLD = 1, G_PLAYER = 2, G_ENEMY = 4, G_HEAD = 8, G_PROP = 16, G_GLASS = 32 // Glas: blockiert Laufen, nicht Kugeln/Sicht
const grp = (member) => (member << 16) | 0xffff
const qmask = mask => (0xffff << 16) | mask
const clamp = (v, a, b) => Math.max(a, Math.min(b, v))
const lerp = (a, b, t) => a + (b - a) * t
const wrap = a => Math.atan2(Math.sin(a), Math.cos(a))
function seeded(seed) { let s = (seed * 2654435761) % 2147483647 || 1; return () => (s = (s * 16807) % 2147483647) / 2147483647 }
// Boden-Art aus Material-Schlüssel (für Schritte/Einschläge)
export function surfaceOf(key = '') {
  key = String(key)
  if (/gras|wald|moos/.test(key)) return 'gras'
  if (/erde|schlamm|sand|lehm|piste|schnee/.test(key)) return 'erde'
  if (/kies/.test(key)) return 'kies'
  if (/holz|dielen|parkett|laminat|moebel|crate|wood|teppich/.test(key)) return 'holz'
  if (/blech|metall|rost|riffel|gun/.test(key)) return 'metall'
  return 'stein'
}
const STYLE_SQUAD = { comic: 'comic', neon: 'neon' } // Stile mit eigener Uniform
const squadFor = (sq, style) => sq === 'infected' || !STYLE_SQUAD[style] ? sq : STYLE_SQUAD[style] + (sq === 'schwer' ? '_schwer' : '') // Infizierte behalten immer ihr Aussehen
const CAR = { hp: 420, splash: 5.5, dmg: 130 } // Autos aus dem Bau-Kit: unter 50 % qualmen sie, bei 0 brennen sie und explodieren
const POW = { kill: ['PENG!', 'ZACK!', 'PAFF!', 'WUMMS!'], kopf: ['BÄM!', 'KNACK!'], boom: ['KRAWUMM!', 'KA-BUMM!'] }
const urLoadout = new WeakMap() // Ausrüstung aus game.js, bevor der Waffenschrank etwas ändert („Zurücksetzen“)
const pick = a =>a[Math.floor(Math.random() * a.length)]
const SURF_DUST = { stein: 0x9a958c, erde: 0x6e5038, gras: 0x5f6b3c, kies: 0x8c867a, holz: 0x7a5a3a, metall: 0xd8d0c0 }

export function runFoot({ R, scene, camera, renderer, spec, audio, hud }) {
  const world = createWorld(R)
  // Tageszeit-Vorlage (world.zeit: 'tag'|'abend'|'nacht'): Himmel + Sonne + Nacht-Wert; world.sky/light ändern einzelne Werte
  const ZT = ZEITEN[spec.world?.zeit]
  const skySpec = ZT ? { ...ZT.sky, ...spec.world?.sky } : spec.world?.sky
  const ctx = { scene, renderer, lights: [], light: ZT ? { ...ZT.light, ...spec.world?.light } : spec.world?.light }
  const fx = createFx(scene, { camera, lichter: spec.quality === 'low' ? 1 : 3 })
  const root = new THREE.Group(); root.name = 'foot'; scene.add(root)
  const rnd = seeded(spec.world?.seed ?? 1)
  let style = spec.style || 'realistic', quality = spec.quality || 'high'
  const cams = ['ego']
  const W = spec.world || {}, size = W.size || 80, half = size / 2
  const P = () => ({ ...PLAYER, ...spec.player })
  const E = () => ({ ...ENEMY, ...spec.enemies })
  const free = spec.rules?.mode === 'free'
  const canvas = renderer.domElement, stage = canvas.parentElement || document.body
  const touch = (() => { try { return matchMedia('(pointer: coarse)').matches } catch { return false } })()
  const fhud = createFootHud(stage, { touch, onSchrank: schrankIds(spec).length ? (a, v) => schrank(a, v) : null })
  const sfx = createSfx(audio)
  const oldNear = camera.near; camera.near = 0.03; camera.updateProjectionMatrix()
  scene.add(camera)

  // ---------- Hooks + g ----------
  const on = spec.on || {}
  const call = (name, ...a) => { try { return on[name]?.(g, ...a) } catch (e) { console.error('Hook', name, e); hud.toast?.('Fehler im Hook ' + name) } }
  const enemies = new Set()
  const g = {
    score: 0, wave: 0, combo: 1, comboT: 0, time: 0, over: false, paused: false, info: undefined,
    fx, rnd, THREE, build: BUILD, text: spec.text || {},
    toast: (t, ms = 1400) => hud.toast?.(t, ms),
    get player() { return pl },
    enemies: () => [...enemies].filter(e => e.alive),
    damage: (e, n, src) => e === pl ? hurtPlayer(n, src) : damageEnemy(e, n, { src }),
    spawnEnemy: (o = {}) => spawnEnemy(o),
    give: (what, n) => give(what, n),
    add: (obj, o) => addObject(obj, o), remove: obj => removeObject(obj),
    addCollider: (o, opts) => addCollider(o, opts), addBox: (o) => addBox(o), cover: pts => coverPts.push(...pts),
    mat: (id, s) => fmat(id.startsWith('lib:') ? id : 'lib:' + id, s || style), boxGeo,
    get physics() { return { R, world } }, get scene() { return root },
    // Stadt/Häuser aus world.viertel / world.haeuser (Bau-Kit): city = viertel()-Ergebnis, houses = alle begehbaren haus()
    get city() { return bau?.city || null }, get houses() { return bau?.houses || [] }, get cars() { return cars }, get bounds() { return bau?.bounds || { x0: -half, x1: half, z0: -half, z1: half } },
    teleport: ({ x, y, z, yaw }) => teleport(x, y, z, yaw),
    // Zielmarkierung im HUD (Raute + Text + Entfernung, am Rand wenn außer Sicht). pos = null → weg
    marker: (id, pos, o = {}) => { if (!pos) { markers.delete(id); fhud.marker?.(id, null) } else markers.set(id, { pos, text: o.text || '', short: o.short ?? (String(o.text || '').match(/(\d+)\s*$/)?.[1] || String(o.text || '').slice(0, 1)), color: o.color || '#ffc21a' }) },
    // Bestwert je Spiel im Browser: record('zeit', 93.2, { lower: true }) → { best, neu }
    record: (name, v, { lower = false } = {}) => record(name, v, lower),
    // Spielende mit eigenem Text (Sieg): end({ title: 'Geschafft!', text: '…' })
    end: (o = {}) => { if (g.over) return; g.over = true; fx.slowmo(0.8); later(() => hud.gameOver?.(g.score, 0, o), 900) },
  }
  // Zeitgeber, die dispose() wieder abräumt (sonst trifft ein alter Spielende-Aufruf das neue Spiel)
  const timers = new Set()
  let disposed = false
  function later(fn, ms) { const id = setTimeout(() => { timers.delete(id); if (!disposed) fn() }, ms); timers.add(id); return id }
  const markers = new Map()
  function record(name, v, lower) {
    const k = `spielwerk-rekord:${spec.slug || spec.title}:${name}`
    let best = null; try { best = JSON.parse(localStorage.getItem(k)) } catch { }
    const neu = best == null || (lower ? v < best : v > best)
    if (neu) { best = v; try { localStorage.setItem(k, JSON.stringify(v)) } catch { } }
    return { best, neu }
  }
  function teleport(x, y, z, yaw) {
    if (y == null) y = groundY(x, z)
    pl.body.setTranslation({ x, y: y + 0.9 + 0.05, z }, true); pl.pos.set(x, y + 0.05, z); pl.vel.set(0, 0, 0)
    if (yaw != null) pl.yaw = yaw * Math.PI / 180
    keepPrev()
  }
  // Zwischenbilder: Stand vor dem letzten Physikschritt merken, render() mischt mit alpha (Hub: setAlpha) → ruhiges Bild bei 75/120/144 Hz
  let alpha = 1
  function keepPrev() {
    pl.prev.copy(pl.pos); pl.prevAds = pl.ads; pl.prevBob = pl.bob; pl.stepNew = 0
    for (const e of enemies) { e.prev.copy(e.pos); e.prevYaw = e.yaw }
  }

  // ---------- Welt ----------
  const surfOf = new Map() // Collider-Handle → Boden-Art
  const coverPts = []     // { x, z, nx, nz } Deckungspunkte hinter Blöcken
  const cars = [], carOf = new Map() // Autos des Viertels { x, z, yaw, hp, state } · Collider-Handle → Auto
  const culls = []        // { obj, d } – weit weg = unsichtbar
  let groundMesh = null, groundTex = null, worldModel = null, bau = null
  const statics = new Parts() // feste Blöcke, je Material zu einem Mesh verschmolzen
  const fixed = world.createRigidBody(R.RigidBodyDesc.fixed())
  const down = new R.Ray({ x: 0, y: 0, z: 0 }, { x: 0, y: -1, z: 0 })
  function groundY(x, z, from = 60) {
    down.origin = { x, y: from, z }; down.dir = { x: 0, y: -1, z: 0 }
    const h = world.castRay(down, from + 60, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD))
    return h ? from - h.timeOfImpact : 0
  }
  // Fester Quader (Mitte x,y,z; Größe w,h,d; yaw/pitch in Grad) + Mesh-Teil + Deckungspunkte
  function addBox({ x = 0, y, z = 0, w = 1, h = 1, d = 1, yaw = 0, pitch = 0, mat = 'lib:beton_roh', cover = true, mesh = true, surface } = {}) {
    if (y == null) y = h / 2
    const key = mat.startsWith('lib:') || !mat.includes(':') && !fmatKnown(mat) ? (mat.startsWith('lib:') ? mat : 'lib:' + mat) : mat
    const q = new THREE.Quaternion().setFromEuler(new THREE.Euler(pitch * Math.PI / 180, yaw * Math.PI / 180, 0, 'YXZ'))
    const c = world.createCollider(R.ColliderDesc.cuboid(w / 2, h / 2, d / 2).setTranslation(x, y, z).setRotation(q).setFriction(0.8).setCollisionGroups(grp(G_WORLD)), fixed)
    surfOf.set(c.handle, surface || surfaceOf(key))
    let m = null
    if (mesh) {
      if (built) { m = fmesh(boxGeo(w, h, d), key, style); m.position.set(x, y, z); m.quaternion.copy(q); m.castShadow = m.receiveShadow = shadowsOn(quality); m.userData.ownGeo = true; root.add(m) }
      else { const e = new THREE.Euler().setFromQuaternion(q); statics.box(w, h, d, key, [x, y, z], [e.x, e.y, e.z]) }
    }
    if (cover && h >= 0.9 && !pitch) for (const [lx, lz] of [[w / 2 + 0.55, 0], [-w / 2 - 0.55, 0], [0, d / 2 + 0.55], [0, -d / 2 - 0.55]]) {
      const cs = Math.cos(yaw * Math.PI / 180), sn = Math.sin(yaw * Math.PI / 180)
      const px = x + lx * cs + lz * sn, pz = z - lx * sn + lz * cs, l = Math.hypot(lx, lz)
      coverPts.push({ x: px, y: y - h / 2, z: pz, nx: (lx * cs + lz * sn) / l, nz: (-lx * sn + lz * cs) / l, h, used: null })
    }
    return { collider: c, mesh: m }
  }
  const fmatKnown = k => ['gunmetal', 'gunblack', 'polymer', 'tan', 'wood', 'crate', 'pickup'].includes(k)
  // Kollision für eigene Meshes: Box-Geometrie → Quader, sonst Dreiecksnetz (auch InstancedMesh). Für Bau-Kit: Wände, Böden, Treppen.
  function addCollider(o, { cover = true, surface } = {}) {
    if (!o?.isObject3D) return addBox({ ...o, mesh: o.mesh ?? false })
    o.updateMatrixWorld(true)
    const out = o.userData.colliders || (o.userData.colliders = [])
    const M = new THREE.Matrix4(), IM = new THREE.Matrix4(), p = new THREE.Vector3(), q = new THREE.Quaternion(), s = new THREE.Vector3(), v = new THREE.Vector3()
    o.traverse(m => {
      if (!m.isMesh || !m.geometry?.attributes.position || m.userData.noCollide) return
      const n = m.isInstancedMesh ? m.count : 1
      const surf = surface || surfaceOf(m.userData.footMat || m.userData.matOpts?.texSet?.dir || m.userData.role)
      for (let i = 0; i < n; i++) {
        M.copy(m.matrixWorld); if (m.isInstancedMesh) { m.getMatrixAt(i, IM); M.multiply(IM) }
        const gp = m.geometry.parameters
        if (m.geometry.type === 'BoxGeometry' && gp) {
          M.decompose(p, q, s)
          const c = world.createCollider(R.ColliderDesc.cuboid(Math.abs(gp.width * s.x) / 2, Math.abs(gp.height * s.y) / 2, Math.abs(gp.depth * s.z) / 2).setTranslation(p.x, p.y, p.z).setRotation(q).setCollisionGroups(grp(G_WORLD)), fixed)
          surfOf.set(c.handle, surf); out.push(c)
          const h = gp.height * s.y
          if (cover && h >= 0.9 && Math.abs(q.x) < 0.02 && Math.abs(q.z) < 0.02) {
            const yaw = 2 * Math.atan2(q.y, q.w), cs = Math.cos(yaw), sn = Math.sin(yaw), w = gp.width * s.x, d = gp.depth * s.z
            for (const [lx, lz] of [[w / 2 + 0.55, 0], [-w / 2 - 0.55, 0], [0, d / 2 + 0.55], [0, -d / 2 - 0.55]]) { const l = Math.hypot(lx, lz); coverPts.push({ x: p.x + lx * cs + lz * sn, y: p.y - h / 2, z: p.z - lx * sn + lz * cs, nx: (lx * cs + lz * sn) / l, nz: (-lx * sn + lz * cs) / l, h, used: null }) }
          }
        } else {
          const pa = m.geometry.attributes.position, idx = m.geometry.index
          const vs = new Float32Array(pa.count * 3)
          for (let k = 0; k < pa.count; k++) { v.fromBufferAttribute(pa, k).applyMatrix4(M); vs[k * 3] = v.x; vs[k * 3 + 1] = v.y; vs[k * 3 + 2] = v.z }
          const is = idx ? new Uint32Array(idx.array) : Uint32Array.from({ length: pa.count }, (_, k) => k)
          if (is.length / 3 > 200000) continue
          const c = world.createCollider(R.ColliderDesc.trimesh(vs, is).setCollisionGroups(grp(G_WORLD)), fixed)
          surfOf.set(c.handle, surf); out.push(c)
        }
      }
    })
    return out
  }
  function addObject(obj, o = {}) {
    if (!obj?.isObject3D) throw new Error('g.add braucht ein 3D-Objekt (z. B. g.build.crate())')
    if (o.x != null || o.z != null) { const x = o.x ?? 0, z = o.z ?? 0; obj.position.set(x, o.y ?? groundY(x, z), z) }
    if (o.yaw != null) obj.rotation.y = o.yaw * Math.PI / 180
    root.add(obj)
    obj.traverse(m => { if (m.isMesh) { if (m.userData.role) m.material = makeMat(m); m.castShadow = m.receiveShadow = shadowsOn(quality) } })
    if (m0(obj)) restyle(obj, style)
    settleTree(obj)
    if (o.solid) addCollider(obj, { cover: o.cover !== false })
    if (o.cull > 0) culls.push({ obj, d: o.cull, c: new THREE.Box3().setFromObject(obj).getCenter(new THREE.Vector3()) })
    return obj
  }
  const m0 = obj => { let f = false; obj.traverse(m => { if (m.userData.footMat) f = true }); return f }
  function removeObject(obj) {
    if (!obj) return
    for (const c of obj.userData.colliders || []) { surfOf.delete(c.handle); world.removeCollider(c, false) }
    delete obj.userData.colliders
    const i = culls.findIndex(c => c.obj === obj); if (i >= 0) culls.splice(i, 1)
    obj.parent?.remove(obj)
  }
  let makeMat = () => new THREE.MeshBasicMaterial()
  let built = false
  function buildWorld() {
    const M = worldModel
    if (M) {
      root.add(M.obj); M.obj.updateMatrixWorld(true)
      const { vertices, indices } = collectTriangles(M.obj, W.model?.maxTriangles || 300000)
      const c = world.createCollider(R.ColliderDesc.trimesh(vertices, indices).setCollisionGroups(grp(G_WORLD)), fixed); surfOf.set(c.handle, 'stein')
    } else if (W.viertel || W.haeuser) {
      // Bau-Kit: Stadtviertel/Häuser bringen Boden, Wände, Treppen, Türen mit
      // Deckungspunkte mit Höhe (y = Unterkante des Möbels/Autos): Gegner wählen nur Punkte auf ihrer Etage
      const addCov = (x, z, w, d, yaw, h, y, pts) => { const cs = Math.cos(yaw * Math.PI / 180), sn = Math.sin(yaw * Math.PI / 180); for (const [lx, lz, ax, az] of pts || [[w / 2 + 0.55, 0, 1, 0], [-w / 2 - 0.55, 0, -1, 0], [0, d / 2 + 0.55, 0, 1], [0, -d / 2 - 0.55, 0, -1]]) coverPts.push({ x: x + lx * cs + lz * sn, y, z: z - lx * sn + lz * cs, nx: ax * cs + az * sn, nz: -ax * sn + az * cs, h, used: null }) }
      bau = buildBau({ W, tier: quality, R, world, root, group: tag => grp(tag === 'glas' ? G_GLASS : G_WORLD), surfOf, cover: addCov })
      for (const a of bau.city?.autos || []) { a.hp = CAR.hp; a.state = 'heil'; a.t = a.fxT = 0; a.skip = new Set((a.cols || []).map(c => c.handle)); for (const h of a.skip) carOf.set(h, a); cars.push(a) }
      bau.setNacht(W.nacht ?? ZT?.nacht ?? 0); bau.setNass(W.nass)
      // Gelände: im Viertel unter dem Asphalt, bei einzelnen Häusern auf Straßenhöhe (0), damit die Stufe vor der Haustür klein bleibt
      const gy0 = W.viertel ? -0.1 : 0
      const c = world.createCollider(R.ColliderDesc.cuboid(4000, 0.5, 4000).setTranslation(0, gy0 - 0.5, 0).setCollisionGroups(grp(G_WORLD)), fixed); surfOf.set(c.handle, W.viertel ? 'stein' : surfaceOf(groundTex?.spec?.texture || (typeof W.ground === 'string' ? W.ground : W.ground?.texture) || 'beton'))
      // Boden ringsum (unter dem Straßen-Asphalt, sichtbar nur außerhalb des Viertels)
      const ground = new THREE.Mesh(new THREE.PlaneGeometry(1600, 1600), new THREE.MeshBasicMaterial())
      ground.rotation.x = -Math.PI / 2; ground.position.y = W.viertel ? -0.07 : 0; ground.userData.role = 'ground'; ground.userData.matOpts = { repeat: 200 }; ground.userData.castShadow = false
      root.add(ground); groundMesh = ground; groundSize = 1600; applyGroundTex()
      const b = bau.bounds, m = W.rand ?? 2 // unsichtbarer Rand
      for (const [x, z, w, d] of [[(b.x0 + b.x1) / 2, b.z0 + m, b.x1 - b.x0, 1], [(b.x0 + b.x1) / 2, b.z1 - m, b.x1 - b.x0, 1], [b.x0 + m, (b.z0 + b.z1) / 2, 1, b.z1 - b.z0], [b.x1 - m, (b.z0 + b.z1) / 2, 1, b.z1 - b.z0]]) addBox({ x, z, y: 10, w, h: 20, d, mesh: false, cover: false })
    } else {
      const c = world.createCollider(R.ColliderDesc.cuboid(half + 30, 0.5, half + 30).setTranslation(0, -0.5, 0).setFriction(1).setCollisionGroups(grp(G_WORLD)), fixed)
      surfOf.set(c.handle, surfaceOf(groundTex?.spec?.texture || (typeof W.ground === 'string' ? W.ground : W.ground?.texture) || 'beton'))
      const floor = W.island ? new THREE.CircleGeometry(half, 64) : new THREE.PlaneGeometry(size + 60, size + 60)
      const ground = new THREE.Mesh(floor, new THREE.MeshBasicMaterial())
      if (W.island) {
        const sea = new THREE.Mesh(new THREE.PlaneGeometry(1400, 1400), new THREE.MeshStandardMaterial({ color: 0x174457, roughness: 0.32 }))
        sea.rotation.x = -Math.PI / 2; sea.position.y = -0.08; sea.userData.ownGeo = sea.userData.ownMat = true; root.add(sea)
        for (let i = 0; i < 32; i++) {
          const a = i * Math.PI / 16
          addBox({ x: Math.sin(a) * half, z: Math.cos(a) * half, w: half * 0.21, h: 4, d: 0.5, yaw: i * 11.25, mesh: false, cover: false })
        }
      }
      ground.rotation.x = -Math.PI / 2; ground.userData.role = 'ground'; ground.userData.matOpts = { repeat: (size + 60) / 8 }; ground.userData.castShadow = false
      root.add(ground); groundMesh = ground; applyGroundTex()
      if (W.walls !== false) { // Rand: Betonmauer
        const h = W.wallHeight || 3.2
        for (const [x, z, w, d] of [[0, half, size + 1, 1], [0, -half, size + 1, 1], [half, 0, 1, size + 1], [-half, 0, 1, size + 1]]) addBox({ x, z, w, h, d, mat: W.wallMat || 'lib:betonstein_wand', cover: false })
      }
    }
    // Blöcke aus dem Spec: { pos: [x, z], size: [w, h, d], yaw, mat } · { type: 'stairs', pos, yaw, width, steps, rise, run, mat } · { type: 'ramp', pos, yaw, size: [w, h, l] }
    for (const b of W.blocks || []) placeBlock(b)
    // Zufällige Deckung: Betonblöcke, Kistenstapel, Container
    for (let i = 0, n = W.cover || 0; i < n; i++) {
      let x = 0, z = 0
      for (let k = 0; k < 30; k++) { x = (rnd() - 0.5) * (size - 12); z = (rnd() - 0.5) * (size - 12); if (Math.hypot(x - spawn.x, z - spawn.z) > 7 && coverPts.every(c => Math.hypot(c.x - x, c.z - z) > 3.2)) break }
      const kind = rnd(), yaw = Math.round(rnd() * 4) * 45
      if (kind < 0.45) placeBlock({ pos: [x, z], size: [2.4, 1.15, 0.6], yaw, mat: 'lib:beton_glatt' })
      else if (kind < 0.8) { placeBlock({ pos: [x, z], size: [1.2, 1.2, 1.2], yaw, mat: 'crate' }); if (rnd() < 0.6) placeBlock({ pos: [x + 1.25, z], size: [1.2, 1.2, 1.2], yaw, mat: 'crate' }); if (rnd() < 0.5) placeBlock({ pos: [x, z], y: 1.8, size: [1.2, 1.2, 1.2], yaw: yaw + 20, mat: 'crate', cover: false }) }
      else placeBlock({ pos: [x, z], size: [6, 2.6, 2.4], yaw, mat: 'lib:wellblech' })
    }
    // Statische Blöcke je Material zu einem Mesh
    for (const list of Object.values(statics.merged())) for (const [geo, key] of list) { const m = fmesh(geo, key, style); m.castShadow = m.receiveShadow = shadowsOn(quality); m.userData.static = true; root.add(m) }
    built = true
  }
  function placeBlock(b) {
    const [x, z] = b.pos || [0, 0], yaw = b.yaw || 0, mat = b.mat || 'lib:beton_roh'
    if (b.type === 'stairs') {
      const n = b.steps || 8, rise = b.rise || 0.18, run = b.run || 0.3, w = b.width || 1.6
      const cs = Math.cos(yaw * Math.PI / 180), sn = Math.sin(yaw * Math.PI / 180)
      for (let i = 0; i < n; i++) { const l = i * run + run / 2, h = rise * (i + 1); addBox({ x: x + sn * l, z: z + cs * l, y: h / 2, w, h, d: run, yaw, mat, cover: false }) }
      return
    }
    if (b.type === 'ramp') {
      const [w, h, l] = b.size || [3, 1.5, 6], ang = Math.atan2(h, l), len = Math.hypot(h, l)
      const cs = Math.cos(yaw * Math.PI / 180), sn = Math.sin(yaw * Math.PI / 180)
      addBox({ x: x + sn * l / 2, z: z + cs * l / 2, y: h / 2 - Math.cos(ang) * 0.15, w, h: 0.3, d: len, yaw, pitch: -ang * 180 / Math.PI, mat, cover: false })
      return
    }
    const [w, h, d] = b.size || [2, 1.2, 0.6]
    addBox({ x, z, y: b.y != null ? b.y : (b.h0 || 0) + h / 2, w, h, d, yaw, mat, cover: b.cover !== false })
  }
  let groundSize = 0
  function groundRepeat() { const gs = groundTex?.spec || {}; return gs.repeat > 0 ? gs.repeat : (groundSize || size + 60) / (gs.tile > 0 ? gs.tile : 4) }
  function applyGroundTex() {
    if (!groundMesh) return
    const o = groundMesh.userData.matOpts
    if (groundTex) { o.texSet = groundTex.set; o.texRepeat = groundRepeat() } else { delete o.texSet; delete o.texRepeat }
    const old = groundMesh.material; groundMesh.material = settleMat(makeMat(groundMesh)); old?.dispose?.()
  }

  // ---------- Spieler ----------
  const pd = P()
  const sp0 = Array.isArray(pd.spawn) ? pd.spawn : [0, -half + 6]
  const spawn = { x: sp0[0], z: sp0[1], yaw: (pd.yaw ?? 180) * Math.PI / 180 }
  const STAND = 0.55, CROUCH = 0.25, RAD = 0.33
  const cc = world.createCharacterController(0.02)
  cc.setUp({ x: 0, y: 1, z: 0 }); cc.enableAutostep(0.38, 0.12, false); cc.enableSnapToGround(0.35)
  cc.setMaxSlopeClimbAngle(48 * Math.PI / 180); cc.setMinSlopeSlideAngle(55 * Math.PI / 180); cc.setSlideEnabled(true); cc.setApplyImpulsesToDynamicBodies(true)
  const ecc = world.createCharacterController(0.02) // Gegner
  ecc.setUp({ x: 0, y: 1, z: 0 }); ecc.enableAutostep(0.4, 0.1, false); ecc.enableSnapToGround(0.4); ecc.setMaxSlopeClimbAngle(50 * Math.PI / 180); ecc.setSlideEnabled(true)
  let pl = null
  const loadout = () => { const l = spec.loadout?.weapons || ['pistole', 'gewehr', 'schrotflinte', 'scharfschuetze', 'raketenwerfer', 'granate']; return l.filter(id => WEAPONS[id]) }
  const spawnY = () => spawn.y != null ? groundY(spawn.x, spawn.z, spawn.y + 1.2) : groundY(spawn.x, spawn.z)
  // Ohne player.spawn in Stadt/Haus: auf eine Kreuzung im Viertel bzw. vor die Haustür des ersten Hauses (nie aufs Dach)
  function bauSpawn() {
    const b = bau.bounds, c = { x: (b.x0 + b.x1) / 2, z: (b.z0 + b.z1) / 2 }
    let p = null
    if (bau.city) {
      const want = { x: c.x, z: b.z0 + (b.z1 - b.z0) * 0.3 }
      for (const st of bau.city.strassen) for (const q of [st.a, st.b]) if (!p || Math.hypot(q[0] - want.x, q[1] - want.z) < Math.hypot(p.x - want.x, p.z - want.z)) p = { x: q[0], z: q[1] }
    } else if (bau.houses[0]?.spawns?.[0]) { const s0 = bau.houses[0].spawns[0]; p = { x: s0.pos[0], y: s0.pos[1], z: s0.pos[2] }; c.x = bau.houses[0].group.position.x; c.z = bau.houses[0].group.position.z }
    if (!p) return null
    if (pd.yaw == null) p.yaw = Math.atan2(-(c.x - p.x), -(c.z - p.z))
    return p
  }
  function makePlayer(st) {
    const y = spawnY()
    const body = world.createRigidBody(R.RigidBodyDesc.kinematicPositionBased().setTranslation(spawn.x, y + 0.9 + 0.05, spawn.z))
    const col = world.createCollider(R.ColliderDesc.capsule(STAND, RAD).setCollisionGroups(grp(G_PLAYER)), body)
    const weapons = loadout(), ammo = {}
    for (const id of weapons) { const w = weaponStats(spec, id); ammo[id] = { mag: w.mag, reserve: w.reserve } }
    const start = Math.max(0, weapons.indexOf(spec.loadout?.start))
    pl = {
      type: 'player', body, col, pos: new THREE.Vector3(spawn.x, y + 0.05, spawn.z), vel: new THREE.Vector3(), yaw: spawn.yaw, pitch: 0, punch: new THREE.Vector2(),
      hp: pd.hp, maxHp: pd.hp, alive: true, grounded: true, crouch: 0, crouched: false, stamina: 1, sprint: false, ads: 0, weapons, cur: start, ammo, modes: {},
      reloadT: 0, reloadTotal: 0, fireCd: 0, burst: 0, trig: false, pumpT: 0, swapT: 0, lastHurt: -99, bob: 0, bobAmt: 0, dip: 0, lastStep: 0, bloom: 0, shots: 0, nadeHeld: false, deadT: 0, fallV: 0,
      prev: new THREE.Vector3(), prevAds: 0, prevBob: 0, stepOff: 0, stepNew: 0, wantT: 0,
    }
    if (st?.p) { pl.pos.set(...st.p); body.setTranslation({ x: st.p[0], y: st.p[1] + 0.9, z: st.p[2] }, true); pl.yaw = st.yaw ?? pl.yaw; pl.pitch = st.pitch ?? 0; pl.hp = st.hp ?? pl.hp; for (const [k, v] of Object.entries(st.ammo || {})) if (pl.ammo[k]) Object.assign(pl.ammo[k], v); if (st.weapon) pl.cur = Math.max(0, weapons.indexOf(st.weapon)) }
    keepPrev()
  }
  const curId = () => pl.weapons[pl.cur]
  const stats = () => weaponStats(spec, curId())
  const eyeH = () => lerp(1.62, 1.02, pl.crouch)
  const tmpQ = new THREE.Quaternion()
  function aimDir(out, extraYaw = 0, extraPitch = 0) {
    const yw = pl.yaw + pl.punch.x + extraYaw, pt = pl.pitch + pl.punch.y + extraPitch
    return out.set(-Math.sin(yw) * Math.cos(pt), Math.sin(pt), -Math.cos(yw) * Math.cos(pt))
  }
  function standBlocked() {
    let hit = false
    const p = pl.body.translation()
    world.intersectionsWithShape({ x: p.x, y: p.y + 0.02, z: p.z }, { x: 0, y: 0, z: 0, w: 1 }, new R.Capsule(STAND, RAD - 0.03), () => { hit = true; return false }, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_ENEMY), pl.col)
    return hit
  }
  function setCrouch(c) {
    if (c === pl.crouched) return
    if (!c && standBlocked()) return
    pl.crouched = c
    pl.col.setHalfHeight(c ? CROUCH : STAND); pl.col.setTranslationWrtParent({ x: 0, y: c ? -(STAND - CROUCH) : 0, z: 0 })
  }
  function movePlayer(dt, I) {
    const p = P(), w = curW
    const fwd = new THREE.Vector3(-Math.sin(pl.yaw), 0, -Math.cos(pl.yaw)), right = new THREE.Vector3(Math.cos(pl.yaw), 0, -Math.sin(pl.yaw))
    let mx = I.mx, my = I.my; const ml = Math.hypot(mx, my); if (ml > 1) { mx /= ml; my /= ml }
    setCrouch(!!I.crouch)
    // Zielen und Schießen gehen vor: wer bei gehaltenem Shift zielt oder feuert, hört sofort auf zu sprinten
    const sprintOk = I.sprint && my > 0.3 && !pl.crouched && !I.aim && !I.fire
    pl.sprint = sprintOk && ((pl.ads < 0.3 && pl.reloadT <= 0 && pl.stamina > 0.05 && pl.grounded) || (pl.sprint && pl.stamina > 0))
    if (p.stamina > 0) pl.stamina = clamp(pl.stamina + (pl.sprint ? -dt / p.stamina : dt / (p.stamina * 1.5)), 0, 1)
    let spd = p.speed * (pl.sprint ? p.sprint : 1) * (pl.crouched ? p.crouch : 1) * lerp(1, 0.55, pl.ads) * (w?.mobility ?? 1)
    const tx = (right.x * mx + fwd.x * my) * spd, tz = (right.z * mx + fwd.z * my) * spd
    const acc = pl.grounded ? (ml > 0.05 ? 62 : 46) : 6
    const dvx = tx - pl.vel.x, dvz = tz - pl.vel.z, dl = Math.hypot(dvx, dvz), st = Math.min(dl, acc * dt)
    if (dl > 1e-6) { pl.vel.x += dvx / dl * st; pl.vel.z += dvz / dl * st }
    if (I.jump && pl.grounded && !pl.jumpLock) { pl.vel.y = p.jump; pl.grounded = false; pl.jumpLock = true; if (pl.crouched) setCrouch(false) }
    if (!I.jump) pl.jumpLock = false
    pl.vel.y -= p.gravity * dt
    const wasGround = pl.grounded, vy0 = pl.vel.y
    const want = { x: pl.vel.x * dt, y: pl.vel.y * dt, z: pl.vel.z * dt }
    cc.computeColliderMovement(pl.col, want, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_ENEMY | G_PROP | G_GLASS))
    const mv = cc.computedMovement()
    pl.grounded = cc.computedGrounded()
    if (cc.numComputedCollisions() > 0) { pl.vel.x = mv.x / dt; pl.vel.z = mv.z / dt }
    if (pl.grounded && pl.vel.y < 0) pl.vel.y = -0.5
    if (want.y > 0 && mv.y < want.y * 0.5) pl.vel.y = Math.min(pl.vel.y, 0) // Kopf gestoßen
    const b = pl.body.translation()
    const nx = b.x + mv.x, ny = b.y + mv.y, nz = b.z + mv.z
    pl.body.setNextKinematicTranslation({ x: nx, y: ny, z: nz })
    pl.pos.set(nx, ny - 0.9, nz)
    if (wasGround && pl.grounded && Math.abs(mv.y) > 0.05) { const o = pl.stepOff; pl.stepOff = clamp(o - mv.y, -0.4, 0.4); pl.stepNew = pl.stepOff - o } // Bordstein/Treppe: Kamera gleitet statt zu springen
    if (pl.grounded && !wasGround && vy0 < -3.5) {
      pl.dip = Math.min(0.2, -vy0 * 0.016); sfx.land(Math.min(1, -vy0 / 10)); fx.shake(Math.min(0.15, -vy0 * 0.01))
      if (vy0 < -13) hurtPlayer((-vy0 - 13) * 7, null, 'fall')
    }
    if (ny < -30) { pl.body.setTranslation({ x: spawn.x, y: spawnY() + 1, z: spawn.z }, true); pl.vel.set(0, 0, 0) }
    // Schritte
    const hs = Math.hypot(pl.vel.x, pl.vel.z)
    if (pl.grounded && hs > 0.5) {
      const before = Math.floor(pl.bob / Math.PI)
      pl.bob += dt * hs * (pl.sprint ? 1.55 : 1.9)
      if (Math.floor(pl.bob / Math.PI) !== before) { const s = underfoot(); sfx.step(s, (pl.crouched ? 0.35 : pl.sprint ? 1 : 0.7), ((Math.floor(pl.bob / Math.PI) % 2) ? 0.15 : -0.15)) }
    }
    pl.bobAmt = lerp(pl.bobAmt, pl.grounded ? Math.min(1, hs / 5) : 0, 1 - Math.exp(-dt * 8))
  }
  function underfoot() {
    down.origin = { x: pl.pos.x, y: pl.pos.y + 0.3, z: pl.pos.z }; down.dir = { x: 0, y: -1, z: 0 }
    const h = world.castRay(down, 1, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD))
    return (h && surfOf.get(h.collider.handle)) || 'stein'
  }

  // ---------- Gegner ----------
  const byCol = new Map() // Collider-Handle → { e, head }
  let squad = W.squad || (styleBase(style) === 'realistic' ? 'stadt' : 'wald')
  // area = [[x, z], …] (Ort daraus wählen, möglichst außer Sicht) · alert = weiß sofort, wo der Spieler ist · hunt = verliert die Spur nie
  // typ = 'soldat' | 'schwer' (Panzerplatten, lange Salven, langsam) | 'sturm' (schnell, drängt nach vorn)
  function spawnEnemy({ pos, yaw, patrol, hp, squad: sq, hold, area, alert, hunt, typ } = {}) {
    const e0 = E(), TY = TYPEN[typ] || TYPEN.soldat
    sq ||= TY.squad; hp ??= (e0.hp + g.wave * 6) * (TY.hp || 1)
    let x, z
    let y0 = null // pos: [x, z] (Boden von oben) oder [x, y, z] (z. B. im Haus, Boden unter y)
    if (pos?.length === 3) [x, y0, z] = pos
    else if (pos) [x, z] = pos
    else { const s = spawnPoint(area); x = s.x; z = s.z; if (s.y != null) y0 = s.y }
    const y = y0 != null ? groundY(x, z, y0 + 1.2) : groundY(x, z)
    const body = world.createRigidBody(R.RigidBodyDesc.kinematicPositionBased().setTranslation(x, y + 0.82, z))
    const col = world.createCollider(R.ColliderDesc.capsule(0.45, 0.3).setCollisionGroups(grp(G_ENEMY)), body)
    const head = world.createCollider(R.ColliderDesc.ball(0.15).setTranslation(0, 0.81, 0).setSensor(true).setCollisionGroups(grp(G_HEAD)), body)
    const mesh = buildSoldier(style, squadFor(sq || squad, style)); mesh.scale.setScalar(TY.gross || 1); root.add(mesh)
    mesh.traverse(o => { if (o.isMesh) { o.castShadow = shadowsOn(quality); o.receiveShadow = shadowsOn(quality) } })
    const yy = yaw != null ? yaw * Math.PI / 180 : Math.atan2(pl.pos.x - x, pl.pos.z - z)
    const e = {
      type: 'enemy', alive: true, typ: TYPEN[typ] ? typ : 'soldat', art: TY, hp, maxHp: hp, body, col, head, mesh, pos: new THREE.Vector3(x, y, z), vel: new THREE.Vector3(), vy: 0,
      yaw: yy, wantYaw: yy, state: 'patrol', t: 0, react: 0, patrol: (patrol || []).map(([a, b]) => new THREE.Vector3(a, 0, b)), pi: 0, hold: !!hold,
      fireCd: 1 + rnd(), burst: 0, seeT: 0, sees: false, lookT: rnd() * 0.2, last: null, cover: null, crouch: 0, crouched: false, strafe: rnd() < 0.5 ? 1 : -1, decideT: 0, stuck: 0, goal: null,
      anim: { walk: 0, phase: rnd() * 6, crouch: 0, aim: 0, pitch: 0, hitT: 0, hitSide: 1, dead: 0, deadDir: 1, deadSide: 0 }, deadT: 0, flashT: 0, tags: new Set(),
      prev: new THREE.Vector3(x, y, z), prevYaw: yy, squad: sq || squad, hunt: !!hunt, huntT: 0, route: null, routeT: 0, lostT: 99, dodgeT: -1, dodgeS: 1, blockN: 0, flank: Math.floor(rnd() * 3) - 1,
    }
    byCol.set(col.handle, { e, head: false }); byCol.set(head.handle, { e, head: true })
    enemies.add(e)
    if (alert) alertEnemy(e, pl.pos, 0.2 + rnd() * 0.5)
    return e
  }
  // Wellen-Gegner: enemies.spawns ([x, z] oder [x, y, z]) · Stadt: Gehweg-/Hof-Plätze des Viertels · sonst Zufall auf dem Boden
  // (nie auf Dächern: Punkte über Gebäuden fallen weg), bevorzugt weit weg und außer Sicht
  function spawnPoint(area) {
    let list = area?.length ? area : spec.enemies?.spawns, own = !!list?.length
    if (!own && bau?.city) list = bau.city.spawns.filter(s => s.art === 'gehweg' || s.art === 'hof').map(s => s.pos)
    const b = bau?.bounds, m = (W.rand ?? 2) + 2
    const rx = () => b ? b.x0 + m + rnd() * (b.x1 - b.x0 - 2 * m) : (rnd() - 0.5) * (size - 8)
    const rz = () => b ? b.z0 + m + rnd() * (b.z1 - b.z0 - 2 * m) : (rnd() - 0.5) * (size - 8)
    let best = null, bestS = -1
    for (let k = 0; k < 24; k++) {
      const c = list?.length ? list[Math.floor(rnd() * list.length)] : [rx(), rz()]
      const x = c[0], z = c[c.length - 1], d = Math.hypot(x - pl.pos.x, z - pl.pos.z)
      if (!own && d < 22) continue
      const gy = c.length === 3 ? groundY(x, z, c[1] + 1.2) : groundY(x, z)
      if (!own && !list?.length && bau && gy > 0.6) continue // Dach/Gebäude
      let blocked = false
      world.intersectionsWithShape({ x, y: gy + 0.9, z }, { x: 0, y: 0, z: 0, w: 1 }, new R.Capsule(0.45, 0.32), () => { blocked = true; return false }, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_ENEMY | G_PLAYER))
      if (blocked) continue
      const hidden = !losTo({ x, y: gy + 1.5, z }, eyePos())
      const s = d + (hidden ? 40 : 0) + rnd() * 5
      if (s > bestS) { bestS = s; best = { x, y: gy, z } }
    }
    return best || (area?.length ? { x: area[0][0], z: area[0][area[0].length - 1] } : { x: -spawn.x, z: -spawn.z })
  }
  // Weg durch die Stadt: über die Straßenachsen (Kreuzung für Kreuzung) statt quer in die Häuser hinein
  let axes = null
  function streetRoute(e, to) {
    const st = bau?.city?.strassen; if (!st?.length) return []
    if (!axes) { const xs = new Set(), zs = new Set(); for (const s of st) s.a[0] === s.b[0] ? xs.add(s.a[0]) : zs.add(s.a[1]); axes = { xs: [...xs], zs: [...zs] } }
    const next = (l, v) => l.reduce((b, a) => Math.abs(a - v) < Math.abs(b - v) ? a : b, l[0] ?? v)
    const at = p => { const x = next(axes.xs, p.x), z = next(axes.zs, p.z), dx = Math.abs(x - p.x), dz = Math.abs(z - p.z); return { x, z, v: dx <= dz, d: Math.min(dx, dz) } }
    const A = at(e.pos), B = at(to), out = [], j = e.flank * 2.2
    const push = (x, z) => out.push(new THREE.Vector3(x + j, 0, z + j))
    if (A.d > 7) A.v ? push(A.x, e.pos.z) : push(e.pos.x, A.z) // aus Hof/Haus erst auf die Straße
    if (A.v && B.v) { if (A.x !== B.x) { const z = axes.zs.reduce((b, a) => Math.abs(a - e.pos.z) + Math.abs(a - to.z) < Math.abs(b - e.pos.z) + Math.abs(b - to.z) ? a : b); push(A.x, z); push(B.x, z) } }
    else if (!A.v && !B.v) { if (A.z !== B.z) { const x = axes.xs.reduce((b, a) => Math.abs(a - e.pos.x) + Math.abs(a - to.x) < Math.abs(b - e.pos.x) + Math.abs(b - to.x) ? a : b); push(x, A.z); push(x, B.z) } }
    else A.v ? push(A.x, B.z) : push(B.x, A.z)
    return out
  }
  const ray = new R.Ray({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: 1 })
  const eyeV = new THREE.Vector3()
  const eyePos = () => eyeV.set(pl.pos.x, pl.pos.y + eyeH(), pl.pos.z)
  // Schüsse starten genau dort, wo das letzte Bild gezeichnet wurde (ohne Wackeln) – Treffer sitzen auf der Visierspitze
  const viewEye = new THREE.Vector3(0, -1e6, 0)
  const shotEye = () => { const e = eyePos(); return viewEye.distanceTo(e) < 0.5 ? viewEye.clone() : e.clone() }
  // freie Sicht von a nach b (nur Welt blockiert; skip = Set von Collider-Handles, die nicht zählen)
  function losTo(a, b, skip) {
    const dx = b.x - a.x, dy = b.y - a.y, dz = b.z - a.z, d = Math.hypot(dx, dy, dz)
    if (d < 1e-3) return true
    ray.origin = { x: a.x, y: a.y, z: a.z }; ray.dir = { x: dx / d, y: dy / d, z: dz / d }
    const h = world.castRay(ray, d, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD), undefined, undefined, skip ? c => !skip.has(c.handle) : undefined)
    return !h || h.timeOfImpact > d - 0.2
  }
  function alertEnemy(e, from, delay = null) {
    if (!e.alive) return
    e.last = from.clone ? from.clone() : new THREE.Vector3(from.x, from.y, from.z)
    if (e.state === 'patrol') { e.state = 'alert'; e.react = delay ?? E().reaction * (0.7 + rnd() * 0.6); e.hold = false }
  }
  function findCover(e) {
    if (!E().cover) return null
    const pp = pl.pos
    let best = null, bd = 1e9
    for (const c of coverPts) {
      if (c.used && c.used !== e && c.used.alive) continue
      if (c.blockT > g.time) continue // zuletzt nicht erreichbar
      if (c.y != null && Math.abs(c.y - e.pos.y) > 1.5) continue // andere Etage / Dach
      const de = Math.hypot(c.x - e.pos.x, c.z - e.pos.z), dp = Math.hypot(c.x - pp.x, c.z - pp.z)
      if (de > 16 || dp < 6) continue
      // Deckung zeigt vom Spieler weg (Block liegt zwischen Punkt und Spieler)
      const toP = ((pp.x - c.x) * -c.nx + (pp.z - c.z) * -c.nz) / dp
      if (toP < 0.55) continue
      const y = c.y ?? groundY(c.x, c.z)
      if (losTo({ x: c.x, y: y + Math.min(0.95, (c.h ?? 1.2) - 0.15), z: c.z }, { x: pp.x, y: pp.y + 1.2, z: pp.z })) continue
      if (!losTo({ x: c.x, y: y + 1.22, z: c.z }, { x: pp.x, y: pp.y + 1.25, z: pp.z })) continue // im Stehen muss man drüberschießen können
      const s = de + dp * 0.2
      if (s < bd) { bd = s; best = c }
    }
    return best
  }
  function stepEnemy(e, dt, i) {
    const e0 = E()
    if (!e.alive) {
      e.deadT += dt; e.anim.dead = Math.min(1.2, e.anim.dead + dt * 1.6)
      if (e.deadT > 14) { e.pos.y -= dt * 0.25; if (e.deadT > 18) removeEnemy(e) }
      return
    }
    e.t += dt; e.anim.hitT -= dt; e.flashT -= dt; e.supp = e.art.zaeh ? 0 : Math.max(0, (e.supp || 0) - dt)
    const pe = eyePos(), ep = { x: e.pos.x, y: e.pos.y + (e.crouched ? 1.05 : 1.55), z: e.pos.z }
    const dx = pl.pos.x - e.pos.x, dz = pl.pos.z - e.pos.z, dist = Math.hypot(dx, dz)
    // Sehen (gestaffelt, alle 0,15 s)
    e.lookT -= dt
    if (e.lookT <= 0) {
      e.lookT = 0.15
      const face = Math.abs(wrap(Math.atan2(dx, dz) - e.yaw))
      const inView = pl.alive && dist < e0.sight * (pl.crouched ? 0.75 : 1) && (face < 1.15 || dist < 7 || e.state !== 'patrol')
      e.sees = inView && (losTo(ep, pe) || losTo(ep, { x: pl.pos.x, y: pl.pos.y + 0.9, z: pl.pos.z }))
    }
    if (e.sees) { e.seeT += dt; e.last = pl.pos.clone(); e.lostT = 0; e.route = null; e.routeT = 0 }
    else {
      e.seeT = 0; e.lostT += dt
      if (e.hunt && e.state !== 'patrol' && (e.huntT -= dt) <= 0) { e.huntT = 3 + rnd() * 2; e.last = pl.pos.clone() }
    }
    const weit = !e0.infected && !e.sees && !!e.last && Math.hypot(e.last.x - e.pos.x, e.last.z - e.pos.z) > 12 // unterwegs zum Einsatzort
    // Zustände
    let goal = null, speed = 0, faceTo = null, wantCrouch = false
    if (e0.infected) {
      // Nahkampfangriff nur bei freier Sicht. Bei Hindernissen seitlich ausweichen.
      e.fireCd -= dt
      faceTo = pl.pos
      speed = e0.speed * (e.runner ? 1.48 : 1)
      goal = pl.pos
      if (e.stuck > 0.22) e.detour = 0.65
      if (e.detour > 0) {
        e.detour -= dt
        goal = { x: e.pos.x + dz * e.strafe, z: e.pos.z - dx * e.strafe }
      }
      if (dist < 1.48 && Math.abs(pl.pos.y - e.pos.y) < 1.5 && pl.alive && losTo(ep, pe)) {
        speed = 0
        if (e.fireCd <= 0) {
          e.fireCd = 1.1; e.anim.swipe = 0.42
          hurtPlayer(e0.damage, e, 'Infizierter')
        }
      }
      e.anim.swipe = Math.max(0, (e.anim.swipe || 0) - dt)
    } else if (e.state === 'patrol') {
      if (e.sees && e.seeT > 0.12) alertEnemy(e, pl.pos)
      if (!e.hold && e.patrol.length) {
        const t = e.patrol[e.pi % e.patrol.length]
        if (Math.hypot(t.x - e.pos.x, t.z - e.pos.z) < 0.8) { e.pi++; e.wait = 1 + rnd() * 2 }
        if ((e.wait -= dt) <= 0) { goal = t; speed = 1.45 }
      } else if (rnd() < dt * 0.3) e.wantYaw = e.yaw + (rnd() - 0.5) * 2
    } else if (e.state === 'alert') {
      faceTo = e.last; e.react -= dt
      if (e.react <= 0) { e.state = 'combat'; e.decideT = 0; e.fireCd = 0.15 + rnd() * 0.3 }
    } else {
      faceTo = e.last || pl.pos
      e.decideT -= dt
      if (e.decideT <= 0) {
        e.decideT = 1.8 + rnd() * 2
        if (e.cover && e.cover.used === e) e.cover.used = null
        e.cover = null
        if (weit && !(e.supp > 0)) { e.state = 'combat'; e.decideT = 0.6 } // erst hinlaufen, dann kämpfen
        else if ((!e.art.zaeh && !e.art.nah && e.hp < e.maxHp * 0.75 || e.supp > 0 || rnd() < (e.art.zaeh || e.art.nah ? 0.25 : 0.65)) &&(e.cover = findCover(e))) { e.cover.used = e; e.state = 'cover'; e.peekT = 1.2 + rnd(); e.decideT = 4 + rnd() * 3 }
        else { e.state = 'combat'; e.strafe = rnd() < 0.5 ? -e.strafe : e.strafe }
      }
      if (e.state === 'cover' && e.cover) {
        const c = e.cover, dc = Math.hypot(c.x - e.pos.x, c.z - e.pos.z)
        if (dc > 0.45) { goal = new THREE.Vector3(c.x, 0, c.z); speed = e0.speed * 1.1 }
        else {
          e.peekT -= dt
          // unter Beschuss unten bleiben – aber höchstens ~2 s am Stück, dann kurz hoch und zurückschießen
          e.upT = Math.max(0, (e.upT || 0) - dt)
          const pinned = e.supp > 0.4 && e.upT <= 0
          if (pinned) { e.pinT = (e.pinT || 0) + dt; if (e.pinT > 2.2) { e.pinT = 0; e.upT = 1.2 + rnd() * 0.5 } } else e.pinT = Math.max(0, (e.pinT || 0) - dt)
          wantCrouch = (e.peekT > 0 && e.upT <= 0) || pinned
          if (e.peekT < -1.3 - rnd() * 0.4) e.peekT = 1 + rnd() * 1.5
        }
      } else if (e.last) {
        const lx = e.last.x - e.pos.x, lz = e.last.z - e.pos.z, ld = Math.hypot(lx, lz) || 1
        if (!e.sees && ld > 3) {
          if ((e.routeT -= dt) <= 0 || !e.route) { e.routeT = 3.5 + rnd(); e.route = weit ? streetRoute(e, e.last) : [] }
          while (e.route.length && Math.hypot(e.route[0].x - e.pos.x, e.route[0].z - e.pos.z) < 2.4) e.route.shift()
          goal = e.route[0] || e.last; speed = e0.speed * (weit ? 1.25 : 1)
        }
        else {
          const want = ld > (e.art.nah ? 9 : 22) ? 1 : ld < (e.art.nah ? 4 : 9) ? -1 : 0
          goal = new THREE.Vector3(e.pos.x + (-lz / ld) * e.strafe * 3 + lx / ld * want * 3, 0, e.pos.z + (lx / ld) * e.strafe * 3 + lz / ld * want * 3); speed = e0.speed * 0.6
        }
      }
      // Schießen in Salven
      e.fireCd -= dt
      // Kurz nach Sichtverlust: ein paar ungezielte Feuerstöße auf die letzte bekannte Stelle (treffen nie, halten nur nieder)
      const blind = !e.sees && e.lostT < 3.5 && e.last, tx = blind ? e.last.x - e.pos.x : dx, tz = blind ? e.last.z - e.pos.z : dz
      if ((e.sees || blind) && pl.alive && !wantCrouch && e.fireCd <= 0 && Math.abs(wrap(Math.atan2(tx, tz) - e.yaw)) < 0.35) {
        // Mündung hinter Dach oder Mauer? Nicht ins eigene Versteck schießen, sondern besser hinstellen
        const mz = enemyMuzzle(e), frei = blind || losTo(mz, { x: pl.pos.x, y: pl.pos.y + (pl.crouched ? 0.8 : 1.25), z: pl.pos.z }) || losTo(mz, pe)
        if (!frei) {
          e.fireCd = 0.2
          if (++e.blockN > 4) { e.blockN = 0; if (e.cover) { e.cover.blockT = g.time + 10; e.cover.used = null; e.cover = null } e.state = 'combat'; e.decideT = 0.9; e.strafe *= -1 }
        } else {
          e.blockN = 0; enemyShoot(e, dist, blind)
          e.burst++
          if (e.burst >= e0.burst * (e.art.salve || 1) + Math.floor(rnd() * 3)) { e.burst = 0; e.fireCd = (blind ? 1.1 : 0.7) + rnd() * 0.9 } else e.fireCd = 0.11 + rnd() * 0.05
        }
      }
    }
    speed *= e.art.tempo || 1
    if (e.anim.hitT > 0.15 && !e.art.zaeh) speed *= 0.2 // Treffer: kurz ins Stocken
    // Ducken (Kopf-Kollider wandert mit)
    if (wantCrouch !== e.crouched) { e.crouched = wantCrouch; e.col.setHalfHeight(wantCrouch ? 0.22 : 0.45); e.col.setTranslationWrtParent({ x: 0, y: wantCrouch ? -0.23 : 0, z: 0 }); e.head.setTranslationWrtParent({ x: 0, y: wantCrouch ? 0.33 : 0.81, z: 0 }) }
    e.anim.crouch = lerp(e.anim.crouch, wantCrouch ? 1 : 0, 1 - Math.exp(-dt * 8))
    // Bewegen
    let vx = 0, vz = 0
    if (goal && speed > 0) { const gx = goal.x - e.pos.x, gz = goal.z - e.pos.z, gl = Math.hypot(gx, gz); if (gl > 0.2) {
      let ux = gx / gl, uz = gz / gl
      // Hindernis voraus (Auto, Tonne, Wand): seitlich vorbei, auf der freieren Seite (Infizierte haben ihr eigenes Ausweichen)
      e.dodgeT -= dt
      if (!e0.infected && e.dodgeT <= 0 && e.lookT === 0.15 && gl > 1.4) {
        const frei = a => { const c = Math.cos(a), s = Math.sin(a), l = Math.min(2.4, gl); ray.origin = { x: e.pos.x, y: e.pos.y + 0.6, z: e.pos.z }; ray.dir = { x: ux * c + uz * s, y: 0, z: -ux * s + uz * c }; const h = world.castRay(ray, l, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD)); return h ? h.timeOfImpact : 9 }
        if (frei(0) < 9) { // Seite beim Weiter-Ausweichen beibehalten, sonst pendelt er vor breiten Wänden hin und her
          if (e.dodgeT < -0.6) { const a = frei(0.95), b = frei(-0.95); e.dodgeS = a === b ? e.dodgeS : a > b ? 1 : -1 }
          e.dodgeT = 0.5
        }
      }
      if (!e0.infected && e.dodgeT > 0) { const a = e.dodgeS * 1.1, c = Math.cos(a), s = Math.sin(a); [ux, uz] = [ux * c + uz * s, -ux * s + uz * c] }
      vx = ux * speed; vz = uz * speed
    } }
    e.vel.x = lerp(e.vel.x, vx, 1 - Math.exp(-dt * 8)); e.vel.z = lerp(e.vel.z, vz, 1 - Math.exp(-dt * 8))
    e.vy = e.grounded ? -0.5 : e.vy - 15 * dt
    ecc.computeColliderMovement(e.col, { x: e.vel.x * dt, y: e.vy * dt, z: e.vel.z * dt }, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_PLAYER | G_ENEMY | G_PROP | G_GLASS))
    const mv = ecc.computedMovement(); e.grounded = ecc.computedGrounded()
    const b = e.body.translation()
    e.body.setNextKinematicTranslation({ x: b.x + mv.x, y: b.y + mv.y, z: b.z + mv.z })
    e.pos.set(b.x + mv.x, b.y + mv.y - 0.82, b.z + mv.z)
    const moved = Math.hypot(mv.x, mv.z) / dt
    if (speed > 0.5 && moved < speed * 0.3) { e.stuck += dt; if (e.stuck > 0.7) { e.stuck = 0; e.strafe *= -1; e.decideT = 0; e.dodgeS *= -1; e.dodgeT = 0.9; e.flank = 0; e.routeT = 0; if (e.state === 'patrol') e.pi++; if (e.state === 'cover' && e.cover) { e.cover.blockT = g.time + 12; e.cover.used = null; e.cover = null; e.state = 'combat' } } } else e.stuck = 0
    // Drehen
    if (faceTo && !(weit && e.lostT > 3.5 && moved > 0.5)) e.wantYaw = Math.atan2(faceTo.x - e.pos.x, faceTo.z - e.pos.z)
    else if (moved > 0.3) e.wantYaw = Math.atan2(e.vel.x, e.vel.z)
    e.yaw += clamp(wrap(e.wantYaw - e.yaw), -dt * 5, dt * 5)
    const aimPitch = faceTo ? Math.atan2(pl.pos.y + 1.2 - (e.pos.y + 1.4), Math.max(1, dist)) : 0
    e.anim.walk = lerp(e.anim.walk, Math.min(1, moved / 3), 1 - Math.exp(-dt * 6)); e.anim.phase += dt * moved * 2.1
    e.anim.aim = lerp(e.anim.aim, e.state === 'patrol' ? 0.35 : 1, 1 - Math.exp(-dt * 5)); e.anim.pitch = aimPitch
    if (e.pos.y < -20) removeEnemy(e)
  }
  const tmpA = new THREE.Vector3(), tmpB = new THREE.Vector3()
  function enemyMuzzle(e) {
    const s = Math.sin(e.yaw), c = Math.cos(e.yaw), lx = -0.08, lz = 0.78, y = e.pos.y + (e.crouched ? 0.85 : 1.22)
    return tmpA.set(e.pos.x + lx * c + lz * s, y, e.pos.z - lx * s + lz * c)
  }
  function enemyShoot(e, dist, blind = false) {
    const e0 = E(), from = enemyMuzzle(e).clone()
    const moving = Math.hypot(pl.vel.x, pl.vel.z) > 3
    let chance = e0.accuracy * (e.art.ziel || 1) * clamp(1 - (dist - 8) / (e0.sight * 1.3), 0.2, 1) * (moving ? 0.7 : 1) * (pl.crouched ? 0.8 : 1) * (e.seeT < 0.8 ? 0.55 : 1) * (e.supp > 0 ? 0.5 : 1)
    const hitIt = !blind && rnd() < chance, zp = blind ? e.last : pl.pos
    const target = new THREE.Vector3(zp.x, zp.y + (pl.crouched ? 0.8 : 1.25), zp.z)
    if (!hitIt) { const a = rnd() * Math.PI * 2, r = 0.5 + rnd() * 1.1; target.x += Math.cos(a) * r; target.y += Math.sin(a) * r * 0.6 + 0.2; target.z += Math.sin(a) * r }
    const d = target.clone().sub(from), len = d.length(); d.divideScalar(len)
    ray.origin = { x: from.x, y: from.y, z: from.z }; ray.dir = { x: d.x, y: d.y, z: d.z }
    const h = world.castRayAndGetNormal(ray, len + 30, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_PLAYER | G_PROP), undefined, e.body)
    if (blind && h && h.timeOfImpact < 3) return // Wand direkt vor der Mündung
    const t = h ? h.timeOfImpact : len + 30, to = from.clone().addScaledVector(d, t)
    tracer(from, to, 230, 0.018)
    e.flashT = 0.05
    const pan = clamp(sideOf(from), -1, 1)
    sfx.shot('gegner', { dist, pan: pan * 0.8 })
    if (quality !== 'low' && dist < 45) fx.flash(from, 0xffb060, 16, 0.06, 9, true) // Mündungsfeuer beleuchtet Autos und Wände
    if (h && h.collider.handle === pl.col.handle) { if (!blind) hurtPlayer(e0.damage * (0.8 + rnd() * 0.4), e) }
    else {
      if (h) damageCar(carOf.get(h.collider.handle), e0.damage * 0.35)
      if (h) impact(to, h.normal, surfOf.get(h.collider.handle) || 'stein', false)
      // Fast-Treffer: Pfeifen
      const closest = tmpB.copy(eyePos()).sub(from), proj = closest.dot(d)
      if (proj > 0 && proj < t && closest.addScaledVector(d, -proj).length() < 2.2) sfx.whiz(pan)
    }
  }
  function sideOf(p) { const dx = p.x - pl.pos.x, dz = p.z - pl.pos.z, l = Math.hypot(dx, dz) || 1; return (dx * Math.cos(pl.yaw) - dz * Math.sin(pl.yaw)) / l }
  function damageEnemy(e, n, { head = false, dir = null, src = null, weapon = null } = {}) {
    if (!e?.alive || n <= 0) return
    e.hp -= n; e.anim.hitT = 0.3; e.anim.hitSide = rnd() < 0.5 ? 1 : -1
    // Getroffen im Freien: gleich neu entscheiden (meist Deckung suchen), nicht stehen bleiben
    e.supp = Math.max(e.supp || 0, 1.5); if (e.state === 'combat' && !e.art.zaeh) e.decideT = Math.min(e.decideT, 0.12 + rnd() * 0.2)
    if (src === pl || src == null) { alertEnemy(e, pl.pos, 0.2); if (e.state === 'patrol' || e.state === 'alert') { e.state = 'combat'; e.decideT = 0.4 } e.last = pl.pos.clone() }
    if (e.hp <= 0) killEnemy(e, { head, dir, weapon })
    return e.hp <= 0
  }
  function killEnemy(e, { head, dir, weapon }) {
    e.alive = false; e.state = 'dead'
    e.col.setEnabled(false); e.head.setEnabled(false)
    if (e.cover) e.cover.used = null
    const rel = dir ? wrap(Math.atan2(dir.x, dir.z) - e.yaw) : Math.PI
    e.anim.deadDir = Math.abs(rel) < Math.PI / 2 ? -1 : 1; e.anim.deadSide = Math.sin(rel) > 0 ? 1 : -1; e.anim.hitT = 0
    g.combo = g.comboT > 0 ? Math.min(8, g.combo + 1) : 1; g.comboT = 4
    const pts = (head ? 150 : 100) * (e.typ === 'schwer' ? 3 : 1) * g.combo
    g.score += pts; hud.pop?.(`+${pts}${g.combo > 1 ? ' ×' + g.combo : ''}`)
    fhud.hitmarker(true, head); sfx.kill()
    pow(e.pos.x, e.pos.y + 2, e.pos.z, pick(head ? POW.kopf : POW.kill))
    fhud.feed(`Du <em>✕</em> ${E().infected ? 'Infizierter' : e.art.name}${head ? ' · <em>Kopfschuss</em>' : ''}${weapon ? ' · ' + (WEAPONS[weapon]?.name || 'Auto-Explosion') : ''}`)
    if (rnd() < (E().drop ?? 0.45)) dropCrate(e.pos)
    // Alle in Hörweite sind alarmiert
    for (const o of enemies) if (o !== e && o.alive && o.pos.distanceTo(e.pos) < 20) alertEnemy(o, pl.pos)
    call('kill', { target: e, pos: { x: e.pos.x, y: e.pos.y, z: e.pos.z }, headshot: !!head, weapon })
  }
  // Comic: Lautmalerei über dem Geschehen („PENG!“)
  function pow(x, y, z, text) {
    if (style !== 'comic') return
    const v = mkV.set(x, y, z).project(camera)
    if (v.z < 1 && Math.abs(v.x) < 1 && Math.abs(v.y) < 1) fhud.pow((v.x * 0.5 + 0.5) * canvas.clientWidth, (-v.y * 0.5 + 0.5) * canvas.clientHeight, text)
  }
  // Autos: Treffer sammeln → qualmen → brennen → explodieren (Kettenreaktion möglich); das Wrack bleibt als Deckung stehen
  function damageCar(a, n, fast = false) {
    if (!a || n <= 0 || a.state === 'brennt' || a.state === 'wrack') return
    a.hp -= n
    if (a.hp > 0) return
    a.state = 'brennt'; a.t = fast ? 0.35 + rnd() * 0.5 : 2.2
    for (const c of coverPts) if (Math.hypot(c.x - a.x, c.z - a.z) < 4.2) { // wer dort hockt, rennt weg
      c.blockT = g.time + a.t + 2.5
      if (c.used?.alive) { const e = c.used; c.used = null; e.cover = null; e.state = 'combat'; e.decideT = 0 }
    }
  }
  function blowCar(a) {
    a.state = 'wrack'; a.t = 12
    bau.city.autoFarbe?.(a, 0x12100f)
    const p = new THREE.Vector3(a.x, 0.9, a.z)
    explode(p, { id: 'auto', dmg: CAR.dmg, splash: CAR.splash }, a)
    fx.spawn(p, { n: 10, color: 0x26221f, speed: 7, size: 0.22, life: 1.6, up: 6, glow: false })
    call('car', a)
  }
  function stepCars(dt) {
    for (const a of cars) {
      if (a.state === 'heil' && a.hp > CAR.hp * 0.5 || a.state === 'wrack' && a.t <= 0) continue
      if (a.state !== 'heil') { a.t -= dt; if (a.state === 'brennt' && a.t <= 0) { blowCar(a); continue } }
      if ((a.fxT -= dt) > 0) continue
      const weg = Math.hypot(a.x - pl.pos.x, a.z - pl.pos.z) // weit weg genügt weniger Rauch (jede Schwade ist ein eigener Draw-Call)
      a.fxT = (a.state === 'heil' ? 0.22 : 0.1) * (weg > 45 ? 2.5 : weg > 25 ? 1.5 : 1)
      const q = a.l * 0.36, p = { x: a.x + Math.sin(a.yaw) * q + (rnd() - 0.5) * 0.8, y: 1, z: a.z + Math.cos(a.yaw) * q + (rnd() - 0.5) * 0.8 }
      if (a.state === 'wrack') { p.x = a.x + (rnd() - 0.5) * 1.6; p.z = a.z + (rnd() - 0.5) * 1.6; p.y = 1.3 }
      fx.spawn(p, { n: 1, color: a.state === 'heil' ? 0x8a8782 : 0x24211f, speed: 0.4, size: a.state === 'heil' ? 0.3 : 0.55, life: 1.5, up: 0.9, glow: false, gravity: -1.2, soft: true, grow: 3 })
      if (a.state !== 'heil') {
        fx.spawn(p, { n: 2, color: rnd() < 0.5 ? 0xff7b1a : 0xffb02e, speed: 0.6, size: 0.1, life: 0.5, up: 1.6, gravity: -1 })
        fx.spawn(p, { n: 1, color: 0xff7a1e, hell: 2.6, speed: 0.4, size: 0.55, life: 0.45, up: 1.2, glow: false, gravity: -1.5, soft: true, grow: 1 })
        if (quality !== 'low' && weg < 45) fx.flash({ x: p.x, y: 1.7, z: p.z }, 0xff7a24, 22 + rnd() * 16, 0.28, 13, true) // Feuerschein flackert über die Straße
      }
    }
  }
  function removeEnemy(e) {
    enemies.delete(e); byCol.delete(e.col.handle); byCol.delete(e.head.handle)
    world.removeRigidBody(e.body); root.remove(e.mesh)
  }
  function startWave() {
    g.wave++
    const wv = spec.enemies?.waves || {}
    const n = Math.min(wv.max || 10, evalCount(wv.count ?? '2+wave', g.wave - 1))
    for (let i = 0; i < n; i++) { const e = spawnEnemy({}); alertEnemy(e, pl.pos, 1.5 + rnd() * 2) }
    sfx.swap(); audio.play?.('wave'); hud.toast?.(spec.text?.wave?.(g.wave) || `Welle ${g.wave}`, 1600)
    call('waveStart', g.wave)
  }

  // ---------- Spieler: Schaden ----------
  function hurtPlayer(n, src, why) {
    if (!pl.alive || n <= 0 || g.over) return
    pl.hp -= n; pl.lastHurt = g.time
    hud.hurt?.(); sfx.hurt(); fx.shake(Math.min(0.35, n / 40))
    if (src?.pos) { const dx = src.pos.x - pl.pos.x, dz = src.pos.z - pl.pos.z; fhud.damageFrom(Math.atan2(dx * Math.cos(pl.yaw) - dz * Math.sin(pl.yaw), -dx * Math.sin(pl.yaw) - dz * Math.cos(pl.yaw))) }
    pl.punch.y += 0.02 * (rnd() - 0.3); pl.punch.x += 0.02 * (rnd() - 0.5)
    call('playerHit', n, src)
    if (pl.hp <= 0) {
      pl.hp = 0; pl.alive = false; g.over = true; fx.slowmo(1.2)
      call('gameOver', g.score)
      later(() => hud.gameOver?.(g.score, free ? 0 : g.wave, { title: spec.text?.over || 'Ausgeschaltet!' }), 1400)
    }
  }
  function give(what, n) {
    if (what === 'health') pl.hp = Math.min(pl.maxHp, pl.hp + (n ?? 50))
    else for (const id of pl.weapons) { const w = weaponStats(spec, id); pl.ammo[id].reserve = Math.min(w.reserve * 3, pl.ammo[id].reserve + (n ?? w.mag)) }
  }
  const crates = []
  function dropCrate(p) {
    const m = new THREE.Group()
    const box = fmesh(boxGeo(0.42, 0.24, 0.3), 'pickup', style); box.position.y = 0.12; m.add(box)
    const lid = fmesh(boxGeo(0.44, 0.04, 0.32), 'gunblack', style); lid.position.y = 0.25; m.add(lid)
    // Boden knapp über dem Gefallenen suchen (im Haus sonst das Dach), Versatz nur, wenn dort derselbe Boden ist
    let x = p.x + (rnd() - 0.5) * 0.8, z = p.z + (rnd() - 0.5) * 0.8, y = groundY(x, z, p.y + 1.2)
    if (Math.abs(y - p.y) > 0.4) { x = p.x; z = p.z; y = groundY(x, z, p.y + 1.2) }
    m.position.set(x, y + 0.02, z); m.rotation.y = rnd() * 6
    m.traverse(o => { o.castShadow = shadowsOn(quality) }); root.add(m); crates.push({ m, t: 0 })
  }

  // ---------- Waffen ----------
  let curW = null
  const fireDir = new THREE.Vector3(), eyeTmp = new THREE.Vector3()
  // Niederhalten: Kugeln, die knapp an einem Soldaten vorbeigehen, lassen ihn in Deckung gehen und schlechter zielen
  function suppress(from, dir, range, hits) {
    for (const e of enemies) {
      if (!e.alive || hits.has(e)) continue
      const rx = e.pos.x - from.x, ry = e.pos.y + 1.2 - from.y, rz = e.pos.z - from.z, t = rx * dir.x + ry * dir.y + rz * dir.z
      if (t < 2 || t > range) continue
      const off = Math.hypot(rx - dir.x * t, ry - dir.y * t, rz - dir.z * t)
      if (off > 2.2) continue
      e.supp = Math.max(e.supp || 0, 1.6); alertEnemy(e, pl.pos, 0.25)
      if (e.state === 'combat' && !e.cover && !e.art.zaeh) e.decideT = Math.min(e.decideT, 0.25 + rnd() * 0.3)
    }
  }
  function spreadNow(w) {
    const hs = Math.hypot(pl.vel.x, pl.vel.z)
    let s = lerp(w.spread, w.ads, pl.ads) + pl.bloom + (pl.grounded ? 0 : 0.05) + Math.min(1, hs / 5) * lerp(w.spread * 1.2, w.ads * 2, pl.ads)
    if (pl.crouched) s *= 0.75
    if (w.laser && pl.ads < 0.5) s *= 0.75
    return s
  }
  function fire(w) {
    const ammo = pl.ammo[w.id]
    if (w.type === 'grenade') return throwNade(w)
    ammo.mag--
    pl.fireCd = w.interval; pl.shots++
    const eye = shotEye(), muzzle = vmWorld('muzzle', eye)
    if (w.type === 'rocket') fireRocket(w, eye)
    else {
      const sp = spreadNow(w), hits = new Map()
      for (let k = 0; k < (w.pellets || 1); k++) {
        const a = rnd() * Math.PI * 2, r = Math.sqrt(rnd()) * sp
        aimDir(fireDir, Math.cos(a) * r, Math.sin(a) * r)
        ray.origin = { x: eye.x, y: eye.y, z: eye.z }; ray.dir = { x: fireDir.x, y: fireDir.y, z: fireDir.z }
        const h = world.castRayAndGetNormal(ray, w.range, true, undefined, qmask(G_WORLD | G_ENEMY | G_HEAD | G_PROP), undefined, pl.body)
        const t = h ? h.timeOfImpact : w.range, to = eye.clone().addScaledVector(fireDir, t)
        if (k === 0 || k % 3 === 0) tracer(muzzle, to)
        if (!h) continue
        const hit = byCol.get(h.collider.handle)
        if (hit?.e?.alive) {
          const f = w.falloff ? lerp(1, w.falloff[2], clamp((t - w.falloff[0]) / (w.falloff[1] - w.falloff[0]), 0, 1)) : 1
          const cur = hits.get(hit.e) || { dmg: 0, head: false }
          cur.dmg += w.dmg * f * (hit.head ? 2 : 1); cur.head ||= hit.head; hits.set(hit.e, cur)
          fx.spawn(to, { n: hit.head ? 9 : 5, color: 0x5e0b0b, speed: 2.5, size: 0.07, life: 0.45, up: 1.2, glow: false, gravity: 9 })
          if (k === 0) fx.spawn(to, { n: 1, color: 0x6a1010, speed: 0.4, size: hit.head ? 0.4 : 0.28, life: 0.35, up: 0.2, glow: false, gravity: 0.5, soft: true, grow: 1.6 })
        } else { damageCar(carOf.get(h.collider.handle), w.dmg * (w.car || 1)); impact(to, h.normal, surfOf.get(h.collider.handle) || 'stein', true, t) }
      }
      suppress(eye, fireDir, w.range, hits)
      for (const [e, r] of hits) { const dead = damageEnemy(e, r.dmg, { head: r.head, dir: fireDir.clone(), src: pl, weapon: w.id }); if (!dead) { fhud.hitmarker(false, r.head); sfx.hit(r.head); e.flashT = 0.08 } }
    }
    // Rückstoß: 35 % bleibt, 65 % federt zurück
    const ads = lerp(1, 0.75, pl.ads) * (pl.crouched ? 0.85 : 1)
    const side = (Math.sin(pl.shots * 0.9) * 0.6 + (rnd() - 0.5)) * w.kick[1] * ads
    pl.pitch = clamp(pl.pitch + w.kick[0] * 0.35 * ads, -1.5, 1.5); pl.punch.y += w.kick[0] * 0.65 * ads
    pl.yaw += side * 0.4; pl.punch.x += side * 0.6
    pl.bloom = Math.min(w.spread * 2, pl.bloom + w.spread * 0.22 * (w.pellets > 1 ? 0 : 1))
    vm.kick += w.type === 'rocket' ? 1.4 : w.pellets > 1 ? 1.2 : w.id === 'scharfschuetze' ? 1.4 : w.push ?? 0.55
    vm.flashT = w.flash > 0.5 ? 0.034 : 0.02; vm.flashScale = w.flash // 1–2 Bilder: Feuer blitzt, verdeckt das Ziel bei Dauerfeuer nicht
    if (w.flash > 0.5 && quality !== 'low') fx.flash(muzzle, 0xffb060, w.pellets > 1 || w.type === 'rocket' ? 26 : 14, 0.07, 9)
    fx.shake(w.type === 'rocket' ? 0.12 : w.pellets > 1 ? 0.08 : 0.02)
    // Mündungsrauch: ein Hauch, der nach oben wegzieht (nicht bei Schalldämpfer-„Pfft“ übertrieben)
    if (quality !== 'low' && w.type !== 'grenade') { const sm = muzzle.clone().addScaledVector(fireDir, 0.15); fx.spawn(sm, { n: w.pellets > 1 || w.type === 'rocket' ? 2 : 1, color: 0xb8b4ae, speed: 0.35, size: w.flash > 0.5 ? 0.09 : 0.06, life: 0.7 + rnd() * 0.3, up: 0.25, glow: false, gravity: -0.6, soft: true, grow: 4 }) }
    if (w.id !== 'raketenwerfer' && w.id !== 'schrotflinte' && w.id !== 'scharfschuetze') ejectShell()
    if (w.modes[0] === 'pump' || w.modes[0] === 'bolt') { pl.pumpT = w.interval * 0.9; later(() => { sfx.pump(w.id); if (w.id !== 'raketenwerfer') ejectShell() }, 220) }
    sfx.shot(w.sound, { loud: w.loud })
    // Lärm weckt Gegner
    const loudR = 40 * w.loud
    for (const e of enemies) if (e.alive && e.pos.distanceTo(pl.pos) < loudR) alertEnemy(e, pl.pos)
    if (ammo.mag <= 0 && ammo.reserve > 0) pl.autoReload = 0.25
    call('fire', w.id)
  }
  // Einschlag in der Welt: Loch, Funken, Staub
  const decals = new THREE.InstancedMesh(new THREE.PlaneGeometry(0.11, 0.11), fmat('decal', style), 160)
  decals.userData.footMat = 'decal'; decals.count = 0; decals.frustumCulled = false; decals.receiveShadow = true; root.add(decals)
  let decalI = 0
  const dM = new THREE.Matrix4(), dQ = new THREE.Quaternion(), dS = new THREE.Vector3(), Z = new THREE.Vector3(0, 0, 1)
  function impact(p, n, surf, mine, dist = 10) {
    const nn = new THREE.Vector3(n.x, n.y, n.z)
    dQ.setFromUnitVectors(Z, nn); dQ.multiply(new THREE.Quaternion().setFromAxisAngle(Z, rnd() * 6.28))
    dS.setScalar(0.7 + rnd() * 0.6)
    dM.compose(p.clone().addScaledVector(nn, 0.012), dQ, dS)
    decals.setMatrixAt(decalI, dM); decalI = (decalI + 1) % 160; decals.count = Math.max(decals.count, decalI); decals.instanceMatrix.needsUpdate = true
    const q = p.clone().addScaledVector(nn, 0.05)
    if (surf === 'metall' || surf === 'stein') fx.spawn(q, { n: surf === 'metall' ? 6 : 3, color: 0xffd08a, speed: 3.5, size: 0.035, life: 0.25, up: 1.5 })
    fx.spawn(q, { n: 2, color: SURF_DUST[surf] || 0x9a958c, speed: 0.8, size: 0.14, life: 0.5, up: 0.8, glow: false, gravity: -0.4 })
    fx.spawn(q, { n: 2, color: SURF_DUST[surf] || 0x9a958c, speed: 0.9, size: 0.32, life: 0.9, up: 0.5, glow: false, gravity: -0.3, soft: true, grow: 2.2 })
    if (mine) sfx.impact(dist, surf)
  }
  // Leuchtspuren: kurze, dünne Striche, die mit ~300 m/s fliegen (eine Instanz je Spur, ein Draw-Call)
  const trMesh = new THREE.InstancedMesh(new THREE.BoxGeometry(1, 1, 1).translate(0, 0, 0.5), fmat('tracer', style), 48)
  trMesh.userData.footMat = 'tracer'; trMesh.count = 0; trMesh.frustumCulled = false; trMesh.castShadow = false; root.add(trMesh)
  const tracers = []
  function tracer(from, to, speed = 320, w = 0.014) {
    const d = to.clone().sub(from), dist = d.length(); if (dist < 0.5) return
    if (tracers.length >= 48) tracers.shift()
    tracers.push({ from: from.clone(), dir: d.divideScalar(dist), dist, t: 0, speed, w, len: Math.min(5, 1.5 + speed / 120) })
  }
  const trM = new THREE.Matrix4(), trQ = new THREE.Quaternion(), trS = new THREE.Vector3(), trP = new THREE.Vector3(), trZ = new THREE.Vector3(0, 0, 1), trV = new THREE.Vector3()
  function updateTracers(dt) {
    let n = 0
    for (let i = tracers.length - 1; i >= 0; i--) {
      const t = tracers[i]; t.t += dt
      const head = Math.min(t.dist, t.t * t.speed), tail = Math.max(0, head - t.len)
      if (tail >= t.dist - 0.01 || t.t > 2) { tracers.splice(i, 1); continue }
    }
    for (const t of tracers) {
      const head = Math.min(t.dist, t.t * t.speed), tail = Math.max(0, head - t.len), len = head - tail
      if (len < 0.05) continue
      trP.copy(t.from).addScaledVector(t.dir, tail)
      // nah an der Kamera: dünner (sonst füllt ein vorbeifliegendes Geschoss das Bild)
      // kürzester Abstand Kamera ↔ Strich (nicht nur die Enden: eine vorbeifliegende Kugel geht mittendurch)
      const cp = trV.copy(camera.position).sub(trP), along = clamp(cp.dot(t.dir), 0, len), near = cp.addScaledVector(t.dir, -along).length()
      if (near < 0.6) continue
      const w = t.w * clamp((near - 0.6) / 5, 0.06, 1)
      trQ.setFromUnitVectors(trZ, t.dir); trS.set(w, w, len); trM.compose(trP, trQ, trS); trMesh.setMatrixAt(n++, trM)
    }
    trMesh.count = n; trMesh.instanceMatrix.needsUpdate = true
  }
  // Hülsen: Instanzen, rein optisch
  const shellMesh = new THREE.InstancedMesh(new THREE.CylinderGeometry(0.0055, 0.0055, 0.026, 6), fmat('brass', style), 24)
  shellMesh.userData.footMat = 'brass'; shellMesh.count = 0; shellMesh.frustumCulled = false; root.add(shellMesh)
  const shells = []
  function ejectShell() {
    const p = vmWorld('eject', eyePos())
    const r = new THREE.Vector3(Math.cos(pl.yaw), 0, -Math.sin(pl.yaw)), f = new THREE.Vector3(-Math.sin(pl.yaw), 0, -Math.cos(pl.yaw))
    // schnell nach rechts-vorn: die Hülse ist nur einen Augenblick nah vor der Kamera (sonst wirkt sie riesig)
    const v = r.multiplyScalar(2.8 + rnd() * 1.2).addScaledVector(f, 0.3 + rnd() * 0.5); v.y = 1.3 + rnd() * 0.7
    if (shells.length >= 24) shells.shift()
    shells.push({ p: p.clone(), v, rot: new THREE.Euler(rnd() * 6, rnd() * 6, rnd() * 6), spin: new THREE.Vector3(rnd() * 30, rnd() * 30, rnd() * 30), t: 0, floor: pl.pos.y + 0.01, bounced: false })
    sfx.shell(0.4 + rnd() * 0.2)
  }
  function updateShells(dt) {
    const m = new THREE.Matrix4(), q = new THREE.Quaternion(), one = new THREE.Vector3(1, 1, 1)
    for (let i = shells.length - 1; i >= 0; i--) {
      const s = shells[i]; s.t += dt
      if (s.t > 2.5) { shells.splice(i, 1); continue }
      s.v.y -= 9.81 * dt; s.p.addScaledVector(s.v, dt); s.rot.x += s.spin.x * dt; s.rot.y += s.spin.y * dt; s.rot.z += s.spin.z * dt
      if (s.p.y < s.floor) { s.p.y = s.floor; if (Math.abs(s.v.y) > 0.6) { s.v.y *= -0.35; s.v.x *= 0.5; s.v.z *= 0.5 } else { s.v.set(0, 0, 0); s.spin.set(0, 0, 0); s.rot.x = Math.PI / 2 } }
    }
    // dicht vor dem Auge kleiner zeichnen (die Waffe sitzt näher am Auge als in echt, die Hülse wirkte sonst riesig)
    for (let i = 0; i < shells.length; i++) { q.setFromEuler(shells[i].rot); one.setScalar(clamp(shells[i].p.distanceTo(camera.position) / 1.2, 0.35, 1)); m.compose(shells[i].p, q, one); shellMesh.setMatrixAt(i, m) }
    shellMesh.count = shells.length; shellMesh.instanceMatrix.needsUpdate = true
  }
  // Granaten + Raketen
  const projs = []
  function throwNade(w) {
    const ammo = pl.ammo[w.id]; if (ammo.mag <= 0) return
    ammo.mag--
    const eye = eyePos().clone(); aimDir(fireDir, 0, 0.12)
    const m = buildProjectile('granate', style); m.position.copy(eye); root.add(m)
    projs.push({ kind: 'nade', w, p: eye.clone().addScaledVector(fireDir, 0.5), v: fireDir.clone().multiplyScalar(w.throw).add(new THREE.Vector3(pl.vel.x * 0.5, 0, pl.vel.z * 0.5)), t: 0, mesh: m, spin: new THREE.Vector3(rnd() * 9, rnd() * 9, 0) })
    pl.fireCd = w.interval; vm.kick += 0.8; sfx.swap()
    pl.reloadT = pl.reloadTotal = ammo.reserve > 0 ? w.reload : 0
    call('fire', w.id)
  }
  function fireRocket(w, eye) {
    aimDir(fireDir)
    const m = buildProjectile('rakete', style); root.add(m)
    const from = vmWorld('muzzle', eye)
    projs.push({ kind: 'rocket', w, p: from.clone(), v: fireDir.clone().multiplyScalar(w.speed), t: 0, mesh: m })
  }
  function stepProjs(dt) {
    for (let i = projs.length - 1; i >= 0; i--) {
      const r = projs[i]; r.t += dt
      if (r.kind === 'nade') r.v.y -= 9.81 * dt
      const len = r.v.length() * dt
      if (len > 1e-5) {
        ray.origin = { x: r.p.x, y: r.p.y, z: r.p.z }; ray.dir = { x: r.v.x / r.v.length(), y: r.v.y / r.v.length(), z: r.v.z / r.v.length() }
        const h = world.castRayAndGetNormal(ray, len, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_ENEMY | G_PROP), undefined, pl.body)
        if (h) {
          if (r.kind === 'rocket') { r.p.addScaledVector(r.v, h.timeOfImpact / r.v.length()); explode(r.p, r.w); root.remove(r.mesh); projs.splice(i, 1); continue }
          // abprallen
          const n = new THREE.Vector3(h.normal.x, h.normal.y, h.normal.z)
          r.p.addScaledVector(ray.dir, Math.max(0, h.timeOfImpact - 0.03)).addScaledVector(n, 0.03)
          r.v.reflect(n).multiplyScalar(0.38); if (n.y > 0.6 && Math.abs(r.v.y) < 1.2) { r.v.y = 0; r.v.multiplyScalar(0.6) }
          if (r.v.length() > 2) sfx.impact(r.p.distanceTo(pl.pos), 'metall')
        } else r.p.addScaledVector(r.v, dt)
      }
      if (r.kind === 'rocket' && (r.t * 60 | 0) % 2 === 0) fx.spawn(r.p, { n: 1, color: 0xb0b0b0, speed: 0.4, size: 0.35, life: 0.7, up: 0.4, glow: false, gravity: -0.6 })
      r.mesh.position.copy(r.p)
      if (r.kind === 'rocket') r.mesh.lookAt(r.p.clone().add(r.v))
      else if (r.spin) { r.mesh.rotation.x += r.spin.x * dt * Math.min(1, r.v.length() / 4); r.mesh.rotation.y += r.spin.y * dt * Math.min(1, r.v.length() / 4) }
      if ((r.kind === 'nade' && r.t >= r.w.fuse) || r.t > 6) { explode(r.p, r.w); root.remove(r.mesh); projs.splice(i, 1) }
    }
  }
  function explode(p, w, car = null) { // car = dieses Auto explodiert selbst (verdeckt seine eigene Druckwelle nicht)
    const skip = car?.skip
    fx.explosion(p.clone(), w.splash); audio.play?.('boom')
    // Feuerball, dunkle Rauchsäule, Staubring am Boden (weiche Wolken: ein Draw-Call für alle)
    const q = new THREE.Vector3(p.x, p.y + 0.6, p.z), k = w.splash / 5.5
    fx.spawn(q, { n: 9, color: 0xff8a2a, hell: 3, speed: 3.5 * k, size: 1.3 * k, life: 0.42, up: 1.6, glow: false, gravity: -1, soft: true, grow: 1.6 })
    fx.spawn(q, { n: 10, color: 0x2a2623, speed: 2.2 * k, size: 1.5 * k, life: 2.6, up: 2.6, glow: false, gravity: -1.1, soft: true, grow: 2.2 })
    fx.spawn({ x: p.x, y: p.y + 0.15, z: p.z }, { n: 12, color: 0x9a8f80, speed: 11 * k, size: 0.9 * k, life: 1.3, up: 0.2, glow: false, gravity: 0, soft: true, grow: 2 })
    fx.spawn(q, { n: 24, color: 0xffc070, speed: 13 * k, size: 0.06, life: 0.9, up: 6, gravity: 11 })
    pow(p.x, p.y + 1.5, p.z, pick(POW.boom))
    if (!car) impact(p.clone().add(new THREE.Vector3(0, 0.02, 0)), { x: 0, y: 1, z: 0 }, 'stein', false)
    for (const a of cars) if (a !== car) { const d = Math.max(0, Math.hypot(a.x - p.x, a.z - p.z) - 1.2); if (d < w.splash && p.y < 4) damageCar(a, w.dmg * 2.6 * (1 - d / w.splash), true) }
    for (const e of [...enemies]) {
      if (!e.alive) continue
      const c = new THREE.Vector3(e.pos.x, e.pos.y + 1, e.pos.z), d = c.distanceTo(p)
      if (d > w.splash || !losTo(p.clone().add(new THREE.Vector3(0, 0.2, 0)), c, skip)) continue
      damageEnemy(e, w.dmg * (1 - d / w.splash) ** 0.7, { dir: c.clone().sub(p).normalize(), src: pl, weapon: w.id })
    }
    const pc = new THREE.Vector3(pl.pos.x, pl.pos.y + 1, pl.pos.z), dp = pc.distanceTo(p)
    if (dp < w.splash && losTo(p.clone().add(new THREE.Vector3(0, 0.2, 0)), pc, skip)) hurtPlayer(w.dmg * 0.5 * (1 - dp / w.splash), { pos: p })
    fx.shake(clamp(1 - dp / (w.splash * 4), 0, 0.9))
    for (const e of enemies) if (e.alive && e.pos.distanceTo(p) < 30) alertEnemy(e, pl.pos)
  }
  function startReload(w) {
    const a = pl.ammo[w.id]
    if (pl.reloadT > 0 || a.mag >= w.mag || a.reserve <= 0 || w.type === 'grenade') return
    pl.reloadTotal = pl.reloadT = w.reload; pl.burst = 0
    sfx.reload(w.id, w.reload); call('reload', w.id)
  }
  function finishReload(w) {
    const a = pl.ammo[w.id]
    if (w.type === 'grenade') { if (a.reserve > 0 && a.mag <= 0) { a.mag = 1; a.reserve-- } return }
    if (w.perShell) { if (a.reserve > 0 && a.mag < w.mag) { a.mag++; a.reserve--; sfx.reload('schrotflinte') } if (a.mag < w.mag && a.reserve > 0) pl.reloadT = pl.reloadTotal = w.reload; return }
    const n = Math.min(w.mag - a.mag, a.reserve); a.mag += n; a.reserve -= n
  }
  function selectWeapon(i) {
    i = ((i % pl.weapons.length) + pl.weapons.length) % pl.weapons.length
    if (i === pl.cur || !pl.alive) return
    pl.cur = i; pl.swapT = 0.42; pl.reloadT = 0; pl.burst = 0; pl.nadeHeld = false; sfx.swap()
    const w = stats(); if (w.type === 'grenade' && pl.ammo[w.id].mag <= 0 && pl.ammo[w.id].reserve > 0) { pl.ammo[w.id].mag = 1; pl.ammo[w.id].reserve-- }
  }
  // ---------- Waffenschrank (Taste E, Handy-Knopf SCHRANK) ----------
  // Waffen und Aufsätze im Spiel wählen. Das Spiel steht so lange still (eigener Schalter, nicht g.paused). Die Wahl liegt im
  // Browser (spielwerk-schrank:<slug>) und wird in spec.loadout geschrieben, dort lesen alle Waffenwerte live.
  const lager = schrankIds(spec), lagerKey = `spielwerk-schrank:${spec.slug || spec.title}`
  let schrankAuf = false, schrankSel = null
  if (lager.length && !urLoadout.has(spec.loadout)) urLoadout.set(spec.loadout, JSON.stringify(spec.loadout))
  function ladeSchrank() {
    if (!lager.length) return
    let s = null; try { s = JSON.parse(localStorage.getItem(lagerKey)) } catch { }
    if (!s || typeof s !== 'object') return
    const da = new Set([...lager, ...loadout()]), w = Array.isArray(s.waffen) ? [...new Set(s.waffen)].filter(id => da.has(id)) : []
    if (w.some(id => WEAPONS[id].type !== 'grenade')) spec.loadout.weapons = w
    for (const id of lager) { const m = s.mods?.[id]; if (m && typeof m === 'object' && !Array.isArray(m)) spec.loadout[id] = Object.fromEntries(Object.entries(m).filter(([a, v]) => ATTACHMENTS[a] && typeof v === 'boolean')) }
  }
  function merkeSchrank() {
    const mods = {}; for (const id of lager) if (spec.loadout[id]) mods[id] = Object.fromEntries(ATTACHMENT_IDS.filter(a => ATTACHMENTS[a].fits.includes(id)).map(a => [a, attachmentsOf(spec, id).includes(a)]))
    try { localStorage.setItem(lagerKey, JSON.stringify({ waffen: pl.weapons, mods })) } catch { }
  }
  // Magazin kleiner geworden (Aufsatz raus, Regler): überzählige Schuss zurück in den Vorrat
  function magKappen() { for (const id of Object.keys(pl.ammo)) { const w = weaponStats(spec, id), a = pl.ammo[id]; if (a.mag > w.mag) { a.reserve += a.mag - w.mag; a.mag = w.mag } } }
  function setzeWaffen(liste, hand) {
    const alt = curId(), soll = hand && WEAPONS[hand].type !== 'grenade' ? hand : alt
    spec.loadout.weapons = [...liste]; pl.weapons = [...liste]
    for (const id of liste) if (!pl.ammo[id]) { const w = weaponStats(spec, id); pl.ammo[id] = { mag: w.mag, reserve: w.reserve } } // nur beim ersten Mal voll
    pl.cur = Math.max(0, liste.indexOf(soll))
    if (curId() !== alt) { pl.swapT = 0.42; pl.reloadT = 0; pl.burst = 0; pl.autoReload = null }
  }
  function schrankDaten() {
    const id = schrankSel, w = weaponStats(spec, id), roh = weaponStats({ weapons: spec.weapons, loadout: { [id]: Object.fromEntries(ATTACHMENT_IDS.map(a => [a, false])) } }, id)
    const z = (v, d = 0) => v.toLocaleString('de-DE', { maximumFractionDigits: d }), an = attachmentsOf(spec, id)
    const genau = x => 1 - Math.min(1, Math.sqrt(x.ads / 0.06)), ruhig = x => 1 - Math.min(1, x.kick[0] / 0.1)
    const zeile = (t, f, txt) => [t, f(w), f(roh), txt]
    const werte = [zeile('Schaden', x => x.dmg * (x.pellets || 1) / 160, w.pellets > 1 ? `${z(w.dmg)} × ${w.pellets}` : z(w.dmg))]
    if (w.splash) werte.push(zeile('Umkreis', x => x.splash / 8, z(w.splash, 1) + ' m'))
    if (w.type === 'grenade') werte.push(zeile('Vorrat', x => (x.reserve + 1) / 8, z(w.reserve + 1)))
    else {
      werte.push(zeile('Feuerrate', x => x.rpm / 950, z(w.rpm) + '/min'))
      if (w.type !== 'rocket') werte.push(zeile('Genauigkeit', genau, z(genau(w) * 100) + ' %'), zeile('Kontrolle', ruhig, z(ruhig(w) * 100) + ' %'))
      werte.push(zeile('Reichweite', x => x.range / 450, z(w.range) + ' m'), zeile('Magazin', x => x.mag / 100, z(w.mag)), zeile('Nachladen', x => 1 - Math.min(1, x.reload / 5), z(w.reload, 1) + ' s'))
    }
    const plaetze = new Map()
    for (const a of ATTACHMENT_IDS) { const A = ATTACHMENTS[a]; if (!A.fits.includes(id)) continue; if (!plaetze.has(A.platz)) plaetze.set(A.platz, []); plaetze.get(A.platz).push({ id: a, name: A.name, hint: A.hint, an: an.includes(a) }) }
    const lang = pl.weapons.filter(x => WEAPONS[x].type !== 'grenade').length
    return { titel: `${lang} von ${spec.loadout.max || 3} Waffen dabei`, waffen: lager.map(x => ({ id: x, name: WEAPONS[x].name, an: pl.weapons.includes(x) })), sel: id, name: w.name, werte, plaetze: [...plaetze] }
  }
  function schrank(a, v) {
    if (!lager.length || !pl) return
    if (a === 'auf') {
      if (schrankAuf || !pl.alive || g.over || g.paused || !running() || stage.classList.contains('photo')) return
      schrankAuf = true; schrankSel = lager.includes(curId()) ? curId() : lager[0]
      keys.clear(); pl.nadeHeld = false; pl.sprint = false
      if (locked) document.exitPointerLock?.()
    } else if (!schrankAuf) return
    else if (a === 'zu') { schrankAuf = false; keys.clear(); fhud.schrank.zeige(null); sfx.swap(); click(); return }
    else if (a === 'wahl' && lager.includes(v)) schrankSel = v
    else if (a === 'packen' && lager.includes(v)) { schrankSel = v; const neu = packe(pl.weapons, v, { max: spec.loadout.max || 3, hand: curId() }); setzeWaffen(neu, neu.includes(v) ? v : null) }
    else if (a === 'mod' && ATTACHMENTS[v]) setzeAufsatz(spec, schrankSel, v, !attachmentsOf(spec, schrankSel).includes(v))
    else if (a === 'neu') {
      const ur = JSON.parse(urLoadout.get(spec.loadout))
      for (const id of lager) if (ur[id]) spec.loadout[id] = ur[id]; else delete spec.loadout[id]
      setzeWaffen((ur.weapons || loadout()).filter(id => WEAPONS[id]), ur.start)
    }
    magKappen(); curW = stats()
    if (a === 'neu') { try { localStorage.removeItem(lagerKey) } catch { } } else if (a === 'packen' || a === 'mod') merkeSchrank()
    sfx.swap(); fhud.schrank.zeige(schrankDaten())
  }
  function weaponStep(dt, I) {
    const w = curW, a = pl.ammo[w.id], mag0 = a.mag
    pl.fireCd -= dt; pl.pumpT -= dt
    // Klick kurz merken: ein Druck knapp vor dem Ende der Schusspause geht nicht verloren (Einzelfeuer, Pumpe, Repetierer)
    pl.wantT = I.fire && !pl.trig ? 0.14 : pl.wantT - dt
    pl.bloom = Math.max(0, pl.bloom - dt * w.spread * 3)
    pl.punch.multiplyScalar(Math.exp(-dt * 9))
    if (pl.swapT > 0) { pl.swapT -= dt; pl.trig = !!I.fire; return }
    if (pl.reloadT > 0) {
      pl.reloadT -= dt
      if (w.perShell && I.fire && !pl.trig && a.mag > 0) { pl.reloadT = 0 } // Schrot: Nachladen mit Schuss abbrechen
      else if (pl.reloadT <= 0) finishReload(w)
    }
    if (pl.autoReload != null) { pl.autoReload -= dt; if (pl.autoReload <= 0) { pl.autoReload = null; startReload(w) } }
    if (I.reload) startReload(w)
    const mode = w.modes[(pl.modes[w.id] || 0) % w.modes.length]
    const ready = pl.fireCd <= 0 && pl.reloadT <= 0 && pl.pumpT <= 0 && pl.alive && !g.over
    if (pl.sprint && I.fire) pl.sprint = false
    if (w.type === 'grenade') {
      if (I.fire && ready && a.mag > 0) pl.nadeHeld = true
      if (!I.fire && pl.nadeHeld) { pl.nadeHeld = false; fire(w) }
    } else if (mode === 'auto') { if (I.fire && ready && a.mag > 0) fire(w) }
    else if (mode === 'burst') {
      if (I.fire && !pl.trig && ready && a.mag > 0) pl.burst = 3
      if (pl.burst > 0 && pl.fireCd <= 0 && a.mag > 0 && pl.reloadT <= 0) { pl.burst--; fire(w); if (pl.burst === 0) pl.fireCd = w.interval * 2.5 }
    } else if (pl.wantT > 0 && ready && a.mag > 0) { pl.wantT = 0; fire(w) }
    if (I.fire && !pl.trig && mag0 <= 0 && a.mag <= 0 && pl.reloadT <= 0 && w.type !== 'grenade') { sfx.empty(); if (a.reserve > 0) startReload(w); else hud.toast?.('Keine Munition', 700) }
    pl.trig = !!I.fire
    // Granate per G: kurz wechseln, werfen, zurück
    if (I.nade && pl.weapons.includes('granate')) {
      const gw = weaponStats(spec, 'granate'), ga = pl.ammo.granate
      if (ga.mag <= 0 && ga.reserve > 0) { ga.mag = 1; ga.reserve-- }
      if (ga.mag > 0 && pl.fireCd <= 0) { throwNade(gw); pl.reloadT = 0; if (ga.reserve > 0 && ga.mag <= 0) { ga.mag = 1; ga.reserve-- } }
    }
  }

  // ---------- Ego-Ansicht (Waffe vor der Kamera) ----------
  const vm = { root: new THREE.Group(), gun: null, key: '', guns: new Map(), kick: 0, flashT: 0, flashScale: 1, sway: new THREE.Vector2(), lastYaw: 0, lastPitch: 0, ads: 0, retract: 0, t: 0, laser: null, dot: null, arc: null }
  camera.add(vm.root)
  // Fotomodus (Hub setzt .photo an die Bühne und ruft render() nicht): Waffe, Laser und Wurfbahn ausblenden
  // Prüfung beim Malen (Renderer ruft updateMatrixWorld vor dem Sichtbarkeits-Test), also auch im allerersten Fotomodus-Bild
  const vmUpdate = vm.root.updateMatrixWorld.bind(vm.root)
  vm.root.updateMatrixWorld = force => { const ph = stage.classList.contains('photo'); vm.root.visible = !ph; if (ph) { vm.laser.visible = vm.dot.visible = false; vm.arc.count = 0 } vmUpdate(force) }
  {
    const lm = fmesh(new THREE.BoxGeometry(0.004, 0.004, 1).translate(0, 0, -0.5), 'laser', style); lm.visible = false; lm.frustumCulled = false; root.add(lm); vm.laser = lm
    const dot = fmesh(new THREE.SphereGeometry(0.02, 8, 6), 'laser', style); dot.visible = false; root.add(dot); vm.dot = dot
    const arc = new THREE.InstancedMesh(new THREE.SphereGeometry(0.035, 6, 4), fmat('flash', style), 40); arc.userData.footMat = 'flash'; arc.count = 0; arc.frustumCulled = false; root.add(arc); vm.arc = arc
  }
  function ensureGun() {
    const w = curW, key = w.id + ':' + w.attach.join(',')
    if (vm.key === key) return vm.gun
    if (vm.gun) vm.root.remove(vm.gun)
    let gun = vm.guns.get(key)
    if (!gun) { gun = buildGun(w.id, w.attach, style); vm.guns.set(key, gun) }
    vm.root.add(gun); vm.gun = gun; vm.key = key
    return gun
  }
  const vmTmp = new THREE.Vector3()
  function vmWorld(anchor, fallback) {
    const gun = vm.gun, info = gun?.userData.info
    if (!info?.[anchor]) return fallback.clone()
    gun.updateWorldMatrix(true, false)
    return vmTmp.copy(info[anchor]).applyMatrix4(gun.matrixWorld).clone()
  }
  function updateViewModel(dt) {
    const w = curW, gun = ensureGun(), info = gun.userData.info, gr = gun.userData.groups
    vm.t += dt
    // Zielen: Visierlinie auf die Bildmitte
    const hip = info.hip, ads = [-(info.sightX || 0), -info.sightY, info.adsZ]
    const aR = lerp(pl.prevAds, pl.ads, alpha), e = aR * aR * (3 - 2 * aR)
    const pos = new THREE.Vector3(lerp(hip[0], ads[0], e), lerp(hip[1], ads[1], e), lerp(hip[2], ads[2], e))
    const rot = new THREE.Euler(0, 0, 0)
    // Schwanken nach Blickbewegung (träge)
    const dyaw = wrap(pl.yaw - vm.lastYaw), dpit = pl.pitch - vm.lastPitch; vm.lastYaw = pl.yaw; vm.lastPitch = pl.pitch
    vm.sway.x = lerp(vm.sway.x, clamp(dyaw / Math.max(dt, 1e-3) * 0.02, -0.08, 0.08), 1 - Math.exp(-dt * 10))
    vm.sway.y = lerp(vm.sway.y, clamp(dpit / Math.max(dt, 1e-3) * 0.02, -0.08, 0.08), 1 - Math.exp(-dt * 10))
    const sw = 1 - e // voll im Visier: kein Schwanken, Pendeln oder Kippen → Kimme und Korn bleiben genau auf der Bildmitte
    pos.x -= vm.sway.x * 0.25 * sw; pos.y -= vm.sway.y * 0.25 * sw; rot.y += vm.sway.x * 0.6 * sw; rot.x += vm.sway.y * 0.6 * sw
    // Gehen: Waffe pendelt
    const b = lerp(pl.prevBob, pl.bob, alpha), k = pl.bobAmt * sw * (pl.sprint ? 1.6 : 1)
    pos.x += Math.sin(b) * 0.011 * k; pos.y += -Math.abs(Math.cos(b)) * 0.012 * k + Math.sin(vm.t * 1.6) * 0.0018 * (1 - e)
    rot.z += Math.sin(b) * 0.02 * k
    // Sprint-Haltung
    vm.sprint = lerp(vm.sprint || 0, pl.sprint ? 1 : 0, 1 - Math.exp(-dt * 9))
    const sp = vm.sprint * sw
    pos.x -= sp * 0.04; pos.y -= sp * 0.05; rot.y += sp * 0.75; rot.x -= sp * 0.25; rot.z += sp * 0.2
    // Rückstoß
    vm.kick *= Math.exp(-dt * 14)
    pos.z += vm.kick * 0.045 * lerp(1, 0.6, e); rot.x += vm.kick * 0.07 * sw; pos.y += vm.kick * 0.006 * sw // im Visier nur gerade nach hinten
    // Nachladen
    const rl = pl.reloadT > 0 && pl.reloadTotal > 0 ? 1 - pl.reloadT / pl.reloadTotal : 0
    const rs = Math.sin(Math.min(1, rl) * Math.PI)
    if (w.perShell) { rot.z += ((pl.reloadT > 0 ? 0.35 : 0) + rs * 0.08) * sw; pos.y -= pl.reloadT > 0 ? 0.03 * sw : 0 }
    else if (w.type !== 'grenade') { rot.z += rs * 0.55 * sw; rot.x += rs * 0.25 * sw; pos.y -= rs * 0.05 * sw; pos.x -= rs * 0.03 * sw }
    if (gr.mag) { const out = rl > 0.12 && rl < 0.62 ? Math.min(1, (rl - 0.12) / 0.12) * (rl < 0.5 ? 1 : 1 - (rl - 0.5) / 0.12) : 0; gr.mag.position.y = -out * 0.22; gr.mag.visible = out < 0.95 }
    if (gr.pump) gr.pump.position.z = pl.pumpT > 0 ? Math.sin(clamp(1 - pl.pumpT / (w.interval * 0.9), 0, 1) * Math.PI) * 0.09 : 0
    if (gr.bolt) { const bt = pl.pumpT > 0 ? Math.sin(clamp(1 - pl.pumpT / (w.interval * 0.9), 0, 1) * Math.PI) : 0; gr.bolt.position.z = bt * 0.07; gr.bolt.rotation.z = bt * 0.9 }
    if (gr.slide) gr.slide.position.z = vm.flashT > 0 ? 0.025 : lerp(gr.slide.position.z, pl.ammo[w.id].mag > 0 ? 0 : 0.025, 1 - Math.exp(-dt * 30))
    if (gr.rocket) gr.rocket.visible = pl.ammo[w.id].mag > 0
    if (gr.nade) gr.nade.visible = pl.ammo[w.id].mag > 0 && pl.reloadT <= 0
    if (w.type === 'grenade' && pl.nadeHeld) { pos.z += 0.1; pos.y += 0.04; rot.x -= 0.5 }
    // Wechseln: runter und wieder hoch
    if (pl.swapT > 0) { const s = Math.sin(clamp(pl.swapT / 0.42, 0, 1) * Math.PI); pos.y -= s * 0.25; rot.x -= s * 0.6 }
    // Wand vor der Nase: Waffe zurückziehen
    const eye = eyePos(); aimDir(fireDir)
    ray.origin = { x: eye.x, y: eye.y, z: eye.z }; ray.dir = { x: fireDir.x, y: fireDir.y, z: fireDir.z }
    const wh = world.castRay(ray, 1.2, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_PROP), undefined, pl.body)
    vm.retract = lerp(vm.retract, wh ? clamp((0.95 - wh.timeOfImpact) / 0.6, 0, 1) : 0, 1 - Math.exp(-dt * 12))
    pos.z += vm.retract * 0.18 * sw; pos.y -= vm.retract * 0.06 * sw; rot.x += vm.retract * 0.55 * sw // dicht vor der Wand geht das Visier runter (step)
    gun.position.copy(pos); gun.rotation.copy(rot)
    // Mündungsfeuer
    vm.flashT -= dt
    const fl = gun.userData.flash
    fl.visible = vm.flashT > 0 && vm.flashScale > 0.3
    if (fl.visible) { fl.rotation.z = rnd() * 6.28; fl.scale.setScalar((0.7 + rnd() * 0.6) * (w.pellets > 1 || w.id === 'scharfschuetze' ? 1.6 : 1) * lerp(1, 0.5, e)) } // im Visier kleiner: Ziel bleibt sichtbar
    // Fernrohr: Waffe aus, Overlay an
    vm.scoped = pl.alive && w.scope && w.id !== 'pistole' && aR > 0.9
    gun.visible = !vm.scoped && pl.alive
    // Laser
    const showLaser = w.laser && pl.alive && pl.swapT <= 0 && info.laser
    vm.laser.visible = vm.dot.visible = !!showLaser
    if (showLaser) {
      const from = vmWorld('laser', eye)
      const dir = fireDir.clone(); ray.origin = { x: eye.x, y: eye.y, z: eye.z }
      const lh = world.castRay(ray, 80, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_ENEMY | G_HEAD | G_PROP), undefined, pl.body)
      const to = eye.clone().addScaledVector(dir, lh ? lh.timeOfImpact - 0.02 : 80)
      vm.laser.position.copy(from); vm.laser.lookAt(to); vm.laser.scale.set(1, 1, from.distanceTo(to))
      vm.dot.position.copy(to); vm.dot.scale.setScalar(clamp(from.distanceTo(to) * 0.05, 0.3, 2)); vm.dot.visible = !!lh
    }
    // Wurfbahn der Granate
    if (w.type === 'grenade' && pl.nadeHeld) {
      aimDir(fireDir, 0, 0.12); const p = eye.clone().addScaledVector(fireDir, 0.5), v = fireDir.clone().multiplyScalar(w.throw), m = new THREE.Matrix4()
      let n = 0
      for (let i = 0; i < 40 && n < 40; i++) {
        const st = 0.05; v.y -= 9.81 * st
        ray.origin = { x: p.x, y: p.y, z: p.z }; const l = v.length() * st; ray.dir = { x: v.x / v.length(), y: v.y / v.length(), z: v.z / v.length() }
        const h = world.castRay(ray, l, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_PROP))
        p.addScaledVector(v, h ? h.timeOfImpact / v.length() : st)
        m.makeScale(1, 1, 1).setPosition(p); vm.arc.setMatrixAt(n++, m)
        if (h) break
      }
      vm.arc.count = n; vm.arc.instanceMatrix.needsUpdate = true
    } else vm.arc.count = 0
  }

  // ---------- Eingabe ----------
  let inp = {}
  const keys = new Set(), edges = { slot: null, next: 0, nade: false, mode: false, reload: false, crouchT: false, fire: false }
  let look = { x: 0, y: 0 }, locked = false, lockWanted = false, crouchToggle = false
  const typing = t => t?.closest?.('input,textarea,select,[contenteditable]')
  // Waffenschrank offen: E oder Esc schließt, alle anderen Spiel-/Hub-Kürzel ruhen (Tab, Enter, Leertaste bedienen die Knöpfe)
  const kdS = e => {
    if (!schrankAuf || typing(e.target)) return
    e.stopImmediatePropagation()
    if (e.code === 'KeyE' || e.code === 'Escape') { e.preventDefault(); if (!e.repeat) schrank('zu') }
  }
  addEventListener('keydown', kdS, true)
  const kd = e => {
    if (typing(e.target)) return
    if (e.code === 'KeyE' && lager.length && !e.repeat) { schrank('auf'); if (schrankAuf) return }
    keys.add(e.code)
    if (/^Digit[1-9]$/.test(e.code)) edges.slot = +e.code.slice(5) - 1
    if (e.code === 'KeyG') edges.nade = true
    if (e.code === 'KeyB') edges.mode = true
    if (e.code === 'KeyR') edges.reload = true
    if (e.code === 'KeyC') crouchToggle = !crouchToggle
    if (e.code === 'KeyF' && locked) document.exitPointerLock?.()
    if (e.code === 'ControlLeft' || e.code === 'ControlRight') { e.preventDefault?.(); crouchToggle = false }
  }
  const ku = e => keys.delete(e.code)
  const mm = e => { if (locked) { look.x += e.movementX || 0; look.y += e.movementY || 0 } }
  const wheel = e => { if (!running()) return; edges.next += Math.sign(e.deltaY); e.preventDefault() }
  const click = () => {
    if (touch || locked || stage.classList.contains('photo')) return
    // Rohe Mausdaten (ohne Maus-Beschleunigung des Systems) = direkteres Zielen; ältere Browser: normal
    const plain = () => { try { const r = canvas.requestPointerLock?.(); r?.catch?.(() => { }) } catch { } }
    try { const r = canvas.requestPointerLock?.({ unadjustedMovement: true }); if (r?.catch) r.catch(plain); else if (!r) plain() } catch { plain() }
    lockWanted = true; suppressFire = true
    if (g.paused && pausedByLock) { g.paused = false; pausedByLock = false }
  }
  let suppressFire = false, pausedByLock = false
  const plc = () => {
    locked = document.pointerLockElement === canvas
    if (!locked && lockWanted && !schrankAuf && !g.paused && !g.over && !stage.classList.contains('photo') && running()) { g.paused = true; pausedByLock = true }
  }
  const running = () => !document.querySelector('#startOv:not(.hidden)')
  // mousemove liefert der Browser direkt vor jedem Bild, schon zusammengefasst. (pointerrawupdate feuert bei 1000-Hz-Mäusen
  // bis zu 1000-mal je Sekunde und verstopft den Haupt-Thread – das fühlte sich träge an.)
  // Klick gleich beim Drücken merken: auch ein Klick, der kürzer als ein Bild ist, löst aus
  const md = e => { if (locked && e.button === 0) edges.fire = true }
  addEventListener('keydown', kd); addEventListener('keyup', ku); document.addEventListener('mousemove', mm); canvas.addEventListener('mousedown', md)
  canvas.addEventListener('wheel', wheel, { passive: false }); canvas.addEventListener('click', click); document.addEventListener('pointerlockchange', plc)
  function readInput() {
    const k = c => keys.has(c), T = fhud.touch
    const I = {
      mx: (k('KeyD') ? 1 : 0) - (k('KeyA') ? 1 : 0), my: (k('KeyW') ? 1 : 0) - (k('KeyS') ? 1 : 0),
      fire: !!inp.fire || T.fire, aim: !!(inp.aim || inp.alt) || T.aim, jump: !!(inp.jump || inp.brake) || T.jump,
      sprint: !!(inp.sprint || inp.boost), crouch: !!inp.crouch || k('ControlLeft') || k('ControlRight') || crouchToggle || T.crouch,
      reload: !!(inp.reload || inp.flip) || edges.reload || T.reload, nade: !!inp.nade || edges.nade || T.nade, lookX: inp.lookX || 0, lookY: inp.lookY || 0,
    }
    // Hub-Eingabe (W/S = throttle, A/D = steer) und Test-Eingabe (moveX/moveY)
    if (!I.mx && !I.my) { I.mx = inp.moveX ?? -(inp.steer || 0); I.my = inp.moveY ?? (inp.throttle || 0) }
    if (T.move.x || T.move.y) { I.mx = T.move.x; I.my = T.move.y; if (T.move.y > 0.92) I.sprint = true }
    try { const gp = navigator.getGamepads?.()[0]; if (gp) { const ax = i => Math.abs(gp.axes[i] || 0) > 0.15 ? gp.axes[i] : 0; if (ax(0) || ax(1)) { I.mx = ax(0); I.my = -ax(1) } look.x += ax(2) * 14; look.y += ax(3) * 10; if (gp.buttons[7]?.value > 0.3) I.fire = true; if (gp.buttons[6]?.value > 0.3) I.aim = true; if (gp.buttons[0]?.pressed) I.jump = true; if (gp.buttons[2]?.pressed) I.reload = true; if (gp.buttons[10]?.pressed) I.sprint = true; if (gp.buttons[1]?.pressed) I.crouch = true } } catch { }
    if (edges.fire) { I.fire = true; edges.fire = false }
    if (suppressFire) { if (I.fire) I.fire = false; else suppressFire = false }
    if (T.swap && !edges.touchSwap) { edges.next += 1 } edges.touchSwap = T.swap
    let slot = inp.weapon ?? edges.slot
    if (typeof slot === 'string') slot = pl.weapons.indexOf(slot)
    I.slot = slot; I.next = edges.next; I.mode = edges.mode || !!inp.mode
    edges.slot = null; edges.next = 0; edges.nade = false; edges.mode = false; edges.reload = false
    T.reload = false; T.nade = false
    return I
  }

  // ---------- Hauptschritt ----------
  // Maus/Touch-Blick sofort übernehmen: vor jedem Physikschritt (Schüsse gehen dorthin, wo man gerade hinschaut) und vor jedem Bild
  function takeLook() {
    const T = fhud.touch
    if (pl.alive && !g.paused && !schrankAuf) {
      const p = P(), sens = 0.0022 * (p.sens || 1) * (PREFS.sens || 1) * (fovNow / p.fov)
      pl.yaw -= (look.x + T.look.x * 1.9) * sens; pl.pitch = clamp(pl.pitch - (look.y + T.look.y * 1.9) * sens * (PREFS.invertY ? -1 : 1), -1.5, 1.5)
    }
    look.x = look.y = 0; T.look.x = T.look.y = 0
  }
  function step(dt) {
    if (!pl) return
    keepPrev()
    if (g.paused || schrankAuf) return
    takeLook()
    g.time += dt
    if (on.tick) call('tick', dt)
    if (g.comboT > 0) g.comboT -= dt; else g.combo = 1
    const I = readInput()
    curW = stats()
    if (pl.alive) {
      if (I.lookX || I.lookY) { pl.yaw -= I.lookX; pl.pitch = clamp(pl.pitch - I.lookY, -1.5, 1.5) }
      if (I.slot != null && I.slot >= 0) selectWeapon(I.slot)
      if (I.next) selectWeapon(pl.cur + I.next)
      curW = stats()
      if (I.mode) { pl.modes[curW.id] = ((pl.modes[curW.id] || 0) + 1) % curW.modes.length; hud.toast?.(MODE_NAMES[curW.modes[pl.modes[curW.id]]] || '', 600) }
      pl.ads = clamp(pl.ads + (I.aim && pl.swapT <= 0 && vm.retract < 0.35 && (pl.reloadT <= 0 || curW.perShell) ? 1 : -1) * dt / Math.max(0.05, curW.adsTime), 0, 1)
      movePlayer(dt, I)
      weaponStep(dt, I)
      // Erholung
      const p = P()
      if (p.regen > 0 && g.time - pl.lastHurt > p.regenDelay && pl.hp < pl.maxHp) pl.hp = Math.min(pl.maxHp, pl.hp + p.regen * dt)
      for (let i = crates.length - 1; i >= 0; i--) { const c = crates[i]; c.t += dt; if (c.m.position.distanceTo(pl.pos) < 1.3) { give('ammo'); sfx.swap(); audio.play?.('pickup'); hud.toast?.('+ Munition', 700); root.remove(c.m); c.m.traverse(o => o.geometry?.dispose()); crates.splice(i, 1); call('pickup', 'ammo') } else if (c.t > 40) { root.remove(c.m); c.m.traverse(o => o.geometry?.dispose()); crates.splice(i, 1) } }
    } else {
      pl.deadT += dt; pl.vel.set(0, 0, 0); pl.ads = Math.max(0, pl.ads - dt / 0.15); pl.sprint = false
      if (!pl.grounded) movePlayer(dt, { mx: 0, my: 0 })
    }
    let i = 0
    for (const e of [...enemies]) stepEnemy(e, dt, i++)
    stepProjs(dt)
    if (cars.length) stepCars(dt)
    if (bau) { const others = []; for (const e of enemies) if (e.alive) others.push(e.pos); bau.update(dt, pl.pos, others) }
    world.step()
    // Welle geschafft?
    if (!free && waves && !g.over && g.wave > 0 && g.enemies().length === 0) {
      g.waveDelay = (g.waveDelay ?? 3) - dt
      if (g.waveDelay <= 0) { call('waveCleared', g.wave); g.waveDelay = undefined; startWave() }
    }
  }
  const MODE_NAMES = { auto: 'Dauerfeuer', burst: 'Feuerstoß', semi: 'Einzelfeuer', pump: 'Pumpe', bolt: 'Repetierer', wurf: 'Wurf' }
  let waves = false

  // ---------- Bild ----------
  const camE = new THREE.Euler(0, 0, 0, 'YXZ'), mkV = new THREE.Vector3()
  let fovNow = 70, fovRun = 0, envK = 1, envBase = 1, shadowN = 0
  const sunX = new THREE.Vector3(), sunY = new THREE.Vector3(), sunZ = new THREE.Vector3(), sunC = new THREE.Vector3()
  const rp = new THREE.Vector3() // gezeichnete Spielerposition (zwischen zwei Physikschritten)
  function render(dt) {
    if (!pl) return
    fx.update(dt)
    const p = P()
    // Blick (Maus/Touch) pro Bild – flüssiger als pro Physikschritt
    takeLook()
    if (g.paused && locked) document.exitPointerLock?.()
    curW = curW || stats()
    // Kamera: Augenhöhe + Wippen + Landen + Rückstoß + Wackeln
    pl.crouch = lerp(pl.crouch, pl.crouched ? 1 : 0, 1 - Math.exp(-dt * 12))
    pl.dip = lerp(pl.dip, 0, 1 - Math.exp(-dt * 7))
    const sk0 = Math.exp(-dt * 14); pl.stepOff *= sk0; pl.stepNew *= sk0
    const adsR = lerp(pl.prevAds, pl.ads, alpha), bob = lerp(pl.prevBob, pl.bob, alpha); rp.lerpVectors(pl.prev, pl.pos, alpha)
    const bobK = pl.bobAmt * (1 - adsR) * (pl.sprint ? 1.4 : 1)
    const shake = fx.shakeOffset()
    const deadK = pl.alive ? 0 : clamp(pl.deadT / 1.2, 0, 1)
    viewEye.set(
      rp.x + Math.cos(pl.yaw) * Math.sin(bob) * 0.025 * bobK,
      rp.y + lerp(eyeH(), 0.3, deadK) + pl.stepOff - pl.stepNew * (1 - alpha) - pl.dip + Math.abs(Math.cos(bob)) * 0.04 * bobK - 0.02 * bobK,
      rp.z - Math.sin(pl.yaw) * Math.sin(bob) * 0.025 * bobK)
    camera.position.set(viewEye.x + (rnd() - 0.5) * shake * 0.3, viewEye.y + (rnd() - 0.5) * shake * 0.3, viewEye.z)
    camE.set(pl.pitch + pl.punch.y, pl.yaw + pl.punch.x, Math.sin(bob) * 0.006 * bobK + deadK * 0.7)
    camera.quaternion.setFromEuler(camE)
    // Zoom hängt direkt am Anlegen (kein Nachziehen), nur das Sprint-Weitwinkel gleitet
    fovRun = lerp(fovRun, pl.sprint ? 6 : 0, 1 - Math.exp(-dt * 10))
    fovNow = lerp(p.fov + fovRun, Math.min(p.fov, curW.fov), adsR * adsR)
    // Hochformat (Handy): Sichtfeld gilt waagrecht, sonst sieht man nur einen schmalen Streifen
    const asp = camera.aspect || 1
    camera.fov = asp < 1 ? Math.min(100, 2 * Math.atan(Math.tan(fovNow * Math.PI / 360) / asp) * 180 / Math.PI) : fovNow
    camera.updateProjectionMatrix(); camera.updateMatrixWorld(true)
    // Drinnen: Himmelslicht gedämpft (Räume nicht milchig hell), draußen voll
    if (bau) { envK = lerp(envK, bau.drinnen ? 0.4 : 1, 1 - Math.exp(-dt * 3)); if (scene.environment) scene.environmentIntensity = envBase * envK }
    const roomNow = bau?.drinnen ? 'innen' : 'aussen'; if (sfx.room !== roomNow) sfx.setRoom(roomNow) // Hall: drinnen kurz, draußen Echo
    if (ctx.sun) {
      // Schattenkarte wandert nur in ganzen Schattenpixeln mit: Schattenkanten krabbeln beim Laufen nicht
      const sc = ctx.sun.shadow.camera, tx = (sc.right - sc.left) / ctx.sun.shadow.mapSize.x
      sunZ.copy(ctx.sunOff).normalize(); sunX.set(0, 1, 0).cross(sunZ).normalize(); sunY.crossVectors(sunZ, sunX)
      sunC.set(pl.pos.x, 0, pl.pos.z); const a = sunC.dot(sunX), b = sunC.dot(sunY)
      sunC.addScaledVector(sunX, Math.round(a / tx) * tx - a).addScaledVector(sunY, Math.round(b / tx) * tx - b)
      ctx.sun.target.position.copy(sunC); ctx.sun.position.copy(sunC).add(ctx.sunOff)
    }
    // Leistung: Sonnenschatten nur jedes zweite Bild neu malen (die Stadt steht still, nur Soldaten bewegen sich); Kino malt immer
    if (ctx.sun?.castShadow && !ctx.csm && quality !== 'kino') { const s = ctx.sun.shadow; s.autoUpdate = false; if ((shadowN ^= 1) || dt === 0) s.needsUpdate = true }
    updateViewModel(dt)
    updateShells(dt); updateTracers(dt)
    // Soldaten stellen
    for (const e of enemies) {
      e.mesh.position.lerpVectors(e.prev, e.pos, alpha); e.mesh.rotation.y = e.prevYaw + wrap(e.yaw - e.prevYaw) * alpha
      const near = e.pos.distanceTo(pl.pos) < 70
      e.mesh.visible = near || !e.alive
      if (near) pose(e.mesh, e.anim)
      const sk = e.mesh.userData.sk, want = e.flashT > 0 && e.alive ? 'soldierHit' : 'soldier'
      if (sk.userData.footMat !== want) { sk.userData.footMat = want; sk.material = fmat(want, style) }
    }
    for (const c of crates) { c.m.rotation.y += dt * 1.2 }
    for (const c of culls) c.obj.visible = c.c.distanceTo(camera.position) < c.d
    if (markers.size) { // Zielmarkierungen: auf den Bildschirm projizieren, hinter der Kamera an den Rand
      const W2 = canvas.clientWidth, H2 = canvas.clientHeight, list = []
      for (const [id, m] of markers) {
        const v = mkV.set(m.pos.x, m.pos.y ?? 0, m.pos.z).project(camera), behind = v.z > 1
        let x = v.x, y = v.y; if (behind) { x = -x; y = -y }
        const edge = behind || Math.abs(x) > 0.92 || Math.abs(y) > 0.86
        if (edge) { const k = Math.max(Math.abs(x) / 0.92, Math.abs(y) / 0.86, 1e-6); x /= k; y /= k; if (behind && Math.abs(y) < 0.86 && Math.abs(x) < 0.9) x = x < 0 ? -0.92 : 0.92 }
        const d = Math.round(Math.hypot(m.pos.x - pl.pos.x, (m.pos.y ?? 0) - pl.pos.y, m.pos.z - pl.pos.z))
        const lw = (m.text.length + String(d).length + 5) * 6.6 + 8 // geschätzte Breite der Beschriftung (px)
        let px = (x * 0.5 + 0.5) * W2, py = (-y * 0.5 + 0.5) * H2
        if (!edge) px = clamp(px, lw / 2 + 4, W2 - lw / 2 - 4) // Beschriftung nie abgeschnitten
        list.push({ id, m, px, py, d, edge, lw, compact: false })
      }
      // Aufräumen: Rauten am selben Rand untereinander, überlappende Beschriftungen ohne Entfernung
      const ed = list.filter(a => a.edge).sort((a, b) => a.py - b.py)
      for (let i = 1; i < ed.length; i++) for (let k = 0; k < i; k++) if (Math.abs(ed[i].px - ed[k].px) < 20 && Math.abs(ed[i].py - ed[k].py) < 18) ed[i].py = ed[k].py + 18
      const on = list.filter(a => !a.edge).sort((a, b) => a.d - b.d)
      for (let i = 0; i < on.length; i++) for (let k = 0; k < i; k++) if (Math.abs(on[i].px - on[k].px) < (on[i].lw + on[k].lw) / 2 && Math.abs(on[i].py - on[k].py) < 34) { on[i].compact = on[k].compact = true; if (Math.abs(on[i].py - on[k].py) < 16) on[i].py = on[k].py + 16 }
      for (const a of list) fhud.marker(a.id, { x: a.px, y: a.py, text: a.m.text, short: a.m.short, dist: a.d, color: a.m.color, edge: a.edge, compact: a.compact })
    }
    // HUD
    const w = curW, a = pl.ammo[w.id]
    const spreadPx = spreadNow(w) / Math.tan(camera.fov * Math.PI / 360) * (canvas.clientHeight / 2)
    const mode = w.modes[(pl.modes[w.id] || 0) % w.modes.length]
    let hint = ''
    if (!pl.alive) hint = ''
    else if (pl.reloadT > 0 && w.type !== 'grenade') hint = 'Lädt nach …'
    else if (a.mag === 0 && a.reserve === 0 && w.type !== 'grenade') hint = 'Keine Munition – Waffe wechseln'
    else if (a.mag <= Math.ceil(w.mag * 0.25) && a.reserve > 0 && w.type !== 'grenade') hint = touch ? 'Nachladen: LADEN' : 'R – Nachladen'
    else if (!touch && !locked && running() && !g.paused) hint = 'Klicken – Maus fangen'
    else if (g.paused && pausedByLock) hint = 'Pause – klicken zum Weiterspielen'
    else if (touch && asp < 0.8 && g.time < 8) hint = 'Tipp: Handy quer halten'
    else if (!touch && lager.length && g.time < 9) hint = 'E – Waffenschrank'
    fhud.update({ hp: pl.hp, maxHp: pl.maxHp, mag: a.mag, reserve: a.reserve, low: a.mag <= Math.ceil(w.mag * 0.25), weapon: w.name, mode: MODE_NAMES[mode] || mode,
      attach: w.attach.map(x => ATTACHMENTS[x].name).join(' · '), spreadPx, ads: pl.ads > 0.6 && w.type !== 'grenade', scope: vm.scoped, hint, stamina: pl.stamina,
      slots: pl.weapons.map((id, i) => [i + 1, WEAPONS[id].short || WEAPONS[id].name, i === pl.cur]) })
    hud.update?.({ hp: pl.hp, maxHp: pl.maxHp, score: g.score, wave: g.wave, info: g.info ?? (free || !waves ? `${g.enemies().length} Gegner` : undefined), combo: g.combo, chips: '', ammo: [], speed: 0, cam: 'ego', enemies: g.enemies().length })
  }

  function applyLook() {
    applyStyle(ctx, style, quality); envBase = scene.environmentIntensity ?? 1
    for (const e of enemies) setSquad(e.mesh, squadFor(e.squad, style))
    settleTree(scene)
    restyle(root, style); restyle(vm.root, style); for (const gun of vm.guns.values()) restyle(gun, style)
    const sh = shadowsOn(quality)
    root.traverse(o => { if (o.isMesh && o.userData.footMat && !o.isInstancedMesh) { o.castShadow = sh && o.userData.castShadow !== false; o.receiveShadow = sh } })
  }

  return {
    async init(restore) {
      const { makeMaterial } = await import('../styles.js')
      makeMat = o => makeMaterial(style, o.userData.role, o.userData.matOpts)
      const wm = modelSpec(W.model, { size })
      if (wm) { try { worldModel = { obj: await loadModel(wm.url, { spec, ...wm, ground: true, shadows: true }), spec: wm } } catch (e) { reportModelError(e, hud, 'Ort fehlt – Platz genommen') } }
      const gs = groundSpec(W.ground)
      if (gs) { try { groundTex = { set: await loadTextureSet(gs.texture, { spec, gs }), spec: gs } } catch (e) { reportModelError(e, hud, 'Boden fehlt – Standard genommen') } }
      if (skySpec) { try { ctx.sky = await loadSky(skySpec, { spec }) } catch (e) { reportModelError(e, hud, 'Himmel fehlt – Standard genommen') } }
      if (restore) { style = restore.style || style; quality = restore.quality || quality; g.score = restore.score || 0 }
      buildWorld()
      world.step() // Kollider für Abfragen bekannt machen
      if (bau && !Array.isArray(pd.spawn)) { const s = bauSpawn(); if (s) Object.assign(spawn, s) }
      ladeSchrank()
      makePlayer(restore?.player)
      world.step()
      curW = stats()
      for (const s of spec.enemies?.place || []) spawnEnemy(s)
      waves = !free && (!!spec.enemies?.waves || !(spec.enemies?.place?.length))
      applyLook()
      if (quality !== 'low') for (let i = 0; i < 4; i++) fx.flash(new THREE.Vector3(0, -50, 0), 0xffb060, 0, 0.001, 1) // Licht-Pool vorab: kein Ruckler beim ersten Schuss
      render(0)
      call('start', restore?.mission)
      world.step()
      if (waves) { g.wave = Math.max(0, (restore?.wave || 1) - 1); startWave() }
    },
    setInput(i) { inp = i || {} },
    step, render,
    setAlpha(a) { alpha = clamp(+a || 0, 0, 1) }, // Hub: Anteil bis zum nächsten Physikschritt (ohne Aufruf 1 = letzter Stand)
    setStyle(s) { style = s; applyLook() },
    setQuality(q) { quality = q; applyLook() },
    setCamera() { },
    get style() { return style }, get quality() { return quality }, get camera() { return 'ego' }, get cameras() { return cams },
    state() {
      return { style, quality, cam: 'ego', mission: on.saveRun?.(g), wave: g.wave, score: g.score, player: { p: [pl.pos.x, pl.pos.y, pl.pos.z], yaw: pl.yaw, pitch: pl.pitch, hp: pl.hp, ammo: Object.fromEntries(Object.entries(pl.ammo).map(([k, v]) => [k, { ...v }])), weapon: curId(), grounded: pl.grounded, crouch: pl.crouched, ads: pl.ads, world: W.model?.url || null } }
    },
    // Regler: Waffenwerte werden pro Schuss gelesen; Aufsätze/Magazin hier nachziehen
    retune(key) {
      if (!pl) return
      curW = stats()
      if (key === 'world.nass') bau?.setNass(spec.world?.nass)
      if (/^(weapons|loadout)\./.test(key)) magKappen()
      if (/^loadout\./.test(key) && lager.length) { let da = false; try { da = !!localStorage.getItem(lagerKey) } catch { } if (da) merkeSchrank() } // Regler und Schrank bleiben gleich
      if (schrankAuf) fhud.schrank.zeige(schrankDaten())
    },
    async setGround(v) { const gs = groundSpec(v); groundTex = gs ? { set: await loadTextureSet(gs.texture, { spec, gs }), spec: gs } : null; applyGroundTex(); return !!groundMesh },
    async setSky(v) { ctx.sky = v ? await loadSky(v, { spec }) : null; applyStyle(ctx, style, quality); envBase = scene.environmentIntensity ?? 1; settleTree(scene); return true },
    world: () => ({ model: worldModel?.obj.userData.model || null, ground: groundTex?.set.dir || null, sky: !!ctx.sky, size, cover: coverPts.length, groundY: (x, z) => groundY(x, z) }),
    g, player: () => pl,
    // Helfer für Bau-Kit und Tests
    foot: { addCollider, addBox, addObject, removeObject, groundY, R, world, cover: coverPts, surfaceOf },
    weapon: () => curW && { ...curW, ammo: { ...pl.ammo[curW.id] } },
    aimAt(x, y, z) { const e = shotEye(),dx = x - e.x, dy = y - e.y, dz = z - e.z; pl.yaw = Math.atan2(-dx, -dz); pl.pitch = Math.atan2(dy, Math.hypot(dx, dz)); pl.punch.set(0, 0) },
    dispose() {
      removeEventListener('keydown', kdS, true); removeEventListener('keydown', kd); removeEventListener('keyup', ku); document.removeEventListener('mousemove', mm); canvas.removeEventListener('mousedown', md)
      canvas.removeEventListener('wheel', wheel); canvas.removeEventListener('click', click); document.removeEventListener('pointerlockchange', plc)
      if (locked) document.exitPointerLock?.()
      fhud.dispose(); sfx.dispose()
      disposed = true; for (const id of timers) clearTimeout(id); timers.clear()
      // GPU-Speicher: Geometrien, die dieser Lauf neu gebaut hat (Stadt/Häuser/Kulisse, Boden, Blöcke, Einschläge, Spuren …).
      // Geteilte Materialien (Bau-Kit/Fuß-Kit-Cache) und zwischengespeicherte Formen (Soldaten) bleiben.
      const geos = new Set(), take = o => o?.traverse(m => { if (m.geometry) geos.add(m) })
      if (bau) for (const b of [...bau.parts, ...bau.kulisse, ...(bau.extra || [])]) take(b.group || b)
      for (const m of [groundMesh, decals, trMesh, shellMesh, vm.laser, vm.dot, vm.arc]) take(m)
      for (const c of crates) take(c.m)
      for (const m of root.children) if (m.userData.static || m.userData.ownGeo) take(m)
      for (const m of geos) { if (m.userData.ownMat) m.material.dispose(); m.geometry.dispose(); if (m.isInstancedMesh) m.dispose?.() }
      if (groundMesh?.material) groundMesh.material.dispose?.()
      bau?.dispose(); fx.clear(); scene.remove(root); camera.remove(vm.root); scene.remove(camera)
      camera.near = oldNear; camera.updateProjectionMatrix()
      for (const r of projs) root.remove(r.mesh)
      tracers.length = 0
      world.free()
    },
  }
}
