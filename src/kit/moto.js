// Motocross-Laufzeit: Strecke aus Segmenten -> Höhenkarte, Arcade-Motorrad, Tricks, Ego-Kamera.
import * as THREE from 'three/webgpu'
import { applyStyle } from './styles.js'
import { createFx } from './fx.js'

const DS = 0.5, SIDE = 14, BASE = 6
const COLORS = {
  toon: { dirt: 0xc07f45, grass: 0x76bf63 },
  lowpoly: { dirt: 0xb0895c, grass: 0x8aa66b },
  realistic: { dirt: 0x6e4f35, grass: 0x4c6a36 },
}
const clamp = (v, a, b) => Math.max(a, Math.min(b, v))
const wrap = a => Math.atan2(Math.sin(a), Math.cos(a))
const smooth = (a, b, x) => { const t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t) }
const fmt = t => `${Math.floor(t / 60)}:${(t % 60).toFixed(1).padStart(4, '0')}`
function seeded(seed) { let s = (seed * 48271) % 2147483647 || 1; return () => (s = (s * 16807) % 2147483647) / 2147483647 }

const featLen = f => ({
  table: () => f.up + f.top + f.down, double: () => f.up + f.gap + f.land,
  whoops: () => f.n * f.len, rollers: () => f.n * f.len, turbo: () => 4,
}[f.type]?.() ?? 0)

// Höhe eines Hindernisses, u = Meter ab Hindernis-Anfang, d = seitlicher Abstand
function featHeight(f, u, d) {
  if (f.type === 'whoops' || f.type === 'rollers') return f.h * 0.5 * (1 - Math.cos(2 * Math.PI * u / f.len))
  if (f.type === 'table') return u < f.up ? f.h * (u / f.up) ** 1.4 : u < f.up + f.top ? f.h : f.h * (1 - smooth(0, f.down, u - f.up - f.top))
  if (f.type === 'double') {
    if (u <= f.up) return f.h * (u / f.up) ** 1.6
    const v = u - f.up, back = f.landH * 1.8
    if (v < f.gap) {
      if (f.fill) return f.h + (f.landH - f.h) * v / f.gap // Table: Lücke aufgefüllt, verzeiht zu kurze Sprünge
      for (let i = 0; i < (f.bus || 0); i++) if (Math.abs(v - 4 - i * 4) < 1.3 && Math.abs(d) < 5.5) return 2.8
      return v > f.gap - back ? f.landH * (v - f.gap + back) / back : 0
    }
    return f.landH * (1 - (v - f.gap) / f.land) ** 1.3
  }
  return 0
}

function buildTrack(def) {
  const W = def.width, pts = [], feats = []
  let x = 0, z = 0, yaw = 0, s0 = 0
  for (const [type, a, b] of def.segments) {
    const turn = type !== 'S', len = turn ? a * Math.PI / 180 * b : a
    const n = Math.round(len / DS), ds = len / n, k = turn ? (type === 'L' ? 1 : -1) / b : 0
    if (!turn) for (const f of b || []) { const at = s0 + f.at; feats.push({ ...f, s: at, end: at + featLen(f) }) }
    for (let i = 0; i < n; i++) {
      pts.push({ x, z, yaw, k, s: s0 + i * ds })
      const m = yaw + k * ds / 2; x += Math.sin(m) * ds; z += Math.cos(m) * ds; yaw += k * ds
    }
    s0 += len
  }
  const N = pts.length, L = s0
  pts.forEach((p, i) => { p.x -= x * i / N; p.z -= z * i / N }) // Restfehler verteilen, Runde schließt
  const x0 = Math.floor(Math.min(...pts.map(p => p.x)) - 60), z0 = Math.floor(Math.min(...pts.map(p => p.z)) - 60)
  const nx = Math.ceil(Math.max(...pts.map(p => p.x)) + 60) - x0 + 1, nz = Math.ceil(Math.max(...pts.map(p => p.z)) + 60) - z0 + 1
  const ambient = (x, z) => {
    const e = Math.min(x - x0, z - z0, x0 + nx - 1 - x, z0 + nz - 1 - z)
    return BASE + 1.8 * Math.sin(x * 0.021 + 0.7) * Math.cos(z * 0.016) + 1.1 * Math.sin((x + z) * 0.037) + 20 * (1 - smooth(0, 34, e))
  }
  const raw = pts.map(p => ambient(p.x, p.z))
  const avg = (get, r) => pts.map((_, i) => { let a = 0, c = 0; for (let j = -r; j <= r; j += 4) { a += get((i + j + N) % N); c++ } return a / c })
  const base = avg(i => raw[i], 60), bank = avg(i => -clamp(pts[i].k * 12, -0.35, 0.35), 20)
  const featAt = s => feats.find(f => s >= f.s && s < f.end)
  const near = new Int32Array(nx * nz).fill(-1), best = new Float32Array(nx * nz).fill(1e9)
  const R = Math.ceil(W + SIDE)
  pts.forEach((p, i) => {
    const cx = Math.round(p.x - x0), cz = Math.round(p.z - z0)
    for (let iz = cz - R; iz <= cz + R; iz++) for (let ix = cx - R; ix <= cx + R; ix++) {
      const q = (ix + x0 - p.x) ** 2 + (iz + z0 - p.z) ** 2, c = iz * nx + ix
      if (q < best[c]) { best[c] = q; near[c] = i }
    }
  })
  const H = new Float32Array(nx * nz), lat = new Float32Array(nx * nz).fill(999), dirt = new Float32Array(nx * nz)
  for (let iz = 0; iz < nz; iz++) for (let ix = 0; ix < nx; ix++) {
    const c = iz * nx + ix, X = ix + x0, Z = iz + z0, amb = ambient(X, Z), i = near[c]
    H[c] = amb
    if (i < 0) continue
    const p = pts[i], dx = X - p.x, dz = Z - p.z
    const d = dx * Math.cos(p.yaw) - dz * Math.sin(p.yaw), dc = clamp(d, -W, W), along = dx * Math.sin(p.yaw) + dz * Math.cos(p.yaw)
    const s = p.s + clamp(along, -DS, DS), f = featAt(s), ad = Math.sqrt(best[c])
    const h = base[i] + bank[i] * dc + (f ? featHeight(f, s - f.s, d) : 0)
    H[c] = h + (amb - h) * smooth(W, W + SIDE, ad)
    lat[c] = ad
    dirt[c] = Math.max(1 - smooth(W, W + 2.5, ad), clamp((H[c] - amb - 0.6) / 1.5, 0, 1))
  }
  const height = (x, z) => {
    const fx = clamp(x - x0, 0, nx - 1.001), fz = clamp(z - z0, 0, nz - 1.001), i = Math.floor(fx), j = Math.floor(fz), a = fx - i, b = fz - j, c = j * nx + i
    return (H[c] * (1 - a) + H[c + 1] * a) * (1 - b) + (H[c + nx] * (1 - a) + H[c + nx + 1] * a) * b
  }
  const cell = (x, z) => clamp(Math.round(z - z0), 0, nz - 1) * nx + clamp(Math.round(x - x0), 0, nx - 1)
  const at = s => pts[Math.floor((((s % L) + L) % L) / L * N) % N]
  return { W, L, N, pts, feats, H, lat, dirt, near, x0, z0, nx, nz, height, cell, at, featAt, base }
}

