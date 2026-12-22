// Spiel-Laufzeit: liest ein game.js (Spec + Hooks) und macht daraus ein spielbares Spiel.
import * as THREE from 'three/webgpu'
import { PREFS } from './prefs.js'
import { createWorld, createCar, DT, rotate, CAR_DIMS, HANDLING } from './physics.js'
import { buildCar, buildRoofGun, buildBarrel, buildCrate, buildRamp, buildRock, buildTree, buildPickup, BUILD } from './models.js'
import { applyStyle, loeseLichter, styleCam } from './styles.js'
import { createFx } from './fx.js'
import { ergebnis, fehlerListe } from './ergebnis.js'
import { loadModel, modelSpec, reportModelError, loadTextureSet, groundSpec, loadSky, collectTriangles } from './assets.js'

export const defineGame = spec => spec

// Waffen-Tabelle: einmal abgestimmt, in jedem Spiel per ID nutzbar.
export const WEAPONS = {
  'weapon/roof-mg': { type: 'hitscan', cooldown: 0.09, dmg: 7, spread: 0.02, range: 90, sound: 'mg', shake: 0.04 },
  'weapon/rocket-pod': { type: 'rocket', cooldown: 0.9, dmg: 70, splash: 7, speed: 55, ammo: 10, sound: 'rocket', shake: 0.15 },
}
const ENEMY = {
  'vehicle/pickup': { kind: 'pickup', hp: 45, handling: 'truck', color: 'enemy' },
  'vehicle/buggy': { kind: 'buggy', hp: 30, handling: 'drift', color: 'enemy' },
  'vehicle/boss-truck': { kind: 'boss', hp: 420, handling: 'truck', color: 'boss', scale: 1.35 },
}
const AI = {
  rammer: { keepDist: 0, aggression: 1, shoots: false },
  gunner: { keepDist: 16, aggression: 0.7, shoots: true, fireCd: 0.55, dmg: 4 },
  boss: { keepDist: 0, aggression: 1, shoots: true, fireCd: 0.25, dmg: 3 },
}

function seeded(seed) { let s = (seed * 2654435761) % 2147483647 || 1; return () => (s = (s * 16807) % 2147483647) / 2147483647 }
function evalCount(expr, wave) { if (typeof expr === 'number') return expr; const m = String(expr).match(/^(\d+)\s*\+\s*(?:(\d+)\s*\*\s*)?wave$/); return m ? +m[1] + (+(m[2] || 1)) * wave : 3 }

