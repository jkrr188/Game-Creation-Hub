// Welt der Zu-Fuß-Laufzeit: Boden, feste Blöcke, Bau-Kit-Stadt, Kollision für eigene Meshes, Boden- und Sichtabfragen.
import * as THREE from 'three/webgpu'
import { shadowsOn } from '../prefs.js'
import { loadModel, modelSpec, reportModelError, loadTextureSet, groundSpec, collectTriangles } from '../assets.js'
import { CAR } from './data.js'
import { buildBau } from './stadt.js'
import { fmesh, restyle, boxGeo, settleMat, settleTree } from './mats.js'
import { Parts } from './parts.js'
import { Batch, bauMesh, sandsaecke, betonsperre } from '../bau/index.js'
import { G_WORLD, G_GLASS, grp, qmask, surfaceOf, entsorge } from './kontext.js'

export function createWelt(S) {
  const { R, world, spec, root, camera, hud, coverPts, surfOf, carOf, cars, rnd, W, size, half, ctx, ZT, spawn } = S
  const ray = new R.Ray({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: 1 })
  const culls = []        // { obj, d } – weit weg = unsichtbar
  let groundMesh = null, groundTex = null, worldModel = null
  // Fertige Formen für addBox({ form }): je Form ein InstancedMesh je Material, statt ein Mesh je Block. Maß: 2,4 × 1,05 × 0,5 m
  const FORMEN = { betonsperre: (b, n) => betonsperre(b, 2.4, 1.05, n), sandsaecke: (b, n) => sandsaecke(b, 2.4, 1.05, n, 0.5, S.quality() === 'low') }, formen = new Map(), MAXFORM = 48
  function formSetzen(form, m4) {
    const n = [...formen.values()].reduce((s, f) => s + f[0].count, 0), art = form + (form === 'betonsperre' ? n % 2 : 0)
    let f = formen.get(art)
    if (!f) {
      const b = new Batch(); FORMEN[form](b, n % 2 + 3); f = []
      for (const [key, geo] of b.geometries()) { const im = bauMesh(key, geo, { tier: S.quality() === 'kino' ? 'ultra' : S.quality(), count: MAXFORM }); im.count = 0; im.frustumCulled = false; im.userData.ownGeo = true; if (im.castShadow) im.castShadow = shadowsOn(S.quality()); root.add(im); f.push(im) }
      formen.set(art, f)
    }
    if (f[0].count >= MAXFORM) return false
    for (const im of f) { im.setMatrixAt(im.count++, m4); im.instanceMatrix.needsUpdate = true }
    return true
  }
  const statics = new Parts() // feste Blöcke, je Material zu einem Mesh verschmolzen
  const fixed = world.createRigidBody(R.RigidBodyDesc.fixed())
  const down = new R.Ray({ x: 0, y: 0, z: 0 }, { x: 0, y: -1, z: 0 })
  function groundY(x, z, from = 60) {
    down.origin = { x, y: from, z }; down.dir = { x: 0, y: -1, z: 0 }
    const h = world.castRay(down, from + 60, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD))
    return h ? from - h.timeOfImpact : 0
  }
  // Fester Quader (Mitte x,y,z; Größe w,h,d; yaw/pitch in Grad) + Mesh-Teil + Deckungspunkte
  function addBox({ x = 0, y, z = 0, w = 1, h = 1, d = 1, yaw = 0, pitch = 0, mat = 'lib:beton_roh', cover = true, mesh = true, surface, form } = {}) {
    if (y == null) y = h / 2
    const key = mat.startsWith('lib:') || !mat.includes(':') && !fmatKnown(mat) ? (mat.startsWith('lib:') ? mat : 'lib:' + mat) : mat
    const q = new THREE.Quaternion().setFromEuler(new THREE.Euler(pitch * Math.PI / 180, yaw * Math.PI / 180, 0, 'YXZ'))
    const c = world.createCollider(R.ColliderDesc.cuboid(w / 2, h / 2, d / 2).setTranslation(x, y, z).setRotation(q).setFriction(0.8).setCollisionGroups(grp(G_WORLD)), fixed)
    surfOf.set(c.handle, surface || surfaceOf(key))
    let m = null
    if (form && FORMEN[form] && formSetzen(form, new THREE.Matrix4().compose(new THREE.Vector3(x, y - h / 2, z), q, new THREE.Vector3(w / 2.4, h / 1.05, d / 0.5)))) mesh = false
    if (mesh) {
      if (built) { m = fmesh(boxGeo(w, h, d), key, S.style()); m.position.set(x, y, z); m.quaternion.copy(q); m.castShadow = m.receiveShadow = shadowsOn(S.quality()); m.userData.ownGeo = true; root.add(m) }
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
    obj.traverse(m => { if (m.isMesh) { if (m.userData.role) m.material = S.makeMat(m); m.castShadow = m.receiveShadow = shadowsOn(S.quality()) } })
    if (m0(obj)) restyle(obj, S.style())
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
      S.bau = buildBau({ W, tier: S.quality(), R, world, root, group: tag => grp(tag === 'glas' ? G_GLASS : G_WORLD), surfOf, cover: addCov, auge: S.camera, sonne: () => S.ctx?.sun?.castShadow ? S.ctx.sun : null })
      for (const a of S.bau.city?.autos || []) { a.hp = CAR.hp; a.state = a.wrack ? 'wrack' : 'heil'; a.t = a.fxT = 0; a.skip = new Set((a.cols || []).map(c => c.handle)); for (const h of a.skip) carOf.set(h, a); cars.push(a) }
      S.bau.setNacht(W.nacht ?? ZT?.nacht ?? 0); S.bau.setNass(W.nass)
      // Gelände: im Viertel unter dem Asphalt, bei einzelnen Häusern auf Straßenhöhe (0), damit die Stufe vor der Haustür klein bleibt
      const gy0 = W.viertel ? -0.1 : 0
      const c = world.createCollider(R.ColliderDesc.cuboid(4000, 0.5, 4000).setTranslation(0, gy0 - 0.5, 0).setCollisionGroups(grp(G_WORLD)), fixed); surfOf.set(c.handle, W.viertel ? 'stein' : surfaceOf(groundTex?.spec?.texture || (typeof W.ground === 'string' ? W.ground : W.ground?.texture) || 'beton'))
      // Boden ringsum (unter dem Straßen-Asphalt, sichtbar nur außerhalb des Viertels)
      const ground = new THREE.Mesh(new THREE.PlaneGeometry(1600, 1600), new THREE.MeshBasicMaterial())
      ground.rotation.x = -Math.PI / 2; ground.position.y = W.viertel ? -0.07 : 0; ground.userData.role = 'ground'; ground.userData.matOpts = { repeat: 200 }; ground.userData.castShadow = false
      root.add(ground); groundMesh = ground; groundSize = 1600; applyGroundTex()
      const b = S.bau.bounds, m = W.rand ?? 2 // unsichtbarer Rand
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
    for (const list of Object.values(statics.merged())) for (const [geo, key] of list) { const m = fmesh(geo, key, S.style()); m.castShadow = m.receiveShadow = shadowsOn(S.quality()); m.userData.static = true; root.add(m) }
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
    const old = groundMesh.material; groundMesh.material = settleMat(S.makeMat(groundMesh)); old?.dispose?.()
  }
  function underfoot() {
    const pl = S.pl
    down.origin = { x: pl.pos.x, y: pl.pos.y + 0.3, z: pl.pos.z }; down.dir = { x: 0, y: -1, z: 0 }
    const h = world.castRay(down, 1, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD))
    return (h && surfOf.get(h.collider.handle)) || 'stein'
  }
  // freie Sicht von a nach b (nur Welt blockiert; skip = Set von Collider-Handles, die nicht zählen)
  function losTo(a, b, skip) {
    const dx = b.x - a.x, dy = b.y - a.y, dz = b.z - a.z, d = Math.hypot(dx, dy, dz)
    if (d < 1e-3) return true
    const o = ray.origin, r = ray.dir // Strahl wiederverwenden: losTo läuft oft (Sicht der KI, Flankenwege)
    o.x = a.x; o.y = a.y; o.z = a.z; r.x = dx / d; r.y = dy / d; r.z = dz / d
    const h = world.castRay(ray, d, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD), undefined, undefined, skip ? c => !skip.has(c.handle) : undefined)
    return !h || h.timeOfImpact > d - 0.2
  }
  // Ort-Modell und Boden-Textur laden (vor build)
  async function weltLaden() {
    const wm = modelSpec(W.model, { size })
    if (wm) { try { worldModel = { obj: await loadModel(wm.url, { spec, ...wm, ground: true, shadows: true }), spec: wm } } catch (e) { reportModelError(e, hud, 'Ort fehlt – Platz genommen') } }
    const gs = groundSpec(W.ground)
    if (gs) { try { groundTex = { set: await loadTextureSet(gs.texture, { spec, gs }), spec: gs } } catch (e) { reportModelError(e, hud, 'Boden fehlt – Standard genommen') } }
  }
  async function setGround(v) { const gs = groundSpec(v); groundTex = gs ? { set: await loadTextureSet(gs.texture, { spec, gs }), spec: gs } : null; applyGroundTex(); return !!groundMesh }
  const weltInfo = () => ({ model: worldModel?.obj.userData.model || null, ground: groundTex?.set.dir || null, sky: !!ctx.sky, size, cover: coverPts.length, groundY: (x, z) => groundY(x, z) })
  // Weit entfernte Zutaten ausblenden (g.add(obj, { cull: m }))
  function cullen() { for (const c of culls) c.obj.visible = c.c.distanceTo(camera.position) < c.d }
  // GPU-Speicher: Geometrien, die dieser Lauf neu gebaut hat (Stadt/Häuser/Kulisse, Boden, Blöcke).
  // Geteilte Materialien (Bau-Kit/Fuß-Kit-Cache) bleiben.
  function weltDispose() {
    if (S.bau) for (const b of [...S.bau.parts, ...S.bau.kulisse, ...(S.bau.extra || [])]) entsorge(b.group || b)
    entsorge(groundMesh)
    for (const m of root.children) if (m.userData.static || m.userData.ownGeo) entsorge(m)
    groundMesh?.material?.dispose?.()
    S.bau?.dispose()
  }
  return { build: buildWorld, laden: weltLaden, addBox, addCollider, addObject, removeObject, groundY, losTo, underfoot, applyGroundTex, setGround, info: weltInfo, cullen, dispose: weltDispose }
}