function mesh(geo, color, pos, rot, role = 'metal') {
  const m = new THREE.Mesh(geo, new THREE.MeshBasicMaterial())
  m.userData.role = role; if (color != null) m.userData.matOpts = { color }
  if (pos) m.position.set(...pos); if (rot) m.rotation.set(...rot)
  return m
}
const box = (w, h, l, color, pos, rot, role) => mesh(new THREE.BoxGeometry(w, h, l), color, pos, rot, role)

function buildBike() {
  const bike = new THREE.Group(), bars = new THREE.Group(), rider = new THREE.Group()
  const wheelGeo = new THREE.TorusGeometry(0.28, 0.07, 8, 20).rotateY(Math.PI / 2), hub = new THREE.BoxGeometry(0.05, 0.5, 0.05)
  const wheel = () => { const g = new THREE.Group(); g.add(mesh(wheelGeo, null, null, null, 'wheel'), mesh(hub, 0xdddddd), mesh(hub, 0xdddddd, null, [Math.PI / 2, 0, 0])); return g }
  const wf = wheel(), wr = wheel(); wr.position.set(0, 0.35, -0.7)
  bike.add(wr, box(0.22, 0.35, 0.6, 0x333a44, [0, 0.6, 0]), box(0.3, 0.2, 0.5, 0xff5a1f, [0, 0.92, 0.12], [0.15, 0, 0], 'player'),
    box(0.22, 0.1, 0.75, 0x22223b, [0, 0.95, -0.4]), box(0.2, 0.05, 0.5, 0xff5a1f, [0, 0.95, -0.85], [0.25, 0, 0], 'player'), box(0.1, 0.1, 0.7, 0xb8c0cc, [-0.18, 0.7, -0.5], [0.15, 0, 0]))
  bars.position.set(0, 0, 0.42); wf.position.set(0, 0.35, 0.33)
  for (const x of [-0.11, 0.11]) bars.add(box(0.05, 0.85, 0.05, 0xd4af37, [x, 0.72, 0.17], [-0.38, 0, 0]))
  bars.add(wf, box(0.17, 0.04, 0.65, 0xff5a1f, [0, 0.8, 0.36], [0.1, 0, 0], 'player'), box(0.26, 0.26, 0.04, 0xffffff, [0, 1.02, 0.13], [-0.4, 0, 0]),
    box(0.8, 0.04, 0.04, 0x30343c, [0, 1.15, 0]), box(0.3, 0.07, 0.07, 0x2a9df4, [0, 1.19, 0]))
  for (const x of [-0.36, 0.36]) bars.add(box(0.15, 0.1, 0.13, 0x2a9df4, [x, 1.17, -0.01]), box(0.1, 0.1, 0.34, 0x1d4e89, [x * 1.08, 1.15, -0.2], [0.2, 0, 0]))
  bike.add(bars)
  rider.add(box(0.4, 0.6, 0.26, 0x2a9df4, [0, 1.35, -0.25], [0.35, 0, 0]), mesh(new THREE.SphereGeometry(0.19, 12, 10), 0xffd166, [0, 1.8, -0.1]), box(0.28, 0.1, 0.12, 0x222222, [0, 1.8, 0.07]))
  for (const x of [-0.19, 0.19]) rider.add(box(0.14, 0.14, 0.5, 0xffffff, [x, 1.0, -0.1]), box(0.13, 0.5, 0.15, 0x22223b, [x, 0.72, 0.1]), box(0.1, 0.1, 0.5, 0x2a9df4, [x * 1.5, 1.4, 0.1], [0.5, 0, 0]))
  bike.add(rider)
  return { bike, bars, rider, wf, wr }
}