export function runGame({ R, scene, camera, renderer, spec, audio, hud, ui = {} }) {
  const world = createWorld(R)
  const ctx = { scene, renderer, lights: [], light: spec.world?.light }
  const fx = createFx(scene)
  const root = new THREE.Group(); scene.add(root)
  const byCollider = new Map()
  const ents = new Set()
  const rnd = seeded(spec.world?.seed ?? 1)
  let style = spec.style || 'toon', quality = spec.quality || 'high'
  const cams = spec.camera || ['chase']
  let camIndex = 0

  const g = { // API für Hooks
    score: 0, wave: 0, combo: 1, time: 0, over: false, paused: false, ergebnis: null,
    toast: (t, ms = 1400) => hud.toast(t, ms),
    spawn: (id, pos) => spawnPickup(id, pos),
    fx, rnd,
    get player() { return player },
    enemies: () => [...ents].filter(e => e.type === 'enemy' && e.alive),
    damage: (e, n, src) => damage(e, n, src),
    // Eigene Objekte in die Welt: g.add(obj, { x, y, z, yaw (Grad), solid }) – solid = feste Kollision je Mesh
    add: (obj, o) => addObject(obj, o), remove: obj => removeObject(obj),
    build: BUILD, THREE, get scene() { return root },
  }
  const on = spec.on || {}
  const free = spec.rules?.mode === 'free' // ohne Gegner-Wellen; g.info = eigene Zeile oben (z. B. 'Drift 1200')
  // Fehler in Hooks: abgefangen, in errors() gesammelt (höchstens 50), Meldung im Spiel, das Spiel läuft weiter
  const fehler = fehlerListe({ zeit: () => g.time })
  const call = (name, ...a) => { try { on[name]?.(g, ...a) } catch (e) { fehler.melde(name, e); hud.toast('Fehler im Hook ' + name) } }

  // ---------- Welt ----------
  // Standard: eingebaute Arena (Boden, Mauern, Bäume, Requisiten). Mit world.model fährt man auf einem
  // geladenen Modell (Strecke/Ort): fester Trimesh-Körper aus allen Dreiecken, Mauern nur mit walls: true.
  const W = spec.world || {}, size = W.size || 120, half = size / 2
  let worldModel = null          // { obj, spec } – geladenes Strecken-/Orts-Modell
  let groundMesh = null, groundTex = null // eingebauter Boden + heruntergeladene Textur (world.ground)
  let spawnPos = null, bounds = { minX: -half, maxX: half, minZ: -half, maxZ: half, minY: 0, maxY: 0 }
  let floorY = null // Höhe der befahrbaren Hauptfläche auf einem Modell (Dächer/Container zählen nicht)
  const down = new R.Ray({ x: 0, y: 0, z: 0 }, { x: 0, y: -1, z: 0 })
  // Höhe der festen Welt unter (x, z): { y, ny } oder null (nur feste Körper, keine Autos/Fässer)
  function surface(x, z) {
    down.origin = { x, y: bounds.maxY + 50, z }
    const hit = world.castRayAndGetNormal(down, bounds.maxY - bounds.minY + 100, true, R.QueryFilterFlags.EXCLUDE_DYNAMIC)
    return hit ? { y: bounds.maxY + 50 - hit.timeOfImpact, ny: hit.normal.y } : null
  }
  // Befahrbare Hauptfläche finden: Raster abtasten, ebene Treffer nach Höhe (0,5-m-Stufen) sammeln,
  // die Höhe mit den meisten Treffern gewinnt (bei Gleichstand die tiefere). Flache Dächer, Container
  // und Vordächer sind meist kleiner als der Platz selbst und fallen so raus.
  function findFloor() {
    const n = 16, w = bounds.maxX - bounds.minX, l = bounds.maxZ - bounds.minZ, bins = new Map()
    for (let i = 0; i < n; i++) for (let j = 0; j < n; j++) {
      const s = surface(bounds.minX + w * (i + 0.5) / n, bounds.minZ + l * (j + 0.5) / n)
      if (!s || s.ny < 0.9) continue
      const k = Math.round(s.y * 2), b = bins.get(k) || { n: 0, sum: 0 }
      b.n++; b.sum += s.y; bins.set(k, b)
    }
    let best = null
    for (const [k, b] of bins) {
      const c = b.n + (bins.get(k - 1)?.n || 0) * 0.5 + (bins.get(k + 1)?.n || 0) * 0.5 // leichte Schräge zählt mit
      if (!best || c > best.c || (c === best.c && k < best.k)) best = { k, c, y: b.sum / b.n }
    }
    return best ? best.y : null
  }
  // Zufälliger ebener Punkt auf der Welt (für Gegner, Requisiten), optional weit weg von (ax, az).
  // Nur auf Höhe der Hauptfläche (refY, sonst floorY ± tol), damit nichts auf Dächern landet.
  function surfaceSpot(far = 0, ax = 0, az = 0, margin = 0.1, refY = floorY, tol = 2) {
    const w = bounds.maxX - bounds.minX, l = bounds.maxZ - bounds.minZ
    let best = null
    for (let k = 0; k < 40; k++) {
      const x = bounds.minX + w * (margin + rnd() * (1 - 2 * margin)), z = bounds.minZ + l * (margin + rnd() * (1 - 2 * margin)), s = surface(x, z)
      if (!s || s.ny < 0.8) continue
      if (refY != null && Math.abs(s.y - refY) > tol) continue
      const p = { x, y: s.y, z }
      if (Math.hypot(x - ax, z - az) >= far) return p
      best ||= p
    }
    return best
  }
  function groundRepeat() { const gs = groundTex?.spec || {}; return gs.repeat > 0 ? gs.repeat : (size + 40) / (gs.tile > 0 ? gs.tile : 4) }
  function applyGround() {
    if (!groundMesh) return
    const o = groundMesh.userData.matOpts
    if (groundTex) { o.texSet = groundTex.set; o.texRepeat = groundRepeat() } else { delete o.texSet; delete o.texRepeat }
    const old = groundMesh.material; groundMesh.material = makeMat(groundMesh); old?.dispose?.()
  }
  function buildWorld() {
    const body = world.createRigidBody(R.RigidBodyDesc.fixed())
    const M = worldModel && W.model?.collide !== false ? worldModel : null
    if (M) {
      // Strecke/Ort als Untergrund: Kollision aus den Dreiecken (fest)
      root.add(M.obj); M.obj.updateMatrixWorld(true)
      const { vertices, indices } = collectTriangles(M.obj, W.model?.maxTriangles || 300000)
      world.createCollider(R.ColliderDesc.trimesh(vertices, indices).setFriction(1.0), body)
      const box = new THREE.Box3().setFromObject(M.obj)
      bounds = { minX: box.min.x, maxX: box.max.x, minZ: box.min.z, maxZ: box.max.z, minY: box.min.y, maxY: box.max.y }
      world.step() // neue Körper für Strahl-Abfragen bekannt machen (noch nichts Bewegliches da)
      floorY = findFloor()
      const onFloor = s => floorY == null || Math.abs(s.y - floorY) < 2
      const sp = Array.isArray(W.model.spawn) && W.model.spawn.length === 3 && W.model.spawn.every(Number.isFinite) ? W.model.spawn : null
      if (sp) spawnPos = { x: sp[0], y: sp[1], z: sp[2] }
      else {
        // Sicherer Startpunkt: Mitte, sonst in Ringen nach außen, auf ebener Fläche
        const cx = (bounds.minX + bounds.maxX) / 2, cz = (bounds.minZ + bounds.maxZ) / 2, r = Math.max(bounds.maxX - bounds.minX, bounds.maxZ - bounds.minZ) / 2
        for (let ring = 0; ring <= 8 && !spawnPos; ring++) for (let a = 0; a < (ring ? 12 : 1) && !spawnPos; a++) {
          const x = cx + Math.cos(a / 12 * Math.PI * 2) * r * ring / 9, z = cz + Math.sin(a / 12 * Math.PI * 2) * r * ring / 9, s = surface(x, z)
          if (s && s.ny > 0.85 && onFloor(s)) spawnPos = { x, y: s.y + 1.3, z }
        }
        spawnPos ||= { x: cx, y: bounds.maxY + 2, z: cz }
      }
      if (W.model.walls === true) M.walls = true
    } else {
      if (worldModel) { root.add(worldModel.obj) } // nur Deko (collide: false)
      world.createCollider(R.ColliderDesc.cuboid(half + 20, 0.5, half + 20).setTranslation(0, -0.5, 0).setFriction(1.0), body)
      const ground = new THREE.Mesh(new THREE.PlaneGeometry(size + 40, size + 40), new THREE.MeshBasicMaterial())
      ground.rotation.x = -Math.PI / 2; ground.userData.role = 'ground'; ground.userData.matOpts = { repeat: (size + 40) / 8 }; ground.userData.castShadow = false
      root.add(ground); groundMesh = ground
      if (groundTex) { ground.userData.matOpts.texSet = groundTex.set; ground.userData.matOpts.texRepeat = groundRepeat() }
    }
    if (!M || M.walls) {
      // Mauern
      // Auf dem Modell an dessen Rändern (nicht quadratisch, evtl. verschoben), Fuß auf der Hauptfläche
      const wallH = 2.4, y0 = M ? floorY ?? bounds.minY : 0
      const cx = M ? (bounds.minX + bounds.maxX) / 2 : 0, cz = M ? (bounds.minZ + bounds.maxZ) / 2 : 0
      const hx = M ? (bounds.maxX - bounds.minX) / 2 : half, hz = M ? (bounds.maxZ - bounds.minZ) / 2 : half
      for (const [x, z, w, l] of [[cx, cz + hz, hx * 2, 1.5], [cx, cz - hz, hx * 2, 1.5], [cx + hx, cz, 1.5, hz * 2], [cx - hx, cz, 1.5, hz * 2]]) {
        world.createCollider(R.ColliderDesc.cuboid(w / 2, wallH / 2, l / 2).setTranslation(x, y0 + wallH / 2, z).setRestitution(0.3), body)
        const m = new THREE.Mesh(new THREE.BoxGeometry(w, wallH, l), new THREE.MeshBasicMaterial()); m.userData.role = 'wall'; m.position.set(x, y0 + wallH / 2, z); root.add(m)
        // Streifen oben
        const s = new THREE.Mesh(new THREE.BoxGeometry(w + 0.05, 0.25, l + 0.05), new THREE.MeshBasicMaterial()); s.userData.role = 'barrel'; s.position.set(x, y0 + wallH - 0.15, z); root.add(s)
      }
    }
    if (!M) {
      // Deko außerhalb
      for (let i = 0; i < 40; i++) {
        const a = rnd() * Math.PI * 2, d = half + 8 + rnd() * 14
        const t = buildTree(0.8 + rnd() * 0.8); t.position.set(Math.cos(a) * d, 0, Math.sin(a) * d); root.add(t)
      }
    }
    const placed = []
    const freeSpot = (minD = 6) => {
      if (M) { for (let k = 0; k < 10; k++) { const p = surfaceSpot(14, spawnPos.x, spawnPos.z); if (p && placed.every(q => Math.hypot(q.x - p.x, q.z - p.z) > minD)) { placed.push(p); return p } } return null }
      for (let k = 0; k < 40; k++) { const p = { x: (rnd() - 0.5) * (size - 16), z: (rnd() - 0.5) * (size - 16) }; if (Math.hypot(p.x, p.z) > 14 && placed.every(q => Math.hypot(q.x - p.x, q.z - p.z) > minD)) { placed.push(p); return p } } return { x: 0, z: 30 }
    }
    // Requisiten: [id, anzahl] = zufällig verteilt, { id, pos: [x, z], yaw } = feste Stelle (yaw in Grad)
    const placeProp = (id, p, yaw, i) => {
      const y = p.y ?? 0
      if (id === 'prop/ramp') {
        const m = buildRamp(6, 8, 1.8); m.position.set(p.x, y, p.z); m.rotation.y = yaw; root.add(m)
        const rb = world.createRigidBody(R.RigidBodyDesc.fixed().setTranslation(p.x, y, p.z).setRotation({ x: 0, y: Math.sin(yaw / 2), z: 0, w: Math.cos(yaw / 2) }))
        const geo = m.children[0].geometry.clone(); const pos = geo.attributes.position.array
        world.createCollider(R.ColliderDesc.convexHull(new Float32Array(pos)), rb)
      } else if (id === 'nature/rock') {
        const s = 1.5 + rnd() * 2, m = buildRock(i + 1, s); m.position.set(p.x, y, p.z); root.add(m)
        const rb = world.createRigidBody(R.RigidBodyDesc.fixed().setTranslation(p.x, y, p.z))
        world.createCollider(R.ColliderDesc.convexHull(new Float32Array(m.children[0].geometry.attributes.position.array)), rb)
      } else if (id === 'prop/barrel-explosive' || id === 'prop/crate') {
        const isB = id !== 'prop/crate', m = isB ? buildBarrel() : buildCrate()
        const rb = world.createRigidBody(R.RigidBodyDesc.dynamic().setTranslation(p.x, y + (isB ? 0.56 : 0.61), p.z).setRotation({ x: 0, y: Math.sin(yaw / 2), z: 0, w: Math.cos(yaw / 2) }).setLinearDamping(0.4).setAngularDamping(0.5))
        const c = world.createCollider(isB ? R.ColliderDesc.cylinder(0.55, 0.45).setMass(60) : R.ColliderDesc.cuboid(0.6, 0.6, 0.6).setMass(80), rb)
        root.add(m)
        const e = { type: isB ? 'barrel' : 'crate', hp: isB ? 14 : 9999, body: rb, mesh: m, alive: true }
        byCollider.set(c.handle, e); ents.add(e)
      }
    }
    // Feste Stellen zuerst (zufällige halten Abstand davon)
    for (const [k, entry] of (W.props || []).entries()) {
      if (Array.isArray(entry) || !Array.isArray(entry?.pos)) continue
      const [x, z] = entry.pos, s = M ? surface(x, z) : null
      placed.push({ x, z }); placeProp(entry.id, { x, z, y: s ? s.y : 0 }, (entry.yaw || 0) * Math.PI / 180, k)
    }
    for (const entry of W.props || []) {
      if (!Array.isArray(entry)) continue
      const [id, n] = entry
      for (let i = 0; i < n; i++) {
        const p = freeSpot(id === 'prop/ramp' ? 14 : 4)
        if (p) placeProp(id, p, id === 'prop/ramp' ? rnd() * Math.PI * 2 : 0, i) // auf dem Modell evtl. kein Platz
      }
    }
    return !!M
  }
  const onModel = () => !!(worldModel && spawnPos)

  // ---------- Eigene Objekte (g.add) ----------
  // Platziert obj (Group/Mesh, z. B. aus g.build.*), gibt Meshes mit userData.role das Stil-Material.
  // Ohne y: auf den Boden (auf einer Modell-Strecke: Oberfläche darunter). solid: feste Hülle je Mesh.
  function addObject(obj, o = {}) {
    if (!obj?.isObject3D) throw new Error('g.add braucht ein 3D-Objekt (z. B. g.build.gate())')
    if (o.x != null || o.z != null) {
      const x = o.x ?? 0, z = o.z ?? 0
      obj.position.set(x, o.y ?? (onModel() ? surface(x, z)?.y ?? 0 : 0), z)
    }
    if (o.yaw != null) obj.rotation.y = o.yaw * Math.PI / 180
    root.add(obj); applyMaterialsTo(obj)
    if (o.solid) {
      obj.updateMatrixWorld(true)
      const rb = world.createRigidBody(R.RigidBodyDesc.fixed()), v = new THREE.Vector3()
      obj.traverse(m => {
        const pa = m.isMesh && m.geometry?.attributes.position; if (!pa) return
        const pts = new Float32Array(pa.count * 3)
        for (let i = 0; i < pa.count; i++) { v.fromBufferAttribute(pa, i).applyMatrix4(m.matrixWorld); pts.set([v.x, v.y, v.z], i * 3) }
        const d = R.ColliderDesc.convexHull(pts); if (d) world.createCollider(d.setFriction(0.8), rb)
      })
      obj.userData.body = rb
    }
    return obj
  }
  function removeObject(obj) {
    if (!obj) return
    if (obj.userData.body) { world.removeRigidBody(obj.userData.body); delete obj.userData.body }
    obj.parent?.remove(obj)
  }

  // ---------- Spieler ----------
  const P = spec.player || {}
  // Waffenwerte pro Spiel: spec.weaponStats[id] überschreibt die Tabelle (nur für den Spieler).
  const weapon = id => WEAPONS[id] && { ...WEAPONS[id], ...spec.weaponStats?.[id] }
  // Eigenes Fahrverhalten für den Spieler: Preset + spec.player.car. Gegner-Presets bleiben unberührt.
  // Preset und Magazin gelten ab Neustart: beim Bauen merken, damit Live-Regler sie nicht halb übernehmen.
  let handlingBase = HANDLING.arcade, ammoMax = {}
  const playerHandling = () => ({ ...handlingBase, ...P.car })
  let player, playerModel = null
  function makePlayer(state) {
    handlingBase = HANDLING[P.handling] || HANDLING.arcade
    ammoMax = Object.fromEntries((P.weapons || []).map(w => [w, weapon(w)?.ammo]))
    const car = createCar(R, world, { pos: spawnPos ? { ...spawnPos } : { x: 0, y: 1.3, z: -half + 18 }, yaw: THREE.MathUtils.degToRad(W.model?.spawnYaw || 0) * (spawnPos ? 1 : 0), handling: playerHandling() })
    const mesh = buildCar('muscle', 'player'); root.add(mesh)
    const gun = buildRoofGun(); mesh.getObjectByName('roof_mount').add(gun)
    // Eigenes Auto-Modell (spec.player.model): eingebaute Karosserie ausblenden, Waffe bleibt auf dem Dach
    if (playerModel) {
      for (const c of mesh.children) if (c.name !== 'roof_mount' && !(playerModel.keep?.wheels && c.name.startsWith('wheel_'))) c.visible = false
      mesh.add(playerModel.obj); mesh.userData.custom = playerModel.obj
    }
    player = { type: 'player', car, body: car.body, mesh, gun, hp: 100, maxHp: 100, alive: true, ammo: { ...Object.fromEntries((P.weapons || []).map(w => [w, weapon(w)?.ammo ?? Infinity])) }, cd: {}, hurtT: 0, upsideT: 0 }
    byCollider.set(car.collider.handle, player); ents.add(player)
    // Gespeicherte Lage nur übernehmen, wenn sie in diese Welt passt (z. B. nicht nach dem Einbau einer
    // neuen Strecke: alte Arena-Position läge im Gebäude oder neben dem Modell)
    if (state && onModel()) {
      const s = (state.world === undefined || state.world === (W.model?.url || null)) && surface(state.p[0], state.p[2]), dy = s ? state.p[1] - s.y : -1
      if (!(dy >= 0 && dy < 2.5)) state = { ...state, p: null }
    }
    if (state?.p) {
      car.body.setTranslation({ x: state.p[0], y: state.p[1], z: state.p[2] }, true)
      car.body.setRotation({ x: state.q[0], y: state.q[1], z: state.q[2], w: state.q[3] }, true)
      car.body.setLinvel({ x: state.v[0], y: state.v[1], z: state.v[2] }, true)
    }
    if (state) { player.hp = state.hp ?? 100; Object.assign(player.ammo, state.ammo || {}) }
  }

  // ---------- Gegner ----------
  function spawnEnemy(def) {
    const kind = ENEMY[def.prefab] || ENEMY['vehicle/pickup']
    const pp = player.body.translation()
    let pos
    if (onModel()) { const p = surfaceSpot(30, pp.x, pp.z, 0.1, spawnPos.y - 1.3, 3) || spawnPos; pos = { x: p.x, y: (p === spawnPos ? p.y : p.y + 1.4) + 0.2, z: p.z } }
    else {
      const a = rnd() * Math.PI * 2, r = half - 10
      pos = { x: Math.cos(a) * r, y: 1.4, z: Math.sin(a) * r }
      if (Math.hypot(pos.x - pp.x, pos.z - pp.z) < 30) pos = { x: -pos.x, y: 1.4, z: -pos.z }
    }
    const s = kind.scale || 1
    const dims = { ...CAR_DIMS, w: CAR_DIMS.w * s, l: CAR_DIMS.l * s, h: CAR_DIMS.h * s, wheelX: CAR_DIMS.wheelX * s, wheelZ: CAR_DIMS.wheelZ * s, wheelR: CAR_DIMS.wheelR * s }
    const yaw = Math.atan2(pp.x - pos.x, pp.z - pos.z)
    const car = createCar(R, world, { pos, yaw, handling: kind.handling, dims })
    const mesh = buildCar(kind.kind, kind.color, dims); root.add(mesh)
    if (AI[def.ai]?.shoots) { const gun = buildRoofGun(); mesh.getObjectByName('roof_mount').add(gun); if (s !== 1) gun.scale.setScalar(s) }
    const hp = kind.hp + g.wave * 4
    const e = { type: 'enemy', prefab: def.prefab, ai: AI[def.ai] || AI.rammer, car, body: car.body, mesh, hp, maxHp: hp, alive: true, cd: 0, stuckT: 0, revT: 0, upsideT: 0, boss: def.prefab === 'vehicle/boss-truck', tags: new Set(def.prefab === 'vehicle/boss-truck' ? ['boss'] : []) }
    byCollider.set(car.collider.handle, e); ents.add(e)
    applyMaterialsTo(mesh)
    return e
  }
  function startWave() {
    g.wave++
    for (const def of spec.enemies || []) { const n = evalCount(def.count ?? 3, g.wave - 1); for (let i = 0; i < n; i++) spawnEnemy(def) }
    if (spec.boss && g.wave % (spec.boss.every || 5) === 0) spawnEnemy({ prefab: spec.boss.prefab || 'vehicle/boss-truck', ai: 'boss' })
    audio.play('wave'); hud.toast(spec.text?.wave?.(g.wave) || `Welle ${g.wave}`, 1600)
    call('waveStart', g.wave)
  }

  // ---------- Schaden ----------
  function damage(e, n, src) {
    if (!e?.alive || n <= 0) return
    e.hp -= n
    if (e.type === 'player') { e.hurtT = 0.25; hud.hurt(); audio.play('hurt'); fx.shake(Math.min(0.5, n / 40)); call('playerHit', n, src) }
    else if (e.type === 'enemy') { audio.play('hit'); e.flashT = 0.08 }
    if (e.hp <= 0) kill(e, src)
  }
  function kill(e, src) {
    e.alive = false
    const p = e.body.translation()
    if (e.type === 'barrel') { explode(p, 7, 55, e); removeEnt(e); return }
    if (e.type === 'enemy') {
      explode(p, e.boss ? 9 : 5, e.boss ? 40 : 18, e)
      g.combo = g.comboT > 0 ? Math.min(8, g.combo + 1) : 1; g.comboT = 3
      const base = e.boss ? 1000 : 100
      g.score += base * g.combo
      hud.pop(`+${base * g.combo}${g.combo > 1 ? ' ×' + g.combo : ''}`)
      if (e.boss) fx.slowmo(1.2); else fx.hitstop(0.05)
      // Wrack bleibt kurz liegen
      e.wreck = 4; e.car.setInput({ throttle: 0, steer: 0, brake: 1 })
      e.mesh.traverse(o => { if (o.isMesh && ['enemy', 'boss'].includes(o.userData.role)) { o.userData.role = 'wheel'; o.material = o.material.clone(); o.material.color?.set(0x222222) } })
      call('kill', { target: e, pos: { ...p } })
    }
    if (e.type === 'player') {
      explode(p, 6, 0, e); g.over = true; fx.slowmo(2)
      call('gameOver', g.score)
      g.ergebnis = ergebnis(false, 'wrack', [{ name: 'Punkte', wert: g.score }, { name: 'Welle', wert: free ? null : g.wave }])
      // Titel und Text wie bisher (Hub: „Wrack!“, Punkte, ohne Wellen kein „bis Welle“)
      setTimeout(() => hud.gameOver(g.score, free ? 0 : g.wave, { ergebnis: g.ergebnis }), 900)
    }
  }
  function removeEnt(e) {
    ents.delete(e); byCollider.delete(e.car?.collider.handle ?? -1)
    for (const [k, v] of byCollider) if (v === e) byCollider.delete(k)
    if (e.car) e.car.remove(); else world.removeRigidBody(e.body)
    root.remove(e.mesh)
  }
  function explode(p, r, dmg, srcEnt) {
    fx.explosion(new THREE.Vector3(p.x, p.y + 0.5, p.z), r); audio.play('boom')
    for (const e of [...ents]) {
      if (!ents.has(e) || e === srcEnt) continue // Kettenreaktion kann Einträge schon entfernt haben
      const q = e.body.translation(), d = Math.hypot(q.x - p.x, q.y - p.y, q.z - p.z)
      if (d > r) continue
      const f = 1 - d / r, m = e.body.mass()
      e.body.applyImpulse({ x: (q.x - p.x) / (d + 0.1) * f * m * 8, y: f * m * 7, z: (q.z - p.z) / (d + 0.1) * f * m * 8 }, true)
      e.body.applyTorqueImpulse({ x: (rnd() - 0.5) * m * f * 2, y: 0, z: (rnd() - 0.5) * m * f * 2 }, true)
      if (dmg) damage(e, dmg * f, srcEnt)
    }
  }

  // ---------- Waffen ----------
  const ray = new R.Ray({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: 1 })
  const rockets = []
  const tmpV = new THREE.Vector3()
  function aimDir(shooter, from, maxAngle = 0.22) {
    const f = shooter.car.forward()
    let best = null, bestA = maxAngle
    const targets = shooter.type === 'player' ? g.enemies() : [player]
    for (const t of targets) {
      if (!t.alive) continue
      const q = t.body.translation(), dx = q.x - from.x, dz = q.z - from.z, d = Math.hypot(dx, dz)
      if (d > 85) continue
      const a = Math.acos(Math.max(-1, Math.min(1, (dx * f.x + dz * f.z) / (d * Math.hypot(f.x, f.z) || 1))))
      if (a < bestA) { bestA = a; best = { x: dx, y: q.y + 0.4 - from.y, z: dz } }
    }
    const v = best || { x: f.x, y: f.y - 0.02, z: f.z }
    const l = Math.hypot(v.x, v.y, v.z); return { x: v.x / l, y: v.y / l, z: v.z / l }
  }
  function muzzle(e) {
    const m = e.mesh.getObjectByName('muzzle')
    if (m) { m.getWorldPosition(tmpV); return { x: tmpV.x, y: tmpV.y, z: tmpV.z } }
    const p = e.body.translation(), f = e.car.forward(); return { x: p.x + f.x * 2.6, y: p.y + 1, z: p.z + f.z * 2.6 }
  }
  function fireHitscan(e, w, dmg = w.dmg) {
    const from = muzzle(e), d = aimDir(e, from)
    const sp = w.spread
    d.x += (rnd() - 0.5) * sp; d.y += (rnd() - 0.5) * sp * 0.5; d.z += (rnd() - 0.5) * sp
    ray.origin = from; ray.dir = d
    const hit = world.castRay(ray, w.range, true, undefined, undefined, undefined, e.body)
    const t = hit ? hit.timeOfImpact : w.range
    const to = new THREE.Vector3(from.x + d.x * t, from.y + d.y * t, from.z + d.z * t)
    fx.tracer(new THREE.Vector3(from.x, from.y, from.z), to, e.type === 'player' ? null : 0xff5533)
    fx.spawn(to, { n: 3, color: 0xffe08a, speed: 4, size: 0.12, life: 0.25, up: 2 })
    if (e.type === 'player') { fx.flash(new THREE.Vector3(from.x, from.y, from.z), 0xffd27a, 25, 0.05, 6); fx.shake(w.shake) }
    audio.play(w.sound)
    if (hit) {
      const target = byCollider.get(hit.collider.handle)
      if (target && target.alive && target !== e && !(e.type === 'enemy' && target.type === 'enemy')) {
        target.body.applyImpulseAtPoint({ x: d.x * 40, y: 0, z: d.z * 40 }, to, true)
        damage(target, dmg, e) // kann das Ziel entfernen: danach den Körper nicht mehr anfassen
      }
    }
  }
  function fireRocket(e, w) {
    const from = muzzle(e), d = aimDir(e, from, 0.3)
    const m = new THREE.Mesh(new THREE.CylinderGeometry(0.09, 0.12, 0.7, 6), new THREE.MeshBasicMaterial({ color: new THREE.Color(0xff6b35).multiplyScalar(2) }))
    m.rotation.x = Math.PI / 2; const holder = new THREE.Group(); holder.add(m); scene.add(holder)
    holder.position.set(from.x, from.y, from.z); holder.lookAt(from.x + d.x, from.y + d.y, from.z + d.z)
    rockets.push({ owner: e, w, pos: new THREE.Vector3(from.x, from.y, from.z), dir: new THREE.Vector3(d.x, d.y, d.z), t: 0, mesh: holder })
    audio.play(w.sound); fx.shake(w.shake)
  }
  function stepRockets(dt) {
    for (let i = rockets.length - 1; i >= 0; i--) {
      const r = rockets[i]; r.t += dt
      const stepLen = r.w.speed * dt
      ray.origin = { x: r.pos.x, y: r.pos.y, z: r.pos.z }; ray.dir = { x: r.dir.x, y: r.dir.y, z: r.dir.z }
      const hit = world.castRay(ray, stepLen, true, undefined, undefined, undefined, r.owner.body)
      if (hit || r.t > 3 || r.pos.y < (onModel() ? bounds.minY - 5 : 0)) {
        const t = hit ? hit.timeOfImpact : 0
        const p = { x: r.pos.x + r.dir.x * t, y: r.pos.y + r.dir.y * t, z: r.pos.z + r.dir.z * t }
        const target = hit && byCollider.get(hit.collider.handle)
        if (target?.alive) damage(target, r.w.dmg * 0.5, r.owner)
        explode(p, r.w.splash, r.w.dmg * 0.6, r.owner)
        scene.remove(r.mesh); rockets.splice(i, 1); continue
      }
      r.pos.addScaledVector(r.dir, stepLen); r.mesh.position.copy(r.pos)
      if ((r.t * 60 | 0) % 2 === 0) fx.spawn(r.pos, { n: 1, color: 0xaaaaaa, speed: 0.5, size: 0.3, life: 0.5, up: 0.5, glow: false, gravity: -1 })
    }
  }

  // ---------- Pickups ----------
  const pickups = []
  function spawnPickup(id, pos) {
    const kind = id === 'pickup/health' ? 'health' : 'ammo'
    const y0 = (onModel() ? surface(pos.x, pos.z)?.y ?? pos.y ?? 0 : 0) + 1
    const m = buildPickup(kind); m.position.set(pos.x, y0, pos.z); root.add(m); applyMaterialsTo(m)
    pickups.push({ kind, m, t: 0, y0 })
  }

  // ---------- KI ----------
  function stepAI(e, dt) {
    if (!e.alive) { e.wreck -= dt; if (e.wreck <= 0) { e.mesh.visible = false; removeEnt(e) } return }
    const p = e.body.translation(), pp = player.body.translation(), f = e.car.forward()
    let tx = pp.x, tz = pp.z
    const dx = pp.x - p.x, dz = pp.z - p.z, dist = Math.hypot(dx, dz)
    if (e.ai.keepDist && dist < e.ai.keepDist) { // kreisen statt rammen
      const side = (e.body.handle % 2 ? 1 : -1)
      tx = pp.x - dz / dist * e.ai.keepDist * side; tz = pp.z + dx / dist * e.ai.keepDist * side
    }
    // Vorhalten: auf zukünftige Position zielen
    const pv = player.body.linvel(); tx += pv.x * Math.min(1, dist / 30); tz += pv.z * Math.min(1, dist / 30)
    const ax = tx - p.x, az = tz - p.z
    const ang = Math.atan2(f.x * az - f.z * ax, f.x * ax + f.z * az)
    let steer = Math.max(-1, Math.min(1, ang * 2.2)), throttle = e.ai.aggression
    if (Math.abs(ang) > 2.2 && dist < 12) { throttle = -0.8; steer = -steer }
    const sp = e.car.speed()
    if (Math.abs(sp) < 1 && !g.over) e.stuckT += dt; else e.stuckT = 0
    if (e.stuckT > 1.5) { e.revT = 1.1; e.stuckT = 0 }
    if (e.revT > 0) { e.revT -= dt; throttle = -1; steer = -steer }
    if (g.over) { throttle = 0.3; steer = 0.6 }
    e.car.setInput({ throttle, steer, brake: 0 })
    if (e.car.up().y < 0.3) { e.upsideT += dt; if (e.upsideT > 1.6) { e.car.flip(); e.upsideT = 0 } } else e.upsideT = 0
    if (e.ai.shoots && !g.over) {
      e.cd -= dt
      if (e.cd <= 0 && dist < 50 && Math.abs(ang) < 0.35) { e.cd = e.ai.fireCd; fireHitscan(e, WEAPONS['weapon/roof-mg'], e.ai.dmg) }
    }
    if (p.y < bounds.minY - 10) { e.car.flip(); const q = onModel() ? surfaceSpot(0, 0, 0) || spawnPos : { x: 0, y: 0, z: 0 }; e.body.setTranslation({ x: q.x, y: q.y + 3, z: q.z }, true) }
  }

  // ---------- Kameras ----------
  const camPos = new THREE.Vector3(0, 8, -half), camLook = new THREE.Vector3()
  let previousDistance
  function updateCamera(dt, snap = false) {
    const p = player.body.translation(), f = player.car.forward(), v = player.body.linvel()
    const fl = Math.hypot(f.x, f.z) || 1, fx_ = f.x / fl, fz = f.z / fl
    const mode = cams[camIndex % cams.length]
    const want = new THREE.Vector3(), look = new THREE.Vector3()
    if (mode === 'topdown') { want.set(p.x + v.x * 0.3, 42, p.z + v.z * 0.3 - 14); look.set(p.x + v.x * 0.3, 0, p.z + v.z * 0.3); camera.fov = 50 }
    else if (mode === 'ego') { const u = player.car.up(); want.set(p.x + fx_ * 0.3 + u.x * 0.95, p.y + u.y * 0.95, p.z + fz * 0.3 + u.z * 0.95); look.set(p.x + fx_ * 20, p.y + 0.6, p.z + fz * 20); camera.fov = 78 }
    else { const spd = Math.hypot(v.x, v.z); const cd = PREFS.camDist || 1; want.set(p.x - fx_ * (8 + spd * 0.08) * cd, p.y + 3.6 * cd * styleCam().h, p.z - fz * (8 + spd * 0.08) * cd); look.set(p.x + fx_ * 4, p.y + 1, p.z + fz * 4); camera.fov = 62 + Math.min(14, spd * 0.4) }
    // Regleränderungen direkt zeigen, normale Fahrbewegung weiter dämpfen.
    if (mode === 'chase' && previousDistance !== PREFS.camDist) snap = true
    previousDistance = PREFS.camDist
    const k = snap || mode === 'ego' ? 1 : 1 - Math.exp(-dt * 6)
    camPos.lerp(want, k); camLook.lerp(look, snap || mode === 'ego' ? 1 : 1 - Math.exp(-dt * 10))
    const s = fx.shakeOffset()
    camera.position.set(camPos.x + (Math.random() - 0.5) * s, camPos.y + (Math.random() - 0.5) * s, camPos.z + (Math.random() - 0.5) * s)
    camera.lookAt(camLook); camera.updateProjectionMatrix()
    player.mesh.visible = mode !== 'ego' || true
    if (ctx.sun) { ctx.sun.position.set(p.x + ctx.sunOff.x, ctx.sunOff.y, p.z + ctx.sunOff.z); ctx.sun.target.position.set(p.x, 0, p.z) }
  }

  // ---------- Hauptschritt ----------
  let inp = {}
  const prevPairs = new Map()
  function step(dt) {
    if (g.paused) return
    g.time += dt
    if (on.tick) call('tick', dt) // eigene Regeln je Schritt (1/60 s)
    if (g.comboT > 0) g.comboT -= dt; else g.combo = 1
    // Spieler-Eingabe
    if (player.alive) {
      player.car.setInput({ throttle: inp.throttle || 0, steer: inp.steer || 0, brake: inp.brake || 0, boost: inp.boost || 0 })
      for (const [i, wid] of (P.weapons || []).entries()) {
        const w = weapon(wid); if (!w) continue
        player.cd[wid] = (player.cd[wid] || 0) - dt
        const pressed = i === 0 ? inp.fire : inp.alt
        if (pressed && player.cd[wid] <= 0 && player.ammo[wid] > 0) {
          player.cd[wid] = w.cooldown
          if (w.type === 'hitscan') fireHitscan(player, w)
          else { fireRocket(player, w); player.ammo[wid]-- }
        }
      }
      if (inp.flip) player.car.flip()
      if (player.car.up().y < 0.25 && Math.abs(player.car.speed()) < 3) { player.upsideT += dt; if (player.upsideT > 1.2) { player.car.flip(); player.upsideT = 0; hud.toast('Aufgerichtet!', 700) } } else player.upsideT = 0
      if (player.body.translation().y < bounds.minY - 10) {
        if (onModel()) { player.car.flip(); player.body.setTranslation({ ...spawnPos }, true); hud.toast('Zurück zum Start', 900) } else player.car.flip()
      }
    } else player.car.setInput({ throttle: 0, steer: 0, brake: 1 })
    for (const e of ents) if (e.type === 'enemy') stepAI(e, dt)
    for (const e of ents) if (e.car) e.car.update(dt)
    world.step()
    stepRockets(dt)
    // Rammen: Schaden nach Aufprall-Geschwindigkeit
    const pp = player.body.translation(), pv = player.body.linvel()
    for (const e of ents) {
      if (e.type !== 'enemy' || !e.alive) continue
      const q = e.body.translation(), d = Math.hypot(q.x - pp.x, q.y - pp.y, q.z - pp.z)
      const key = e
      if (d < 3.9 * (e.boss ? 1.3 : 1)) {
        if (!prevPairs.get(key)) {
          const ev = e.body.linvel(), rel = Math.hypot(pv.x - ev.x, pv.z - ev.z)
          if (rel > 4) {
            // Wer schneller in den anderen fährt, macht mehr Schaden
            const nx = (q.x - pp.x) / d, nz = (q.z - pp.z) / d
            const pIn = Math.max(0, pv.x * nx + pv.z * nz), eIn = Math.max(0, -(ev.x * nx + ev.z * nz))
            damage(e, (pIn * 2.2 + rel * 0.4) * (spec.rules?.ramDamage ?? 1), player)
            damage(player, (eIn * 1.2 + rel * 0.2) * (e.boss ? 2 : 1), e)
            audio.play('crash'); fx.spawn(new THREE.Vector3((pp.x + q.x) / 2, 1, (pp.z + q.z) / 2), { n: 10, color: 0xffd166, speed: 6, size: 0.15, life: 0.4 })
            call('ram', e, rel)
          }
          prevPairs.set(key, true)
        }
      } else prevPairs.delete(key)
    }
    // Pickups
    for (let i = pickups.length - 1; i >= 0; i--) {
      const k = pickups[i]; k.t += dt
      if (player.alive && Math.hypot(k.m.position.x - pp.x, k.m.position.z - pp.z) < 2.6 && Math.abs(pp.y - k.y0 + 1) < 3) {
        if (k.kind === 'health') { player.hp = Math.min(player.maxHp, player.hp + 35); hud.toast('+35 Leben', 800) }
        else { for (const w of P.weapons || []) { const max = ammoMax[w]; if (max) player.ammo[w] = Math.min(max * 2, player.ammo[w] + 5) }; hud.toast('+5 Raketen', 800) }
        audio.play('pickup'); root.remove(k.m); pickups.splice(i, 1); call('pickup', k.kind)
      } else if (k.t > 20) { root.remove(k.m); pickups.splice(i, 1) }
    }
    // Welle geschafft? (rules.mode: 'free' = ohne Wellen, z. B. Drift-Platz oder Rennstrecke)
    if (!free && !g.over && g.enemies().length === 0 && g.wave > 0) {
      g.waveDelay = (g.waveDelay ?? 2.2) - dt
      if (g.waveDelay <= 0) { call('waveCleared', g.wave); g.waveDelay = undefined; startWave() }
    }
    for (const e of ents) if (e.flashT > 0) e.flashT -= dt
    if (player.hurtT > 0) player.hurtT -= dt
  }

  const q3 = new THREE.Quaternion()
  function render(dt) {
    if (!player) return // noch nicht initialisiert
    fx.update(dt)
    for (const e of ents) {
      const p = e.body.translation(), r = e.body.rotation()
      e.mesh.position.set(p.x, p.y, p.z); e.mesh.quaternion.set(r.x, r.y, r.z, r.w)
      if (e.car) {
        const ws = e.mesh.userData.wheels, vc = e.car.controller
        for (let i = 0; i < 4; i++) {
          const cp = vc.wheelChassisConnectionPointCs(i), sl = vc.wheelSuspensionLength(i) ?? 0.3
          ws[i].position.set(cp.x, cp.y - sl + 0.05, cp.z)
          ws[i].rotation.set(vc.wheelRotation(i) ?? 0, vc.wheelSteering(i) ?? 0, 0, 'YXZ')
        }
      }
    }
    for (const k of pickups) { k.m.rotation.y += dt * 2; k.m.position.y = k.y0 + Math.sin(k.t * 3) * 0.2 }
    updateCamera(dt)
    audio.engine(player.car.speed(), inp.throttle || 0)
    hud.update({ hp: player.hp, maxHp: player.maxHp, score: g.score, wave: g.wave, info: g.info ?? (free ? '' : undefined), combo: g.combo, ammo: (P.weapons || []).map(w => ({ id: w, n: player.ammo[w] })), speed: Math.abs(player.car.speed() * 3.6), cam: cams[camIndex % cams.length], enemies: g.enemies().length })
  }

  function applyMaterialsTo(obj) { const tmp = new THREE.Scene(); /* Materialien für neue Objekte */ obj.traverse(o => { if (o.isMesh && o.userData.role) { o.material = makeMat(o) ; o.castShadow = quality !== 'low'; o.receiveShadow = quality !== 'low' } }) }
  let makeMat = () => new THREE.MeshBasicMaterial()

  return {
    async init(restore) {
      const { makeMaterial } = await import('./styles.js')
      makeMat = o => makeMaterial(style, o.userData.role, o.userData.matOpts)
      // Welt-Dateien (Strecke/Ort, Boden, Himmel): fehlt etwas, bleibt der Standard und es gibt eine Meldung
      const wm = modelSpec(W.model, { size })
      if (wm) { try { worldModel = { obj: await loadModel(wm.url, { spec, ...wm, ground: true, shadows: true }), spec: wm } } catch (e) { reportModelError(e, hud, 'Strecke fehlt – Arena genommen') } }
      const gs = groundSpec(W.ground)
      if (gs) { try { groundTex = { set: await loadTextureSet(gs.texture, { spec, gs }), spec: gs } } catch (e) { reportModelError(e, hud, 'Boden fehlt – Standard genommen') } }
      if (W.sky) { try { ctx.sky = await loadSky(W.sky, { spec }) } catch (e) { reportModelError(e, hud, 'Himmel fehlt – Standard genommen') } }
      try { buildWorld() } catch (e) {
        // z. B. zu viele Dreiecke: Modell raus, eingebaute Arena bauen
        reportModelError(e, hud, 'Strecke geht nicht – Arena genommen')
        if (worldModel) root.remove(worldModel.obj)
        worldModel = null; spawnPos = null; floorY = null; bounds = { minX: -half, maxX: half, minZ: -half, maxZ: half, minY: 0, maxY: 0 }
        buildWorld()
      }
      const pm = modelSpec(P.model, { size: CAR_DIMS.l + 0.2, y: CAR_DIMS.wheelY - CAR_DIMS.wheelR })
      if (pm) { try { playerModel = { obj: await loadModel(pm.url, { spec, ...pm }), keep: { wheels: !!pm.keepWheels } } } catch (e) { reportModelError(e, hud) } }
      makePlayer(restore?.player)
      if (restore) { g.score = restore.score || 0; style = restore.style || style; quality = restore.quality || quality; camIndex = Math.max(0, cams.indexOf(restore.cam)); g.wave = Math.max(0, (restore.wave || 1) - 1) }
      applyStyle(ctx, style, quality)
      updateCamera(0, true)
      call('start')
      if (!free) startWave()
    },
    setInput(i) { inp = i; if (i.camNext) camIndex++ },
    step, render,
    setStyle(s) { style = s; applyStyle(ctx, style, quality) },
    setQuality(q) { quality = q; applyStyle(ctx, style, quality) },
    setCamera(c) { const i = cams.indexOf(c); if (i >= 0) camIndex = i; else { cams.push(c); camIndex = cams.length - 1 } },
    get style() { return style }, get quality() { return quality }, get camera() { return cams[camIndex % cams.length] }, get cameras() { return cams },
    state() {
      const p = player.body.translation(), r = player.body.rotation(), v = player.body.linvel()
      return { style, quality, cam: cams[camIndex % cams.length], wave: g.wave, score: g.score, player: { p: [p.x, p.y, p.z], q: [r.x, r.y, r.z, r.w], v: [v.x, v.y, v.z], hp: player.hp, ammo: player.ammo, world: W.model?.url || null } }
    },
    // Hub-Regler: Werte, die nicht live gelesen werden, hier nachziehen.
    retune(key) { if (key.startsWith('player.') && player) Object.assign(player.car.handling, playerHandling()) },
    // Hub „Sofort anwenden“: Boden/Himmel live tauschen (null = zurück zum Standard)
    async setGround(v) {
      const gs = groundSpec(v)
      groundTex = gs ? { set: await loadTextureSet(gs.texture, { spec, gs }), spec: gs } : null
      applyGround(); return !!groundMesh
    },
    async setSky(v) { ctx.sky = v ? await loadSky(v, { spec }) : null; applyStyle(ctx, style, quality); return true },
    world: () => ({ model: worldModel?.obj.userData.model || null, onModel: onModel(), spawn: spawnPos && { ...spawnPos }, bounds: { ...bounds }, ground: groundTex?.set.dir || null, sky: !!ctx.sky, surface: (x, z) => surface(x, z) }),
    g, errors: () => fehler.liste, player: () => player,
    dispose() { fx.clear(); scene.remove(root); loeseLichter(ctx); for (const r of rockets) scene.remove(r.mesh); world.free() },
  }
}
