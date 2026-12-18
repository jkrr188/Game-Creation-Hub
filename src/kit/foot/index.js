// Zu-Fuß-/Ego-Shooter-Laufzeit (runtime: 'foot'): Rapier-Charakter-Controller, Waffen mit Aufsätzen,
// Soldaten-KI (Patrouille → Alarm → Deckung/Seitwärts → Feuer), deutsches HUD, Handy-Steuerung.
// Gleicher Vertrag wie runGame/runMoto (init/step/render/setInput/…/retune/setGround/setSky/world/dispose).
import * as THREE from 'three/webgpu'
import { createWorld } from '../physics.js'
import { applyStyle } from '../styles.js'
import { createFx } from '../fx.js'
import { BUILD } from '../models.js'
import { loadModel, modelSpec, reportModelError, loadTextureSet, groundSpec, loadSky, collectTriangles } from '../assets.js'
import { WEAPONS, ATTACHMENTS, weaponStats, PLAYER, ENEMY, evalCount } from './data.js'
import { fmat, fmesh, restyle, boxGeo } from './mats.js'
import { Parts } from './parts.js'
import { buildGun, buildProjectile } from './guns.js'
import { buildSoldier, pose } from './soldier.js'
import { createSfx } from './sfx.js'
import { createFootHud } from './hud.js'

export { footSetup, WEAPONS, ATTACHMENTS, weaponStats } from './data.js'
export const defineGame = spec => spec

// Kollisionsgruppen (Bit je Art); Abfragen nutzen (alle << 16) | Maske
const G_WORLD = 1, G_PLAYER = 2, G_ENEMY = 4, G_HEAD = 8, G_PROP = 16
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
const SURF_DUST = { stein: 0x9a958c, erde: 0x6e5038, gras: 0x5f6b3c, kies: 0x8c867a, holz: 0x7a5a3a, metall: 0xd8d0c0 }