function buildCow() {
  const g = new THREE.Group()
  g.add(box(0.9, 0.9, 1.7, 0xffffff, [0, 1.1, 0]), box(0.92, 0.4, 0.5, 0x222222, [0, 1.3, -0.3]), box(0.5, 0.5, 0.6, 0xffffff, [0, 1.6, 1.05]), box(0.42, 0.25, 0.15, 0xf4a6b0, [0, 1.48, 1.4]))
  for (const x of [-0.3, 0.3]) for (const z of [-0.6, 0.6]) g.add(box(0.2, 0.7, 0.2, 0x222222, [x, 0.35, z]))
  return g
}

function textTex(w, h, draw) {
  const c = document.createElement('canvas'); c.width = w; c.height = h; draw(c.getContext('2d'), w, h)
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t
}

export function runMoto({ scene, camera, renderer, spec, audio, hud }) {
  const T = buildTrack(spec.track), B = spec.bike, rnd = seeded(7)
  const ctx = { scene, renderer, lights: [] }, fx = createFx(scene), root = new THREE.Group(); scene.add(root)
  const cams = spec.camera; let camIndex = 0, style = spec.style, quality = spec.quality, inp = {}
  const g = { score: 0, combo: 1, over: false, paused: false, fx, rnd, text: spec.text || {}, toast: (t, ms = 1400) => hud.toast(t, ms), enemies: () => [] }
  const call = (n, ...a) => { try { spec.on?.[n]?.(g, ...a) } catch (e) { console.error('Hook', n, e) } }

  // ---------- Landschaft ----------
  const chunks = [], CH = 60
  for (let cz = 0; cz < T.nz - 1; cz += CH) for (let cx = 0; cx < T.nx - 1; cx += CH) {
    const w = Math.min(CH, T.nx - 1 - cx), l = Math.min(CH, T.nz - 1 - cz), P = [], Nn = [], cells = [], I = []
    for (let j = 0; j <= l; j++) for (let i = 0; i <= w; i++) {
      const X = cx + i + T.x0, Z = cz + j + T.z0, gx = T.height(X - 1, Z) - T.height(X + 1, Z), gz = T.height(X, Z - 1) - T.height(X, Z + 1), q = Math.hypot(gx, 2, gz)
      const c = (cz + j) * T.nx + cx + i
      P.push(X, T.H[c], Z); Nn.push(gx / q, 2 / q, gz / q); cells.push(c)
      if (i < w && j < l) { const a = j * (w + 1) + i, b = a + w + 1; I.push(a, b, a + 1, a + 1, b, b + 1) }
    }
    const geo = new THREE.BufferGeometry()
    geo.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); geo.setAttribute('normal', new THREE.Float32BufferAttribute(Nn, 3))
    geo.setAttribute('color', new THREE.Float32BufferAttribute(new Float32Array(P.length), 3)); geo.setIndex(I)
    const m = mesh(geo, 0xffffff, null, null, 'rock'); m.userData.matOpts = { color: 0xffffff, vertexColors: true }; m.userData.castShadow = false
    root.add(m); chunks.push({ geo, cells })
  }
  function paint() {
    const pal = COLORS[style] || COLORS.toon, a = new THREE.Color(pal.grass), b = new THREE.Color(pal.dirt), c = new THREE.Color()
    for (const ch of chunks) {
      const at = ch.geo.attributes.color
      ch.cells.forEach((k, i) => {
        c.copy(a).lerp(b, T.dirt[k])
        const rut = T.lat[k] > 1 && T.lat[k] < 2.2 ? 0.86 : 1
        c.multiplyScalar(rut * (0.92 + ((k * 7919) % 97) / 97 * 0.16)); at.setXYZ(i, c.r, c.g, c.b)
      })
      at.needsUpdate = true
    }
  }

  // ---------- Deko ----------
  const M = new THREE.Matrix4(), V = new THREE.Vector3(), Q = new THREE.Quaternion(), S = new THREE.Vector3()
  function instanced(geo, color, role, list) {
    const m = new THREE.InstancedMesh(geo, new THREE.MeshBasicMaterial(), list.length)
    m.userData.role = role; if (color != null) m.userData.matOpts = { color }; m.frustumCulled = false
    list.forEach((t, i) => m.setMatrixAt(i, M.compose(V.set(t.x, t.y, t.z), Q.identity(), S.setScalar(t.s || 1))))
    root.add(m); return m
  }
  const trees = []
  for (let k = 0; k < 1500 && trees.length < 170; k++) {
    const x = T.x0 + 6 + rnd() * (T.nx - 12), z = T.z0 + 6 + rnd() * (T.nz - 12)
    if (T.lat[T.cell(x, z)] > 17) trees.push({ x, z, y: T.height(x, z), s: 0.9 + rnd() * 1.1 })
  }
  instanced(new THREE.CylinderGeometry(0.2, 0.3, 2, 6).translate(0, 1, 0), null, 'trunk', trees)
  instanced(new THREE.ConeGeometry(1.5, 3.2, 7).translate(0, 3.2, 0), null, 'tree', trees)
  instanced(new THREE.ConeGeometry(1.1, 2.4, 7).translate(0, 4.6, 0), null, 'tree', trees)
  const side = (s, d) => { const p = T.at(s), x = p.x + Math.cos(p.yaw) * d, z = p.z - Math.sin(p.yaw) * d; return { x, z, y: T.height(x, z), yaw: p.yaw } }
  const poles = [[], []]
  for (let s = 0, i = 0; s < T.L; s += 10, i++) for (const d of [-1, 1]) poles[i % 2].push(side(s, d * (T.W + 0.8)))
  poles.forEach((p, i) => instanced(new THREE.BoxGeometry(0.14, 1.1, 0.14).translate(0, 0.55, 0), i ? 0xffffff : 0xe63946, 'metal', p))

  const rings = [], cows = [], fans = []
  const decal = (s, l, tex) => { const p = side(s, 0), geo = new THREE.PlaneGeometry(T.W * 2, l).rotateX(-Math.PI / 2), m = new THREE.Mesh(geo, new THREE.MeshBasicMaterial({ map: tex })); m.position.set(p.x, p.y + 0.06, p.z); m.rotation.y = p.yaw + Math.PI; root.add(m) }
  const checker = textTex(256, 64, (c, w, h) => { for (let i = 0; i < 16; i++) for (let j = 0; j < 4; j++) { c.fillStyle = (i + j) % 2 ? '#111' : '#fff'; c.fillRect(i * 16, j * 16, 16, 16) } })
  const arrows = textTex(256, 128, (c, w, h) => { c.fillStyle = '#ff7b00'; c.fillRect(0, 0, w, h); c.fillStyle = '#ffe45e'; for (let i = 0; i < 4; i++) { c.beginPath(); c.moveTo(i * 64 + 8, 110); c.lineTo(i * 64 + 32, 18); c.lineTo(i * 64 + 56, 110); c.fill() } })
  const sign = (s, text) => {
    const p = side(s, 0), grp = new THREE.Group(); grp.position.set(p.x, p.y, p.z); grp.rotation.y = p.yaw
    for (const x of [-7, 7]) grp.add(box(0.35, 8, 0.35, 0x30343c, [x, 3, 0]))
    const tex = textTex(1024, 128, (c, w, h) => { c.fillStyle = '#e63946'; c.fillRect(0, 0, w, h); c.fillStyle = '#fff'; c.font = '900 92px sans-serif'; c.textAlign = 'center'; c.textBaseline = 'middle'; c.fillText(text, w / 2, h / 2 + 6, w - 40) })
    const b = new THREE.Mesh(new THREE.PlaneGeometry(14, 1.75), new THREE.MeshBasicMaterial({ map: tex })); b.position.y = 6.2; b.rotation.y = Math.PI; grp.add(b); root.add(grp)
  }
  for (const f of T.feats) {
    if (f.type === 'start') { decal(f.s, 2.5, checker); sign(f.s, spec.title.toUpperCase()) }
    if (f.type === 'turbo') decal(f.s + 2, 4, arrows)
    if (f.name) sign(f.s - 2, f.name)
    if (f.type !== 'double') continue
    for (let i = 0; i < (f.bus || 0); i++) {
      const p = side(f.s + f.up + 4 + i * 4, 0), bus = new THREE.Group(); bus.position.set(p.x, T.base[T.near[T.cell(p.x, p.z)]], p.z); bus.rotation.y = p.yaw
      bus.add(box(11.4, 2.5, 2.7, i % 2 ? 0x2a9df4 : 0xffc21a, [0, 1.6, 0]))
      for (const z of [-1.37, 1.37]) { bus.add(box(10, 0.75, 0.04, 0x223344, [0, 2.1, z])); for (const x of [-3.8, 3.8]) bus.add(mesh(new THREE.CylinderGeometry(0.5, 0.5, 0.1, 14), 0x22223b, [x, 0.5, z], [Math.PI / 2, 0, 0])) }
      root.add(bus)
    }
    for (let i = 0; i < (f.cows || 0); i++) { const p = side(f.s + f.up + 4 + i * 4, (i % 2 ? 1 : -1) * (1.5 + rnd() * 2.5)), c = buildCow(); c.position.set(p.x, p.y, p.z); c.rotation.y = rnd() * 6; root.add(c); cows.push(c) }
    if (f.ring) {
      // Ring dort, wo man bei gutem Tempo den höchsten Punkt erreicht
      const a = Math.atan(1.6 * f.h / f.up), v = f.ringSpeed || 18, t = v * Math.sin(a) / B.gravity, p = side(f.s + f.up + v * Math.cos(a) * t, 0), lip = side(f.s + f.up - 1, 0)
      const m = new THREE.Mesh(new THREE.TorusGeometry(3, 0.2, 8, 32), new THREE.MeshBasicMaterial({ color: 0xffd60a })); m.position.set(p.x, lip.y + 1.2 + v * Math.sin(a) * t / 2, p.z); m.rotation.y = p.yaw; root.add(m); rings.push(m)
    }
    for (let i = 0; i < 16; i++) { const p = side(f.s + f.up + rnd() * f.gap, (i % 2 ? 1 : -1) * (T.W + 6 + rnd() * 5)); fans.push({ ...p, ph: rnd() * 6 }) }
  }
  const fanMesh = instanced(new THREE.CapsuleGeometry(0.3, 0.9, 3, 8).translate(0, 0.75, 0), 0xffffff, 'crate', fans)
  fans.forEach((_, i) => fanMesh.setColorAt(i, new THREE.Color().setHSL(rnd(), 0.8, 0.6)))
  let cheer = 0

  // ---------- Motorrad ----------
  const model = buildBike(); root.add(model.bike)
  const b = { x: 0, y: 0, z: 0, vx: 0, vy: 0, vz: 0, yaw: 0, pitch: 0, pv: 0, yv: 0, speed: 0, steer: 0, lean: 0, ground: true, crash: 0, trick: 0, hd: 0, gp: 0, sus: 0, sv: 0 } // hd = Fahrtrichtung, sus = Federweg
  let air = null, rider = null, lapT = 0, lap = 1, cp = 0, comboT = 0, best = null, clock = 0, mooT = 0
  try { best = +localStorage.getItem('dreckflug-best-2') || null } catch { }
  const H = T.height
  const slope = (x, z, yaw, d0, d1) => Math.atan((H(x + Math.sin(yaw) * d1, z + Math.cos(yaw) * d1) - H(x + Math.sin(yaw) * d0, z + Math.cos(yaw) * d0)) / (d1 - d0))

  function place(s, speed) {
    const p = T.at(s); Object.assign(b, { x: p.x, z: p.z, y: H(p.x, p.z), yaw: p.yaw, pv: 0, yv: 0, speed, ground: true, crash: 0, trick: 0, vx: 0, vy: 0, vz: 0, hd: p.yaw, sus: 0, sv: 0 })
    b.gp = b.pitch = slope(b.x, b.z, b.yaw, -0.7, 0.7); air = null; rider = null
  }
  let lastS = 0
  function respawn() {
    let s = lastS - 4
    for (let k = 0; k < 300 && T.feats.some(f => f.end > f.s && f.type !== 'turbo' && s + 22 > f.s && s < f.end + 2); k++) s -= 1
    place(s, 17) // genug Anlauf für den nächsten Sprung
  }
  function crash(why) {
    if (b.crash) return
    b.crash = 2.1; g.combo = 1; comboT = 0; air = null
    if (b.ground) { b.vx = Math.sin(b.yaw) * b.speed; b.vz = Math.cos(b.yaw) * b.speed; b.vy = 2 }
    rider = { x: b.x, y: b.y + 1.3, z: b.z, vx: b.vx * 0.75, vy: Math.abs(b.vy) * 0.4 + 6, vz: b.vz * 0.75, rot: 0 }
    b.vx *= 0.4; b.vz *= 0.4; b.vy = 4
    audio.play('crash'); audio.play('boing'); fx.shake(0.7); fx.slowmo(0.35); dust(25); call('crash', why)
  }
  const dust = (n, o = {}) => fx.spawn(new THREE.Vector3(b.x - Math.sin(b.yaw) * 0.8, b.y + 0.15, b.z - Math.cos(b.yaw) * 0.8), { n, color: (COLORS[style] || COLORS.toon).dirt, speed: 3, size: 0.22, life: 0.6, up: 2, glow: false, ...o })
  // Beim Abheben dreht das Motorrad so weiter, wie die Flugbahn sich krümmt
  const arcRate = () => { const h = Math.hypot(b.vx, b.vz), v2 = h * h + b.vy * b.vy; return v2 > 9 ? -B.gravity * h / v2 : 0 }
  function takeoff() { b.ground = false; b.pv = arcRate(); b.yv = 0; air = { t: 0, pitch: 0, yaw: 0, trick: 0, whip: 0, armP: !inp.throttle, armY: !inp.steer } }

  function land(dt) {
    const gp = slope(b.x, b.z, b.yaw, -0.7, 0.7), hd = Math.atan2(b.vx, b.vz)
    const yd = Math.hypot(b.vx, b.vz) > 2 ? Math.abs(wrap(b.yaw - hd)) : 0, bad = Math.max(Math.abs(wrap(b.pitch - gp)), yd * 0.8)
    const a = air
    if (slope(b.x, b.z, hd, -0.5, 0.5) > 1) return crash('wall')
    if (a.t > 0.35) {
      if (b.trick > 0.5) return crash('hands')
      if (bad > 0.95) return crash('crash')
    }
    // Entscheidend ist der Aufprall senkrecht zum Boden: im Landehang weich, im Flachen hart
    const hv = Math.hypot(b.vx, b.vz), gs = hv > 2 ? slope(b.x, b.z, hd, -0.7, 0.7) : gp
    const sp = hv * Math.cos(gs) + b.vy * Math.sin(gs), impact = Math.max(0, hv * Math.sin(gs) - b.vy * Math.cos(gs))
    if (impact > 15) return crash('crash')
    b.ground = true; b.y = H(b.x, b.z); b.gp = gs; b.pv = b.yv = 0; b.speed = sp; b.hd = hv > 2 ? hd : b.yaw; b.sv += impact * 0.5; air = null
    if (a.t < 0.35) return
    const q = bad < 0.22 && impact < 5 ? 2 : bad < 0.5 && impact < 9 ? 1 : 0
    b.speed *= [0.75, 0.96, 1][q]; dust(6 + impact); fx.shake(q ? 0.15 : 0.5)
    audio.play(q ? 'land' : 'hard'); if (q === 2) audio.play('perfect')
    const flips = Math.floor((Math.abs(a.pitch) + 0.9) / (2 * Math.PI)), spins = Math.floor((Math.abs(a.yaw) + 0.7) / (2 * Math.PI)), names = []
    if (flips) names.push((flips > 1 ? flips + '× ' : '') + (a.pitch > 0 ? 'BACKFLIP' : 'FRONTFLIP'))
    if (spins) names.push(spins * 360 + 'er'); else if (a.whip > 0.45) names.push('WHIP')
    if (a.trick > 0.3) names.push('SUPERMAN')
    let pts = a.t * 100 + flips * 1000 + spins * 800 + (a.whip > 0.45 && !spins ? 300 : 0) + a.trick * 600
    if (a.t > 0.7 || names.length) {
      pts = Math.round(pts * [0.5, 1, 1.5][q] * g.combo / 10) * 10; g.score += pts; hud.pop('+' + pts)
      if (q) { g.combo = Math.min(8, g.combo + 1); comboT = 9 } else g.combo = 1
      const name = names.join(' + ')
      if (name || q === 2) g.toast((name || 'PERFEKT') + (name && q === 2 ? ' · PERFEKT!' : '!'), 1400)
      if (flips || spins || a.t > 1.6) cheer = 2.5
      call('jump', { air: a.t, flips, spins, name, quality: q, points: pts })
    }
    if (!q) call('hard')
    const f = T.feats.find(f => f.bus && lastS > f.s + f.up && lastS < f.s + f.up + f.gap); if (f) call('bus')
  }

  function step(dt) {
    if (g.paused) return
    clock += dt; lapT += dt; cheer = Math.max(0, cheer - dt); mooT -= dt
    b.sv += (-b.sus * 180 - b.sv * 14) * dt; b.sus = clamp(b.sus + b.sv * dt, -0.08, 0.3) // Feder + Dämpfer
    if (comboT > 0 && (comboT -= dt) <= 0) g.combo = 1
    if (b.crash) {
      b.crash -= dt
      for (const o of [b, rider]) {
        o.vy -= 14 * dt; o.x += o.vx * dt; o.y += o.vy * dt; o.z += o.vz * dt
        const h = H(o.x, o.z) + (o === b ? 0 : 0.3)
        if (o.y < h) { o.y = h; o.vy = Math.abs(o.vy) * 0.45; o.vx *= 0.7; o.vz *= 0.7 }
      }
      rider.rot += dt * 9 * clamp(Math.hypot(rider.vx, rider.vz) / 8, 0, 1); b.pitch += dt * 5 * clamp(b.crash, 0, 1)
      if (b.crash <= 0 || inp.flip) respawn()
      return
    }
    if (inp.flip) return respawn()
    const thr = inp.throttle || 0, st = inp.steer || 0, trick = inp.boost || inp.fire
    const c = T.cell(b.x, b.z), idx = T.near[c], onTrack = T.lat[c] < T.W + 1.5
    b.steer += (st - b.steer) * Math.min(1, dt * 9)
    if (b.ground) {
      const back = slope(b.x, b.z, b.hd, -1, 0), front = slope(b.x, b.z, b.hd, 0, 1)
      if (front > 1.1) { if (b.speed > 8) return crash('wall'); b.speed = Math.min(b.speed, -1.5) }
      const gp = front < back - 0.3 ? back : (back + front) / 2 // Kante: Schwung der Rampe behalten
      const top = onTrack ? B.topSpeed : B.topSpeed * 0.65
      let a = thr > 0 ? thr * B.accel * (175 / (B.weight || 175)) * Math.max(0, 1 - b.speed / top) : thr < 0 ? (b.speed > 0.5 ? thr * 20 : b.speed > -4 ? -5 : 0) : 0
      a -= B.gravity * Math.sin(gp) + b.speed * Math.abs(b.speed) * 0.001 + clamp(b.speed, -1, 1) * (onTrack ? 0.3 : 2)
      b.speed += a * dt
      const rate = Math.min(B.turn, Math.abs(b.speed) * 0.35) / (1 + Math.abs(b.speed) * 0.02)
      b.yaw += b.steer * rate * dt * (b.speed < 0 ? -1 : 1)
      if (idx >= 0 && onTrack && b.speed > 4) { // leichte Spurhilfe: Anlieger tragen einen mit
        const d = wrap(T.pts[idx].yaw - b.yaw)
        if (Math.abs(d) < 1) b.yaw += T.pts[idx].k * b.speed * dt * 0.8 + (Math.abs(st) < 0.1 ? d * 1.6 * dt : 0)
      }
      for (const f of T.feats) if (f.type === 'turbo' && onTrack && lastS >= f.s && lastS < f.end && b.speed > 2 && b.speed < f.speed) { b.speed = f.speed; audio.play('turbo'); fx.shake(0.2); dust(12) }
      // Reifen: Fahrtrichtung folgt dem Lenker nur, soweit der Grip reicht. Zu schnell = Hinterrad rutscht.
      let turn = 0
      if (Math.abs(b.speed) > 2) {
        const bank = onTrack && idx >= 0 ? Math.min(0.35, Math.abs(T.pts[idx].k) * 12) * B.gravity : 0
        const max = (onTrack ? B.grip + bank : B.grip * 0.6) / Math.abs(b.speed), slip = clamp(wrap(b.yaw - b.hd), -0.6, 0.6)
        b.yaw = b.hd + slip; turn = clamp(slip * 12, -max, max); b.hd += turn * dt
        b.speed -= Math.sign(b.speed) * Math.max(0, Math.abs(slip) - 0.08) * 12 * dt
        if (Math.abs(slip) > 0.2 && Math.random() < 0.6) dust(2)
      } else b.hd = b.yaw
      b.lat = turn * b.speed
      b.sv += clamp(wrap(gp - b.gp) / dt * b.speed, -10, 40) * 0.6 * dt; b.gp = gp // Rampe drückt in die Federung
      b.vx = Math.sin(b.hd) * Math.cos(gp) * b.speed; b.vz = Math.cos(b.hd) * Math.cos(gp) * b.speed; b.vy = Math.sin(gp) * b.speed
      b.x += b.vx * dt; b.y += b.vy * dt; b.z += b.vz * dt
      b.pitch += wrap(gp - b.pitch) * Math.min(1, dt * 25)
      const h = H(b.x, b.z)
      if (b.y - h > (Math.abs(b.speed) > 6 ? 0.06 : 0.3)) takeoff()
      else b.y = h
      if (thr > 0 && b.speed > 3 && Math.random() < 0.35) dust(1)
    } else {
      air.t += dt; b.vy -= B.gravity * dt
      if (!thr) air.armP = true; if (!st) air.armY = true
      const p = air.armP ? thr : 0, y = air.armY ? st : 0, hv = Math.hypot(b.vx, b.vz), hd = hv > 1 ? Math.atan2(b.vx, b.vz) : b.yaw
      const drag = 1 - 0.0015 * Math.hypot(hv, b.vy) * dt; b.vx *= drag; b.vy *= drag; b.vz *= drag
      // Gewicht verlagern dreht träge; ohne Eingabe folgt die Nase der Flugkurve
      if (Math.abs(p) > 0.1) b.pv = clamp(b.pv - p * B.airPitch * dt, -4.6, 4.6)
      else b.pv += (wrap(Math.atan2(b.vy, Math.max(hv, 1)) - b.pitch) * B.assist - (b.pv - arcRate()) * 3) * dt
      if (Math.abs(y) > 0.1) b.yv = clamp(b.yv + y * B.airSpin * dt, -2.2, 2.2); else b.yv += (wrap(hd - b.yaw) * B.assist * 2 - b.yv * 3) * dt
      b.pitch += b.pv * dt; b.yaw += b.yv * dt; air.pitch += b.pv * dt; air.yaw += b.yv * dt
      air.whip = Math.max(air.whip, Math.abs(wrap(b.yaw - hd)))
      if (trick) air.trick += dt
      b.x += b.vx * dt; b.y += b.vy * dt; b.z += b.vz * dt
      for (const r of rings) if (r.visible && Math.hypot(r.position.x - b.x, r.position.y - b.y - 1.2, r.position.z - b.z) < 3) { r.visible = false; g.score += 500 * g.combo; hud.pop('RING +' + 500 * g.combo); audio.play('ring'); fx.spawn(r.position, { n: 20, color: 0xffd60a }) }
      if (b.y <= H(b.x, b.z)) land(dt)
    }
    b.trick += ((!b.ground && trick ? 1 : 0) - b.trick) * Math.min(1, dt * 9)
    b.lean += ((b.ground ? -Math.atan((b.lat || 0) / B.gravity) * 0.6 : -b.steer * 0.2) - b.lean) * Math.min(1, dt * 8)
    for (const t of trees) if (Math.abs(t.x - b.x) < 0.8 && Math.abs(t.z - b.z) < 0.8 && b.y < t.y + 4 && !b.crash) crash('tree')
    for (const k of cows) if (mooT <= 0 && Math.hypot(k.position.x - b.x, k.position.z - b.z) < 6) { mooT = 3; audio.play('moo'); if (b.y - k.position.y < 3) call('cow') }
    b.x = clamp(b.x, T.x0 + 3, T.x0 + T.nx - 4); b.z = clamp(b.z, T.z0 + 3, T.z0 + T.nz - 4)
    // Runden
    const i = T.near[T.cell(b.x, b.z)]
    if (i >= 0) {
      const s = T.pts[i].s, q = s / T.L
      if (cp < 3 && q > (cp + 1) * 0.25 && q < (cp + 2) * 0.25) cp++
      if (cp === 3 && q < 0.1) {
        const isBest = !best || lapT < best; if (isBest) { best = lapT; try { localStorage.setItem('dreckflug-best-2', String(best)) } catch { } }
        audio.play('wave'); call('lap', { lap, time: fmt(lapT), best: isBest }); g.score += 1000; lap++; lapT = 0; cp = 0; for (const r of rings) r.visible = true
      }
      lastS = s
    }
  }

  // ---------- Bild ----------
  const E = new THREE.Euler(0, 0, 0, 'YXZ'), camQ = new THREE.Quaternion(), want = new THREE.Quaternion(), look = new THREE.Vector3(), cp3 = new THREE.Vector3()
  const FLIP = new THREE.Quaternion().setFromEuler(new THREE.Euler(-0.2, Math.PI, 0, 'YXZ'))
  function render(dt, snap) {
    fx.update(dt)
    const m = model.bike, ego = cams[camIndex % cams.length] === 'ego'
    m.position.set(b.x, b.y - Math.max(0, b.sus) * 0.3, b.z); m.quaternion.setFromEuler(E.set(-b.pitch, b.yaw, b.lean))
    model.bars.rotation.y = b.steer * 0.3; model.wf.rotation.x += b.speed * dt * 3; model.wr.rotation.x += b.speed * dt * 3
    const r = model.rider
    r.visible = !ego && !b.crash || !!b.crash && !ego
    if (rider) { // Fahrer fliegt getrennt vom Motorrad
      if (r.parent !== root) root.add(r)
      r.position.set(rider.x, rider.y - 0.5, rider.z); r.rotation.set(rider.rot, b.yaw, 0)
    } else {
      if (r.parent !== m) m.add(r)
      r.position.set(0, b.trick * 0.9, -b.trick * 0.5); r.rotation.set(b.trick * 1.1, 0, 0)
    }
    const spd = Math.hypot(b.vx, b.vz), k = t => snap ? 1 : 1 - Math.exp(-dt * t)
    if (rider) {
      if (ego) camera.position.set(rider.x, rider.y + 0.5, rider.z)
      else camera.position.lerp(cp3.set(rider.x - Math.sin(b.yaw) * 6, rider.y + 3, rider.z - Math.cos(b.yaw) * 6), k(5))
      if (ego) look.set(b.x + Math.sin(b.yaw) * 2, b.y + 0.8, b.z + Math.cos(b.yaw) * 2); else look.set(rider.x, rider.y, rider.z)
      camera.lookAt(look); camQ.copy(camera.quaternion)
    } else if (ego) {
      want.copy(m.quaternion).multiply(FLIP); camQ.slerp(want, k(b.ground ? 16 : 30))
      cp3.set(0, 1.58 - b.sus * 0.8 + b.trick * 0.35 + (b.ground ? Math.sin(clock * 32) * spd * 0.0006 : 0), -0.25 - b.trick * 0.5).applyQuaternion(m.quaternion)
      camera.position.copy(m.position).add(cp3); camera.quaternion.copy(camQ)
    } else {
      const hd = spd > 2 ? Math.atan2(b.vx, b.vz) : b.yaw
      cp3.set(b.x - Math.sin(hd) * 6.5, b.y + 3, b.z - Math.cos(hd) * 6.5); cp3.y = Math.max(cp3.y, H(cp3.x, cp3.z) + 1)
      camera.position.lerp(cp3, k(9)); look.set(b.x, b.y + 1.2, b.z); camera.lookAt(look); camQ.copy(camera.quaternion)
    }
    const sh = fx.shakeOffset() * 0.3; camera.position.x += (Math.random() - 0.5) * sh; camera.position.y += (Math.random() - 0.5) * sh
    camera.fov += ((ego ? 78 : 62) + spd * 0.5 - camera.fov) * k(5); camera.updateProjectionMatrix()
    if (ctx.sun) { ctx.sun.position.set(b.x + 30, b.y + 50, b.z + 20); ctx.sun.target.position.set(b.x, b.y, b.z) }
    for (const r of rings) r.scale.setScalar(1 + Math.sin(clock * 4) * 0.04)
    fans.forEach((f, i) => fanMesh.setMatrixAt(i, M.makeTranslation(f.x, f.y + Math.abs(Math.sin(clock * (cheer ? 10 : 3) + f.ph)) * (cheer ? 1 : 0.12), f.z))); fanMesh.instanceMatrix.needsUpdate = true
    // Motorklang mit Gängen
    const gear = [0, 7, 13, 19, 25, 40], gi = Math.max(1, gear.findIndex(x => x > Math.abs(b.speed))), thr = Math.max(0, inp.throttle || 0)
    const rpm = b.ground ? 0.35 + 0.65 * (Math.abs(b.speed) - gear[gi - 1]) / (gear[gi] - gear[gi - 1]) : 0.5 + thr * 0.6
    audio.motor(55 + rpm * 120, b.crash || g.paused ? 0.01 : 0.04 + thr * 0.05)
    hud.update({ score: g.score, info: `Runde ${lap} · ${fmt(lapT)}${best ? ' · Beste ' + fmt(best) : ''}`, combo: g.combo, speed: Math.hypot(spd, b.vy) * 3.6, chips: air && air.t > 0.3 ? `<b>Luft ${air.t.toFixed(1)} s</b>` : '' })
  }

  return {
    async init(restore) {
      place(0, 0)
      if (restore) {
        style = restore.style || style; quality = restore.quality || quality; camIndex = Math.max(0, cams.indexOf(restore.cam)); g.score = restore.score || 0
        lastS = (restore.s || 0) % T.L; if (lastS > 5) respawn()
      }
      paint(); applyStyle(ctx, style, quality); camera.position.set(b.x, b.y + 3, b.z - 6); render(0, true); call('start')
    },
    setInput(i) { inp = i; if (i.camNext) camIndex++ },
    step, render,
    setStyle(s) { style = s; paint(); applyStyle(ctx, style, quality) },
    setQuality(q) { quality = q; applyStyle(ctx, style, quality) },
    setCamera(c) { camIndex = Math.max(0, cams.indexOf(c)) },
    get style() { return style }, get quality() { return quality }, get camera() { return cams[camIndex % cams.length] }, get cameras() { return cams },
    state: () => ({ style, quality, cam: cams[camIndex % cams.length], score: g.score, s: lastS, player: { p: [b.x, b.y, b.z], hp: 100, ammo: {} } }),
    g, player: () => b,
    dispose() { fx.clear(); scene.remove(root); root.traverse(o => { o.geometry?.dispose?.(); o.material?.dispose?.() }) },
  }
}