export function runFoot({ R, scene, camera, renderer, spec, audio, hud }) {
  const world = createWorld(R)
  const ctx = { scene, renderer, lights: [], light: spec.world?.light }
  const fx = createFx(scene)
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
  const fhud = createFootHud(stage, { touch })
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
  }

  // ---------- Welt ----------
  const surfOf = new Map() // Collider-Handle → Boden-Art
  const coverPts = []     // { x, z, nx, nz } Deckungspunkte hinter Blöcken
  const culls = []        // { obj, d } – weit weg = unsichtbar
  let groundMesh = null, groundTex = null, worldModel = null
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
      if (built) { m = fmesh(boxGeo(w, h, d), key, style); m.position.set(x, y, z); m.quaternion.copy(q); m.castShadow = m.receiveShadow = quality !== 'low'; root.add(m) }
      else { const e = new THREE.Euler().setFromQuaternion(q); statics.box(w, h, d, key, [x, y, z], [e.x, e.y, e.z]) }
    }
    if (cover && h >= 0.9 && !pitch) for (const [lx, lz] of [[w / 2 + 0.55, 0], [-w / 2 - 0.55, 0], [0, d / 2 + 0.55], [0, -d / 2 - 0.55]]) {
      const cs = Math.cos(yaw * Math.PI / 180), sn = Math.sin(yaw * Math.PI / 180)
      const px = x + lx * cs + lz * sn, pz = z - lx * sn + lz * cs, l = Math.hypot(lx, lz)
      coverPts.push({ x: px, z: pz, nx: (lx * cs + lz * sn) / l, nz: (-lx * sn + lz * cs) / l, h, used: null })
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
            for (const [lx, lz] of [[w / 2 + 0.55, 0], [-w / 2 - 0.55, 0], [0, d / 2 + 0.55], [0, -d / 2 - 0.55]]) { const l = Math.hypot(lx, lz); coverPts.push({ x: p.x + lx * cs + lz * sn, z: p.z - lx * sn + lz * cs, nx: (lx * cs + lz * sn) / l, nz: (-lx * sn + lz * cs) / l, h, used: null }) }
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
    obj.traverse(m => { if (m.isMesh) { if (m.userData.role) m.material = makeMat(m); m.castShadow = m.receiveShadow = quality !== 'low' } })
    if (m0(obj)) restyle(obj, style)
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
    } else {
      const c = world.createCollider(R.ColliderDesc.cuboid(half + 30, 0.5, half + 30).setTranslation(0, -0.5, 0).setFriction(1).setCollisionGroups(grp(G_WORLD)), fixed)
      surfOf.set(c.handle, surfaceOf(groundTex?.spec?.texture || (typeof W.ground === 'string' ? W.ground : W.ground?.texture) || 'beton'))
      const ground = new THREE.Mesh(new THREE.PlaneGeometry(size + 60, size + 60), new THREE.MeshBasicMaterial())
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
    for (const list of Object.values(statics.merged())) for (const [geo, key] of list) { const m = fmesh(geo, key, style); m.castShadow = m.receiveShadow = quality !== 'low'; m.userData.static = true; root.add(m) }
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
  function groundRepeat() { const gs = groundTex?.spec || {}; return gs.repeat > 0 ? gs.repeat : (size + 60) / (gs.tile > 0 ? gs.tile : 4) }
  function applyGroundTex() {
    if (!groundMesh) return
    const o = groundMesh.userData.matOpts
    if (groundTex) { o.texSet = groundTex.set; o.texRepeat = groundRepeat() } else { delete o.texSet; delete o.texRepeat }
    const old = groundMesh.material; groundMesh.material = makeMat(groundMesh); old?.dispose?.()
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
  function makePlayer(st) {
    const y = groundY(spawn.x, spawn.z)
    const body = world.createRigidBody(R.RigidBodyDesc.kinematicPositionBased().setTranslation(spawn.x, y + 0.9 + 0.05, spawn.z))
    const col = world.createCollider(R.ColliderDesc.capsule(STAND, RAD).setCollisionGroups(grp(G_PLAYER)), body)
    const weapons = loadout(), ammo = {}
    for (const id of weapons) { const w = weaponStats(spec, id); ammo[id] = { mag: w.mag, reserve: w.reserve } }
    const start = Math.max(0, weapons.indexOf(spec.loadout?.start))
    pl = {
      type: 'player', body, col, pos: new THREE.Vector3(spawn.x, y + 0.05, spawn.z), vel: new THREE.Vector3(), yaw: spawn.yaw, pitch: 0, punch: new THREE.Vector2(),
      hp: pd.hp, maxHp: pd.hp, alive: true, grounded: true, crouch: 0, crouched: false, stamina: 1, sprint: false, ads: 0, weapons, cur: start, ammo, modes: {},
      reloadT: 0, reloadTotal: 0, fireCd: 0, burst: 0, trig: false, pumpT: 0, swapT: 0, lastHurt: -99, bob: 0, bobAmt: 0, dip: 0, lastStep: 0, bloom: 0, shots: 0, nadeHeld: false, deadT: 0, fallV: 0,
    }
    if (st?.p) { pl.pos.set(...st.p); body.setTranslation({ x: st.p[0], y: st.p[1] + 0.9, z: st.p[2] }, true); pl.yaw = st.yaw ?? pl.yaw; pl.pitch = st.pitch ?? 0; pl.hp = st.hp ?? pl.hp; for (const [k, v] of Object.entries(st.ammo || {})) if (pl.ammo[k]) Object.assign(pl.ammo[k], v); if (st.weapon) pl.cur = Math.max(0, weapons.indexOf(st.weapon)) }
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
    const wantSprint = I.sprint && my > 0.3 && !pl.crouched && pl.ads < 0.3 && pl.reloadT <= 0 && pl.stamina > 0.05 && pl.grounded
    pl.sprint = wantSprint || (pl.sprint && I.sprint && my > 0.3 && pl.stamina > 0 && !pl.crouched)
    if (p.stamina > 0) pl.stamina = clamp(pl.stamina + (pl.sprint ? -dt / p.stamina : dt / (p.stamina * 1.5)), 0, 1)
    let spd = p.speed * (pl.sprint ? p.sprint : 1) * (pl.crouched ? p.crouch : 1) * lerp(1, 0.55, pl.ads) * (w?.mobility ?? 1)
    const tx = (right.x * mx + fwd.x * my) * spd, tz = (right.z * mx + fwd.z * my) * spd
    const acc = pl.grounded ? (ml > 0.05 ? 38 : 26) : 5
    const dvx = tx - pl.vel.x, dvz = tz - pl.vel.z, dl = Math.hypot(dvx, dvz), st = Math.min(dl, acc * dt)
    if (dl > 1e-6) { pl.vel.x += dvx / dl * st; pl.vel.z += dvz / dl * st }
    if (I.jump && pl.grounded && !pl.jumpLock) { pl.vel.y = p.jump; pl.grounded = false; pl.jumpLock = true; if (pl.crouched) setCrouch(false) }
    if (!I.jump) pl.jumpLock = false
    pl.vel.y -= p.gravity * dt
    const wasGround = pl.grounded, vy0 = pl.vel.y
    const want = { x: pl.vel.x * dt, y: pl.vel.y * dt, z: pl.vel.z * dt }
    cc.computeColliderMovement(pl.col, want, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_ENEMY | G_PROP))
    const mv = cc.computedMovement()
    pl.grounded = cc.computedGrounded()
    if (cc.numComputedCollisions() > 0) { pl.vel.x = mv.x / dt; pl.vel.z = mv.z / dt }
    if (pl.grounded && pl.vel.y < 0) pl.vel.y = -0.5
    if (want.y > 0 && mv.y < want.y * 0.5) pl.vel.y = Math.min(pl.vel.y, 0) // Kopf gestoßen
    const b = pl.body.translation()
    const nx = b.x + mv.x, ny = b.y + mv.y, nz = b.z + mv.z
    pl.body.setNextKinematicTranslation({ x: nx, y: ny, z: nz })
    pl.pos.set(nx, ny - 0.9, nz)
    if (pl.grounded && !wasGround && vy0 < -3.5) {
      pl.dip = Math.min(0.2, -vy0 * 0.016); sfx.land(Math.min(1, -vy0 / 10)); fx.shake(Math.min(0.15, -vy0 * 0.01))
      if (vy0 < -13) hurtPlayer((-vy0 - 13) * 7, null, 'fall')
    }
    if (ny < -30) { pl.body.setTranslation({ x: spawn.x, y: groundY(spawn.x, spawn.z) + 1, z: spawn.z }, true); pl.vel.set(0, 0, 0) }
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
  let squad = W.squad || (style === 'realistic' ? 'stadt' : 'wald')
  function spawnEnemy({ pos, yaw, patrol, hp, squad: sq, hold } = {}) {
    const e0 = E()
    let x, z
    if (pos) [x, z] = pos
    else { const s = spawnPoint(); x = s.x; z = s.z }
    const y = groundY(x, z)
    const body = world.createRigidBody(R.RigidBodyDesc.kinematicPositionBased().setTranslation(x, y + 0.82, z))
    const col = world.createCollider(R.ColliderDesc.capsule(0.45, 0.3).setCollisionGroups(grp(G_ENEMY)), body)
    const head = world.createCollider(R.ColliderDesc.ball(0.15).setTranslation(0, 0.81, 0).setSensor(true).setCollisionGroups(grp(G_HEAD)), body)
    const mesh = buildSoldier(style, sq || squad); root.add(mesh)
    mesh.traverse(o => { if (o.isMesh) { o.castShadow = quality !== 'low'; o.receiveShadow = quality !== 'low' } })
    const yy = yaw != null ? yaw * Math.PI / 180 : Math.atan2(pl.pos.x - x, pl.pos.z - z)
    const e = {
      type: 'enemy', alive: true, hp: hp ?? e0.hp + g.wave * 6, maxHp: hp ?? e0.hp + g.wave * 6, body, col, head, mesh, pos: new THREE.Vector3(x, y, z), vel: new THREE.Vector3(), vy: 0,
      yaw: yy, wantYaw: yy, state: 'patrol', t: 0, react: 0, patrol: (patrol || []).map(([a, b]) => new THREE.Vector3(a, 0, b)), pi: 0, hold: !!hold,
      fireCd: 1 + rnd(), burst: 0, seeT: 0, sees: false, lookT: rnd() * 0.2, last: null, cover: null, crouch: 0, crouched: false, strafe: rnd() < 0.5 ? 1 : -1, decideT: 0, stuck: 0, goal: null,
      anim: { walk: 0, phase: rnd() * 6, crouch: 0, aim: 0, pitch: 0, hitT: 0, hitSide: 1, dead: 0, deadDir: 1, deadSide: 0 }, deadT: 0, flashT: 0, tags: new Set(),
    }
    byCol.set(col.handle, { e, head: false }); byCol.set(head.handle, { e, head: true })
    enemies.add(e)
    return e
  }
  function spawnPoint() {
    const list = spec.enemies?.spawns
    let best = null, bestS = -1
    for (let k = 0; k < 24; k++) {
      const c = list?.length ? list[Math.floor(rnd() * list.length)] : [(rnd() - 0.5) * (size - 8), (rnd() - 0.5) * (size - 8)]
      const x = c[0], z = c[1], d = Math.hypot(x - pl.pos.x, z - pl.pos.z)
      if (!list?.length && d < 22) continue
      let blocked = false
      world.intersectionsWithShape({ x, y: groundY(x, z) + 0.9, z }, { x: 0, y: 0, z: 0, w: 1 }, new R.Capsule(0.45, 0.32), () => { blocked = true; return false }, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_ENEMY | G_PLAYER))
      if (blocked) continue
      const hidden = !losTo({ x, y: groundY(x, z) + 1.5, z }, eyePos())
      const s = d + (hidden ? 40 : 0) + rnd() * 5
      if (s > bestS) { bestS = s; best = { x, z } }
    }
    return best || { x: -spawn.x, z: -spawn.z }
  }
  const ray = new R.Ray({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: 1 })
  const eyeV = new THREE.Vector3()
  const eyePos = () => eyeV.set(pl.pos.x, pl.pos.y + eyeH(), pl.pos.z)
  // freie Sicht von a nach b (nur Welt blockiert)
  function losTo(a, b) {
    const dx = b.x - a.x, dy = b.y - a.y, dz = b.z - a.z, d = Math.hypot(dx, dy, dz)
    if (d < 1e-3) return true
    ray.origin = { x: a.x, y: a.y, z: a.z }; ray.dir = { x: dx / d, y: dy / d, z: dz / d }
    const h = world.castRay(ray, d, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD))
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
      const de = Math.hypot(c.x - e.pos.x, c.z - e.pos.z), dp = Math.hypot(c.x - pp.x, c.z - pp.z)
      if (de > 16 || dp < 6) continue
      // Deckung zeigt vom Spieler weg (Block liegt zwischen Punkt und Spieler)
      const toP = ((pp.x - c.x) * -c.nx + (pp.z - c.z) * -c.nz) / dp
      if (toP < 0.55) continue
      const y = groundY(c.x, c.z)
      if (losTo({ x: c.x, y: y + 0.95, z: c.z }, { x: pp.x, y: pp.y + 1.2, z: pp.z })) continue
      const s = de + dp * 0.2
      if (s < bd) { bd = s; best = c }
    }
    return best
  }
  function stepEnemy(e, dt, i) {
    const e0 = E()
    if (!e.alive) {
      e.deadT += dt; e.anim.dead = Math.min(1.2, e.anim.dead + dt * 1.6)
      if (e.deadT > 14) { e.mesh.position.y -= dt * 0.25; if (e.deadT > 18) removeEnemy(e) }
      return
    }
    e.t += dt; e.anim.hitT -= dt; e.flashT -= dt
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
    if (e.sees) { e.seeT += dt; e.last = pl.pos.clone() } else e.seeT = 0
    // Zustände
    let goal = null, speed = 0, faceTo = null, wantCrouch = false
    if (e.state === 'patrol') {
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
        if ((e.hp < e.maxHp * 0.75 || rnd() < 0.5) && (e.cover = findCover(e))) { e.cover.used = e; e.state = 'cover'; e.peekT = 1.2 + rnd(); e.decideT = 4 + rnd() * 3 }
        else { e.state = 'combat'; e.strafe = rnd() < 0.5 ? -e.strafe : e.strafe }
      }
      if (e.state === 'cover' && e.cover) {
        const c = e.cover, dc = Math.hypot(c.x - e.pos.x, c.z - e.pos.z)
        if (dc > 0.45) { goal = new THREE.Vector3(c.x, 0, c.z); speed = e0.speed * 1.1 }
        else {
          e.peekT -= dt
          wantCrouch = e.peekT > 0
          if (e.peekT < -1.3 - rnd() * 0.4) e.peekT = 1 + rnd() * 1.5
        }
      } else if (e.last) {
        const lx = e.last.x - e.pos.x, lz = e.last.z - e.pos.z, ld = Math.hypot(lx, lz) || 1
        if (!e.sees && ld > 3) { goal = e.last; speed = e0.speed }
        else {
          const want = ld > 22 ? 1 : ld < 9 ? -1 : 0
          goal = new THREE.Vector3(e.pos.x + (-lz / ld) * e.strafe * 3 + lx / ld * want * 3, 0, e.pos.z + (lx / ld) * e.strafe * 3 + lz / ld * want * 3); speed = e0.speed * 0.6
        }
      }
      // Schießen in Salven
      e.fireCd -= dt
      if (e.sees && pl.alive && !wantCrouch && e.fireCd <= 0 && Math.abs(wrap(Math.atan2(dx, dz) - e.yaw)) < 0.35) {
        enemyShoot(e, dist)
        e.burst++
        if (e.burst >= e0.burst + Math.floor(rnd() * 3)) { e.burst = 0; e.fireCd = 0.7 + rnd() * 0.9 } else e.fireCd = 0.11 + rnd() * 0.05
      }
    }
    if (e.anim.hitT > 0.15) speed *= 0.2 // Treffer: kurz ins Stocken
    // Ducken (Kopf-Kollider wandert mit)
    if (wantCrouch !== e.crouched) { e.crouched = wantCrouch; e.col.setHalfHeight(wantCrouch ? 0.22 : 0.45); e.col.setTranslationWrtParent({ x: 0, y: wantCrouch ? -0.23 : 0, z: 0 }); e.head.setTranslationWrtParent({ x: 0, y: wantCrouch ? 0.33 : 0.81, z: 0 }) }
    e.anim.crouch = lerp(e.anim.crouch, wantCrouch ? 1 : 0, 1 - Math.exp(-dt * 8))
    // Bewegen
    let vx = 0, vz = 0
    if (goal && speed > 0) { const gx = goal.x - e.pos.x, gz = goal.z - e.pos.z, gl = Math.hypot(gx, gz); if (gl > 0.2) { vx = gx / gl * speed; vz = gz / gl * speed } }
    e.vel.x = lerp(e.vel.x, vx, 1 - Math.exp(-dt * 8)); e.vel.z = lerp(e.vel.z, vz, 1 - Math.exp(-dt * 8))
    e.vy = e.grounded ? -0.5 : e.vy - 15 * dt
    ecc.computeColliderMovement(e.col, { x: e.vel.x * dt, y: e.vy * dt, z: e.vel.z * dt }, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_PLAYER | G_ENEMY | G_PROP))
    const mv = ecc.computedMovement(); e.grounded = ecc.computedGrounded()
    const b = e.body.translation()
    e.body.setNextKinematicTranslation({ x: b.x + mv.x, y: b.y + mv.y, z: b.z + mv.z })
    e.pos.set(b.x + mv.x, b.y + mv.y - 0.82, b.z + mv.z)
    const moved = Math.hypot(mv.x, mv.z) / dt
    if (speed > 0.5 && moved < speed * 0.3) { e.stuck += dt; if (e.stuck > 0.7) { e.stuck = 0; e.strafe *= -1; e.decideT = 0; if (e.state === 'patrol') e.pi++ } } else e.stuck = 0
    // Drehen
    if (faceTo) e.wantYaw = Math.atan2(faceTo.x - e.pos.x, faceTo.z - e.pos.z)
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
  function enemyShoot(e, dist) {
    const e0 = E(), from = enemyMuzzle(e).clone()
    const moving = Math.hypot(pl.vel.x, pl.vel.z) > 3
    let chance = e0.accuracy * clamp(1 - (dist - 8) / (e0.sight * 1.3), 0.2, 1) * (moving ? 0.7 : 1) * (pl.crouched ? 0.8 : 1) * (e.seeT < 0.8 ? 0.55 : 1)
    const hitIt = rnd() < chance
    const target = new THREE.Vector3(pl.pos.x, pl.pos.y + (pl.crouched ? 0.8 : 1.25), pl.pos.z)
    if (!hitIt) { const a = rnd() * Math.PI * 2, r = 0.5 + rnd() * 1.1; target.x += Math.cos(a) * r; target.y += Math.sin(a) * r * 0.6 + 0.2; target.z += Math.sin(a) * r }
    const d = target.clone().sub(from), len = d.length(); d.divideScalar(len)
    ray.origin = { x: from.x, y: from.y, z: from.z }; ray.dir = { x: d.x, y: d.y, z: d.z }
    const h = world.castRayAndGetNormal(ray, len + 30, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_PLAYER | G_PROP), undefined, e.body)
    const t = h ? h.timeOfImpact : len + 30, to = from.clone().addScaledVector(d, t)
    fx.tracer(from, to, 0xffa24a)
    e.flashT = 0.05
    const pan = clamp(sideOf(from), -1, 1)
    sfx.shot('gegner', { dist, pan: pan * 0.8 })
    if (h && h.collider.handle === pl.col.handle) hurtPlayer(e0.damage * (0.8 + rnd() * 0.4), e)
    else {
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
    const pts = (head ? 150 : 100) * g.combo
    g.score += pts; hud.pop?.(`+${pts}${g.combo > 1 ? ' ×' + g.combo : ''}`)
    fhud.hitmarker(true, head); sfx.kill(); if (head) fx.hitstop(0.035)
    fhud.feed(`Du <em>✕</em> Soldat${head ? ' · <em>Kopfschuss</em>' : ''}${weapon ? ' · ' + WEAPONS[weapon]?.name : ''}`)
    if (rnd() < (E().drop ?? 0.45)) dropCrate(e.pos)
    // Alle in Hörweite sind alarmiert
    for (const o of enemies) if (o !== e && o.alive && o.pos.distanceTo(e.pos) < 20) alertEnemy(o, pl.pos)
    call('kill', { target: e, pos: { x: e.pos.x, y: e.pos.y, z: e.pos.z }, headshot: !!head, weapon })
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
      setTimeout(() => hud.gameOver?.(g.score, free ? 0 : g.wave), 1400)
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
    m.position.set(p.x + (rnd() - 0.5), groundY(p.x, p.z) + 0.02, p.z + (rnd() - 0.5)); m.rotation.y = rnd() * 6
    m.traverse(o => { o.castShadow = quality !== 'low' }); root.add(m); crates.push({ m, t: 0 })
  }

  // ---------- Waffen ----------
  let curW = null
  const fireDir = new THREE.Vector3(), eyeTmp = new THREE.Vector3()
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
    const eye = eyePos().clone(), muzzle = vmWorld('muzzle', eye)
    if (w.type === 'rocket') fireRocket(w, eye)
    else {
      const sp = spreadNow(w), hits = new Map()
      for (let k = 0; k < (w.pellets || 1); k++) {
        const a = rnd() * Math.PI * 2, r = Math.sqrt(rnd()) * sp
        aimDir(fireDir, Math.cos(a) * r, Math.sin(a) * r)
        ray.origin = { x: eye.x, y: eye.y, z: eye.z }; ray.dir = { x: fireDir.x, y: fireDir.y, z: fireDir.z }
        const h = world.castRayAndGetNormal(ray, w.range, true, undefined, qmask(G_WORLD | G_ENEMY | G_HEAD | G_PROP), undefined, pl.body)
        const t = h ? h.timeOfImpact : w.range, to = eye.clone().addScaledVector(fireDir, t)
        if (k === 0 || k % 3 === 0) fx.tracer(muzzle, to)
        if (!h) continue
        const hit = byCol.get(h.collider.handle)
        if (hit?.e?.alive) {
          const f = w.falloff ? lerp(1, w.falloff[2], clamp((t - w.falloff[0]) / (w.falloff[1] - w.falloff[0]), 0, 1)) : 1
          const cur = hits.get(hit.e) || { dmg: 0, head: false }
          cur.dmg += w.dmg * f * (hit.head ? 2 : 1); cur.head ||= hit.head; hits.set(hit.e, cur)
          fx.spawn(to, { n: hit.head ? 9 : 5, color: 0x5e0b0b, speed: 2.5, size: 0.07, life: 0.45, up: 1.2, glow: false, gravity: 9 })
        } else impact(to, h.normal, surfOf.get(h.collider.handle) || 'stein', true, t)
      }
      for (const [e, r] of hits) { const dead = damageEnemy(e, r.dmg, { head: r.head, dir: fireDir.clone(), src: pl, weapon: w.id }); if (!dead) { fhud.hitmarker(false, r.head); sfx.hit(r.head); e.flashT = 0.08 } }
    }
    // Rückstoß: 35 % bleibt, 65 % federt zurück
    const ads = lerp(1, 0.75, pl.ads) * (pl.crouched ? 0.85 : 1)
    const side = (Math.sin(pl.shots * 0.9) * 0.6 + (rnd() - 0.5)) * w.kick[1] * ads
    pl.pitch = clamp(pl.pitch + w.kick[0] * 0.35 * ads, -1.5, 1.5); pl.punch.y += w.kick[0] * 0.65 * ads
    pl.yaw += side * 0.4; pl.punch.x += side * 0.6
    pl.bloom = Math.min(w.spread * 2, pl.bloom + w.spread * 0.22 * (w.pellets > 1 ? 0 : 1))
    vm.kick += w.type === 'rocket' ? 1.4 : w.pellets > 1 ? 1.2 : w.id === 'scharfschuetze' ? 1.4 : 0.55
    vm.flashT = w.flash > 0.5 ? 0.05 : 0.02; vm.flashScale = w.flash
    if (w.flash > 0.5 && quality !== 'low') fx.flash(muzzle, 0xffb060, 10, 0.05, 7)
    fx.shake(w.type === 'rocket' ? 0.12 : w.pellets > 1 ? 0.08 : 0.02)
    if (w.id !== 'raketenwerfer' && w.id !== 'schrotflinte' && w.id !== 'scharfschuetze') ejectShell()
    if (w.modes[0] === 'pump' || w.modes[0] === 'bolt') { pl.pumpT = w.interval * 0.9; setTimeout(() => { sfx.pump(w.id); if (w.id !== 'raketenwerfer') ejectShell() }, 220) }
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
    fx.spawn(q, { n: 3, color: SURF_DUST[surf] || 0x9a958c, speed: 0.8, size: 0.14, life: 0.6, up: 0.8, glow: false, gravity: -0.4 })
    if (mine) sfx.impact(dist, surf)
  }
  // Hülsen: Instanzen, rein optisch
  const shellMesh = new THREE.InstancedMesh(new THREE.CylinderGeometry(0.0055, 0.0055, 0.026, 6), fmat('brass', style), 24)
  shellMesh.userData.footMat = 'brass'; shellMesh.count = 0; shellMesh.frustumCulled = false; root.add(shellMesh)
  const shells = []
  function ejectShell() {
    const p = vmWorld('eject', eyePos())
    const r = new THREE.Vector3(Math.cos(pl.yaw), 0, -Math.sin(pl.yaw)), f = new THREE.Vector3(-Math.sin(pl.yaw), 0, -Math.cos(pl.yaw))
    const v = r.multiplyScalar(1.6 + rnd()).addScaledVector(f, -0.3 + rnd() * 0.3); v.y = 1.6 + rnd() * 0.8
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
    for (let i = 0; i < shells.length; i++) { q.setFromEuler(shells[i].rot); m.compose(shells[i].p, q, one); shellMesh.setMatrixAt(i, m) }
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
  function explode(p, w) {
    fx.explosion(p.clone(), w.splash); audio.play?.('boom')
    impact(p.clone().add(new THREE.Vector3(0, 0.02, 0)), { x: 0, y: 1, z: 0 }, 'stein', false)
    for (const e of [...enemies]) {
      if (!e.alive) continue
      const c = new THREE.Vector3(e.pos.x, e.pos.y + 1, e.pos.z), d = c.distanceTo(p)
      if (d > w.splash || !losTo(p.clone().add(new THREE.Vector3(0, 0.2, 0)), c)) continue
      damageEnemy(e, w.dmg * (1 - d / w.splash) ** 0.7, { dir: c.clone().sub(p).normalize(), src: pl, weapon: w.id })
    }
    const pc = new THREE.Vector3(pl.pos.x, pl.pos.y + 1, pl.pos.z), dp = pc.distanceTo(p)
    if (dp < w.splash && losTo(p.clone().add(new THREE.Vector3(0, 0.2, 0)), pc)) hurtPlayer(w.dmg * 0.5 * (1 - dp / w.splash), { pos: p })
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
  function weaponStep(dt, I) {
    const w = curW, a = pl.ammo[w.id]
    pl.fireCd -= dt; pl.pumpT -= dt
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
    } else if (I.fire && !pl.trig && ready && a.mag > 0) fire(w)
    if (I.fire && !pl.trig && a.mag <= 0 && pl.reloadT <= 0 && w.type !== 'grenade') { sfx.empty(); if (a.reserve > 0) startReload(w); else hud.toast?.('Keine Munition', 700) }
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
    const e = pl.ads * pl.ads * (3 - 2 * pl.ads)
    const pos = new THREE.Vector3(lerp(hip[0], ads[0], e), lerp(hip[1], ads[1], e), lerp(hip[2], ads[2], e))
    const rot = new THREE.Euler(0, 0, 0)
    // Schwanken nach Blickbewegung (träge)
    const dyaw = wrap(pl.yaw - vm.lastYaw), dpit = pl.pitch - vm.lastPitch; vm.lastYaw = pl.yaw; vm.lastPitch = pl.pitch
    vm.sway.x = lerp(vm.sway.x, clamp(dyaw / Math.max(dt, 1e-3) * 0.02, -0.08, 0.08), 1 - Math.exp(-dt * 10))
    vm.sway.y = lerp(vm.sway.y, clamp(dpit / Math.max(dt, 1e-3) * 0.02, -0.08, 0.08), 1 - Math.exp(-dt * 10))
    const sw = lerp(1, 0.15, e)
    pos.x -= vm.sway.x * 0.25 * sw; pos.y -= vm.sway.y * 0.25 * sw; rot.y += vm.sway.x * 0.6 * sw; rot.x += vm.sway.y * 0.6 * sw
    // Gehen: Waffe pendelt
    const b = pl.bob, k = pl.bobAmt * lerp(1, 0.12, e) * (pl.sprint ? 1.6 : 1)
    pos.x += Math.sin(b) * 0.011 * k; pos.y += -Math.abs(Math.cos(b)) * 0.012 * k + Math.sin(vm.t * 1.6) * 0.0018 * (1 - e)
    rot.z += Math.sin(b) * 0.02 * k
    // Sprint-Haltung
    vm.sprint = lerp(vm.sprint || 0, pl.sprint ? 1 : 0, 1 - Math.exp(-dt * 9))
    pos.x -= vm.sprint * 0.04; pos.y -= vm.sprint * 0.05; rot.y += vm.sprint * 0.75; rot.x -= vm.sprint * 0.25; rot.z += vm.sprint * 0.2
    // Rückstoß
    vm.kick *= Math.exp(-dt * 14)
    pos.z += vm.kick * 0.045 * lerp(1, 0.6, e); rot.x += vm.kick * 0.07 * lerp(1, 0.4, e); pos.y += vm.kick * 0.006
    // Nachladen
    const rl = pl.reloadT > 0 && pl.reloadTotal > 0 ? 1 - pl.reloadT / pl.reloadTotal : 0
    const rs = Math.sin(Math.min(1, rl) * Math.PI)
    if (w.perShell) { rot.z += (pl.reloadT > 0 ? 0.35 : 0) + rs * 0.08; pos.y -= pl.reloadT > 0 ? 0.03 : 0 }
    else if (w.type !== 'grenade') { rot.z += rs * 0.55; rot.x += rs * 0.25; pos.y -= rs * 0.05; pos.x -= rs * 0.03 }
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
    const wh = world.castRay(ray, 1.2, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_ENEMY | G_PROP), undefined, pl.body)
    vm.retract = lerp(vm.retract, wh ? clamp((0.95 - wh.timeOfImpact) / 0.6, 0, 1) : 0, 1 - Math.exp(-dt * 12))
    pos.z += vm.retract * 0.18; pos.y -= vm.retract * 0.06; rot.x += vm.retract * 0.55
    gun.position.copy(pos); gun.rotation.copy(rot)
    // Mündungsfeuer
    vm.flashT -= dt
    const fl = gun.userData.flash
    fl.visible = vm.flashT > 0 && vm.flashScale > 0.3
    if (fl.visible) { fl.rotation.z = rnd() * 6.28; fl.scale.setScalar((0.7 + rnd() * 0.6) * (w.pellets > 1 || w.id === 'scharfschuetze' ? 1.6 : 1)) }
    // Fernrohr: Waffe aus, Overlay an
    vm.scoped = w.scope && w.id !== 'pistole' && pl.ads > 0.9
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
  const keys = new Set(), edges = { slot: null, next: 0, nade: false, mode: false, reload: false, crouchT: false }
  let look = { x: 0, y: 0 }, locked = false, lockWanted = false, crouchToggle = false
  const typing = t => t?.closest?.('input,textarea,select,[contenteditable]')
  const kd = e => {
    if (typing(e.target)) return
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
    try { const r = canvas.requestPointerLock?.(); r?.catch?.(() => { }) } catch { }
    lockWanted = true; suppressFire = true
    if (g.paused && pausedByLock) { g.paused = false; pausedByLock = false }
  }
  let suppressFire = false, pausedByLock = false
  const plc = () => {
    locked = document.pointerLockElement === canvas
    if (!locked && lockWanted && !g.paused && !g.over && !stage.classList.contains('photo') && running()) { g.paused = true; pausedByLock = true }
  }
  const running = () => !document.querySelector('#startOv:not(.hidden)')
  addEventListener('keydown', kd); addEventListener('keyup', ku); document.addEventListener('mousemove', mm)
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
  function step(dt) {
    if (g.paused || !pl) return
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
      pl.ads = clamp(pl.ads + (I.aim && pl.swapT <= 0 && !pl.sprint && (pl.reloadT <= 0 || curW.perShell) ? 1 : -1) * dt / Math.max(0.05, curW.adsTime), 0, 1)
      movePlayer(dt, I)
      weaponStep(dt, I)
      // Erholung
      const p = P()
      if (p.regen > 0 && g.time - pl.lastHurt > p.regenDelay && pl.hp < pl.maxHp) pl.hp = Math.min(pl.maxHp, pl.hp + p.regen * dt)
      for (let i = crates.length - 1; i >= 0; i--) { const c = crates[i]; c.t += dt; if (c.m.position.distanceTo(pl.pos) < 1.3) { give('ammo'); sfx.swap(); audio.play?.('pickup'); hud.toast?.('+ Munition', 700); root.remove(c.m); crates.splice(i, 1); call('pickup', 'ammo') } else if (c.t > 40) { root.remove(c.m); crates.splice(i, 1) } }
    } else {
      pl.deadT += dt; pl.vel.set(0, 0, 0)
      if (!pl.grounded) movePlayer(dt, { mx: 0, my: 0 })
    }
    let i = 0
    for (const e of [...enemies]) stepEnemy(e, dt, i++)
    stepProjs(dt)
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
  const camE = new THREE.Euler(0, 0, 0, 'YXZ')
  let fovNow = 70
  function render(dt) {
    if (!pl) return
    fx.update(dt)
    const p = P()
    // Blick (Maus/Touch) pro Bild – flüssiger als pro Physikschritt
    if (pl.alive && !g.paused) {
      const T = fhud.touch, sens = 0.0022 * (p.sens || 1) * (fovNow / p.fov)
      const lx = look.x + T.look.x * 1.9, ly = look.y + T.look.y * 1.9
      pl.yaw -= lx * sens; pl.pitch = clamp(pl.pitch - ly * sens, -1.5, 1.5)
    }
    look.x = look.y = 0; fhud.touch.look.x = fhud.touch.look.y = 0
    if (g.paused && locked) document.exitPointerLock?.()
    curW = curW || stats()
    // Kamera: Augenhöhe + Wippen + Landen + Rückstoß + Wackeln
    pl.crouch = lerp(pl.crouch, pl.crouched ? 1 : 0, 1 - Math.exp(-dt * 12))
    pl.dip = lerp(pl.dip, 0, 1 - Math.exp(-dt * 7))
    const bobK = pl.bobAmt * lerp(1, 0.25, pl.ads) * (pl.sprint ? 1.4 : 1)
    const shake = fx.shakeOffset()
    const deadK = pl.alive ? 0 : clamp(pl.deadT / 1.2, 0, 1)
    camera.position.set(
      pl.pos.x + Math.cos(pl.yaw) * Math.sin(pl.bob) * 0.025 * bobK + (rnd() - 0.5) * shake * 0.3,
      pl.pos.y + lerp(eyeH(), 0.3, deadK) - pl.dip + Math.abs(Math.cos(pl.bob)) * 0.04 * bobK - 0.02 * bobK + (rnd() - 0.5) * shake * 0.3,
      pl.pos.z - Math.sin(pl.yaw) * Math.sin(pl.bob) * 0.025 * bobK)
    camE.set(pl.pitch + pl.punch.y, pl.yaw + pl.punch.x, Math.sin(pl.bob) * 0.006 * bobK + deadK * 0.7)
    camera.quaternion.setFromEuler(camE)
    const adsFov = lerp(p.fov, Math.min(p.fov, curW.fov), pl.ads * pl.ads)
    fovNow = lerp(fovNow, adsFov + (pl.sprint ? 6 : 0), 1 - Math.exp(-dt * 14))
    camera.fov = fovNow; camera.updateProjectionMatrix(); camera.updateMatrixWorld(true)
    if (ctx.sun) { ctx.sun.position.set(pl.pos.x + ctx.sunOff.x, ctx.sunOff.y, pl.pos.z + ctx.sunOff.z); ctx.sun.target.position.set(pl.pos.x, 0, pl.pos.z) }
    updateViewModel(dt)
    updateShells(dt)
    // Soldaten stellen
    for (const e of enemies) {
      e.mesh.position.copy(e.pos); e.mesh.rotation.y = e.yaw
      const near = e.pos.distanceTo(pl.pos) < 70
      e.mesh.visible = near || !e.alive
      if (near) pose(e.mesh, e.anim)
      const sk = e.mesh.userData.sk, want = e.flashT > 0 && e.alive ? 'soldierHit' : 'soldier'
      if (sk.userData.footMat !== want) { sk.userData.footMat = want; sk.material = fmat(want, style) }
    }
    for (const c of crates) { c.m.rotation.y += dt * 1.2 }
    for (const c of culls) c.obj.visible = c.c.distanceTo(camera.position) < c.d
    // HUD
    const w = curW, a = pl.ammo[w.id]
    const spreadPx = spreadNow(w) / Math.tan(fovNow * Math.PI / 360) * (canvas.clientHeight / 2)
    const mode = w.modes[(pl.modes[w.id] || 0) % w.modes.length]
    let hint = ''
    if (!pl.alive) hint = ''
    else if (pl.reloadT > 0 && w.type !== 'grenade') hint = 'Lädt nach …'
    else if (a.mag === 0 && a.reserve === 0 && w.type !== 'grenade') hint = 'Keine Munition – Waffe wechseln'
    else if (a.mag <= Math.ceil(w.mag * 0.25) && a.reserve > 0 && w.type !== 'grenade') hint = touch ? 'Nachladen: LADEN' : 'R – Nachladen'
    else if (!touch && !locked && running() && !g.paused) hint = 'Klicken – Maus fangen'
    else if (g.paused && pausedByLock) hint = 'Pause – klicken zum Weiterspielen'
    fhud.update({ hp: pl.hp, maxHp: pl.maxHp, mag: a.mag, reserve: a.reserve, low: a.mag <= Math.ceil(w.mag * 0.25), weapon: w.name, mode: MODE_NAMES[mode] || mode,
      attach: w.attach.map(x => ATTACHMENTS[x].name).join(' · '), spreadPx, ads: pl.ads > 0.6, scope: vm.scoped, hint, stamina: pl.stamina,
      slots: pl.weapons.map((id, i) => [i + 1, WEAPONS[id].name.split(/[ü]?tzen|gewehr|werfer/)[0].slice(0, 8), i === pl.cur]) })
    hud.update?.({ hp: pl.hp, maxHp: pl.maxHp, score: g.score, wave: g.wave, info: g.info ?? (free || !waves ? `${g.enemies().length} Gegner` : undefined), combo: g.combo, chips: '', ammo: [], speed: 0, cam: 'ego', enemies: g.enemies().length })
  }

  function applyLook() {
    applyStyle(ctx, style, quality)
    restyle(root, style); restyle(vm.root, style); for (const gun of vm.guns.values()) restyle(gun, style)
    const sh = quality !== 'low'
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
      if (W.sky) { try { ctx.sky = await loadSky(W.sky, { spec }) } catch (e) { reportModelError(e, hud, 'Himmel fehlt – Standard genommen') } }
      if (restore) { style = restore.style || style; quality = restore.quality || quality; g.score = restore.score || 0 }
      buildWorld()
      world.step() // Kollider für Abfragen bekannt machen
      makePlayer(restore?.player)
      world.step()
      curW = stats()
      for (const s of spec.enemies?.place || []) spawnEnemy(s)
      waves = !free && (!!spec.enemies?.waves || !(spec.enemies?.place?.length))
      applyLook()
      if (quality !== 'low') for (let i = 0; i < 4; i++) fx.flash(new THREE.Vector3(0, -50, 0), 0xffb060, 0, 0.001, 1) // Licht-Pool vorab: kein Ruckler beim ersten Schuss
      render(0)
      call('start')
      world.step()
      if (waves) { g.wave = Math.max(0, (restore?.wave || 1) - 1); startWave() }
    },
    setInput(i) { inp = i || {} },
    step, render,
    setStyle(s) { style = s; applyLook() },
    setQuality(q) { quality = q; applyLook() },
    setCamera() { },
    get style() { return style }, get quality() { return quality }, get camera() { return 'ego' }, get cameras() { return cams },
    state() {
      return { style, quality, cam: 'ego', wave: g.wave, score: g.score, player: { p: [pl.pos.x, pl.pos.y, pl.pos.z], yaw: pl.yaw, pitch: pl.pitch, hp: pl.hp, ammo: Object.fromEntries(Object.entries(pl.ammo).map(([k, v]) => [k, { ...v }])), weapon: curId(), grounded: pl.grounded, crouch: pl.crouched, ads: pl.ads, world: W.model?.url || null } }
    },
    // Regler: Waffenwerte werden pro Schuss gelesen; Aufsätze/Magazin hier nachziehen
    retune(key) {
      if (!pl) return
      curW = stats()
      if (/^(weapons|loadout)\./.test(key)) for (const id of pl.weapons) { const w = weaponStats(spec, id), a = pl.ammo[id]; if (a.mag > w.mag) { a.reserve += a.mag - w.mag; a.mag = w.mag } }
    },
    async setGround(v) { const gs = groundSpec(v); groundTex = gs ? { set: await loadTextureSet(gs.texture, { spec, gs }), spec: gs } : null; applyGroundTex(); return !!groundMesh },
    async setSky(v) { ctx.sky = v ? await loadSky(v, { spec }) : null; applyStyle(ctx, style, quality); return true },
    world: () => ({ model: worldModel?.obj.userData.model || null, ground: groundTex?.set.dir || null, sky: !!ctx.sky, size, cover: coverPts.length, groundY: (x, z) => groundY(x, z) }),
    g, player: () => pl,
    // Helfer für Bau-Kit und Tests
    foot: { addCollider, addBox, addObject, removeObject, groundY, R, world, cover: coverPts, surfaceOf },
    weapon: () => curW && { ...curW, ammo: { ...pl.ammo[curW.id] } },
    aimAt(x, y, z) { const e = eyePos(), dx = x - e.x, dy = y - e.y, dz = z - e.z; pl.yaw = Math.atan2(-dx, -dz); pl.pitch = Math.atan2(dy, Math.hypot(dx, dz)); pl.punch.set(0, 0) },
    dispose() {
      removeEventListener('keydown', kd); removeEventListener('keyup', ku); document.removeEventListener('mousemove', mm)
      canvas.removeEventListener('wheel', wheel); canvas.removeEventListener('click', click); document.removeEventListener('pointerlockchange', plc)
      if (locked) document.exitPointerLock?.()
      fhud.dispose(); sfx.dispose()
      fx.clear(); scene.remove(root); camera.remove(vm.root); scene.remove(camera)
      camera.near = oldNear; camera.updateProjectionMatrix()
      for (const r of projs) root.remove(r.mesh)
      world.free()
    },
  }
}
