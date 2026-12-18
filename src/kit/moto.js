// Motocross-Laufzeit: Strecke aus Segmenten -> Höhenkarte, Arcade-Motorrad, Tricks, Ego-Kamera.
import * as THREE from 'three/webgpu'
import { applyStyle } from './styles.js'
import { createFx } from './fx.js'
import { loadModel, modelSpec, reportModelError } from './assets.js'
import { rigBike } from './bike-rig.js'
import { poseHands } from './hands.js'

const DS = 0.5, SIDE = 14, BASE = 6, FACE = 1.8, BANK = 0.46, LAND = 5 // FACE: Krümmung der Absprungrampe, BANK: Neigung der Anlieger, LAND: Länge des Landehangs je Meter Höhe
const COLORS = {
  // dry = trockenes Gras, hills = Bergketten am Horizont (vorne, hinten)
  toon: { dirt: 0xc07f45, grass: 0x76bf63, dry: 0xa8cf5f, hills: [0x6fb3a0, 0x9fd0e0] },
  lowpoly: { dirt: 0xb0895c, grass: 0x8aa66b, dry: 0xa9ab70, hills: [0x93aeb0, 0xb4cad4] },
  realistic: { dirt: 0x6e4f35, grass: 0x4c6a36, dry: 0x7d7a42, hills: [0x5f7688, 0x8fa5b8] },
}
const WHITE = new THREE.Color(0xffffff)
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
    if (u <= f.up) return f.h * (u / f.up) ** FACE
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

// Längsbeschleunigung: Gasstellung bestimmt Kraft und Endtempo (Gas weg = Motorbremse), dazu Hangabtrieb, Luft- und Rollwiderstand (auch für die Streckenplanung)
const wt = B => 175 / (B.weight || 175) // Gewicht: schwerer = zieht langsamer hoch
const accel = (B, v, thr, pitch, top, roll) => Math.max(-3, B.accel * wt(B) * (thr - v / top)) - B.gravity * Math.sin(pitch) - v * Math.abs(v) * 0.001 - clamp(v, -1, 1) * roll

// Streckenplaner: fährt jede Gerade mit normalem Gas (oder f.gas) durch und setzt jede Landung dorthin, wo man wirklich ankommt.
function design(def, B) {
  const segs = def.segments.map(([t, a, b]) => t === 'S' ? [t, a, (b || []).map(f => ({ ...f }))] : [t, a, b])
  const straights = segs.filter(s => s[0] === 'S')
  for (const seg of straights) {
    let u = 0, v = def.cornerSpeed, gas = B.cruise
    const drive = (len, pitch) => { for (let x = 0; x < len; x += 0.25) v = Math.sqrt(Math.max(25, v * v + 0.5 * accel(B, v, gas, pitch(x), B.topSpeed, 0.3))) }
    for (const f of seg[2]) {
      if (f.type === 'start') continue
      gas = f.gas ?? B.cruise; drive(f.run, () => 0); u += f.run; f.at = u; f.v0 = v
      if (f.type === 'double') {
        const face = x => Math.atan(FACE * f.h / f.up * (x / f.up) ** (FACE - 1))
        drive(f.up, face)
        f.theta = face(f.up * 0.93); f.vLip = v
        // Kurze Lücke, langer Landehang: ab rund 65 % des möglichen Tempos kommt man rüber, und wer voll
        // durchzieht, landet immer noch im Hang. landH höher als h = Step-up, niedriger = Step-down
        f.landH ??= f.h
        const range = q => { const w = v * q, vy = w * Math.sin(f.theta); return w * Math.cos(f.theta) * (vy + Math.sqrt(Math.max(0, vy * vy - 2 * B.gravity * (f.landH - f.h)))) / B.gravity }
        const need = f.fill ? 0.66 : 0.6
        f.gap = Math.round(Math.max(range(need), f.bus ? f.bus * 4 + 2 + f.landH * 1.8 : 0))
        f.land = Math.max(f.landH * LAND, range(1) * 1.2 - f.gap)
        f.min = Math.sqrt((v * need) ** 2 + 2 * B.gravity * f.h) // Mindesttempo am Rampenfuß
        // Tempo nach der Landung: Fallhöhe gibt Schwung, Luftwiderstand (rund 14 % Energie) und Aufprall kosten welchen
        v = 0.95 * Math.sqrt(v * v * 0.86 + 2 * B.gravity * (f.h - f.landH * 0.65))
        gas = Math.min(gas, B.cruise); drive(f.land * 0.62, () => -Math.atan(0.65 * f.landH / (0.62 * f.land)))
      }
      u += featLen(f)
    }
    seg[1] = Math.max(seg[1], u + def.runout)
  }
  // Runde schließen: Strecke im Kopf abfahren und eine passend ausgerichtete Gerade um den Rest verlängern
  let x = 0, z = 0, yaw = 0
  const dirs = []
  for (const s of segs) {
    if (s[0] === 'S') { dirs.push({ s, x: Math.sin(yaw), z: Math.cos(yaw) }); x += Math.sin(yaw) * s[1]; z += Math.cos(yaw) * s[1]; continue }
    const sg = s[0] === 'L' ? 1 : -1, y1 = yaw + sg * s[1] * Math.PI / 180
    x += sg * s[2] * (Math.cos(yaw) - Math.cos(y1)); z += sg * s[2] * (Math.sin(y1) - Math.sin(yaw)); yaw = y1
  }
  for (const [axis, e] of [['x', x], ['z', z]]) { const d = dirs.findLast(d => -Math.sign(e) * d[axis] > 0.99); if (d) d.s[1] += Math.abs(e) }
  return { ...def, segments: segs }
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
  const base = avg(i => raw[i], 60), bank = avg(i => -clamp(pts[i].k * 20, -BANK, BANK), 20)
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
  if (role === 'player' && color != null) m.userData.matOpts.metalness = 0 // glänzender Kunststoff statt Metalliclack
  if (pos) m.position.set(...pos); if (rot) m.rotation.set(...rot)
  return m
}
const box = (w, h, l, color, pos, rot, role) => mesh(new THREE.BoxGeometry(w, h, l), color, pos, rot, role)

function buildBike() {
  const bike = new THREE.Group(), bars = new THREE.Group(), rider = new THREE.Group()
  const BLUE = 0x1747c9, NEON = 0xd8f21d, WHITE = 0xf2f4f7, BLACK = 0x16181d, STEEL = 0xb9c0c9, GOLD = 0xd9a520
  const Y = new THREE.Vector3(0, 1, 0)
  // Rohr zwischen zwei Punkten
  const rod = (a, b, r, color, role = 'metal', r2 = r) => {
    const A = new THREE.Vector3(...a), d = new THREE.Vector3(...b).sub(A), m = mesh(new THREE.CylinderGeometry(r2, r, d.length(), 10), color, null, null, role)
    m.position.copy(A).addScaledVector(d, 0.5); m.quaternion.setFromUnitVectors(Y, d.normalize()); return m
  }
  const ball = (p, r, color, role = 'crate', scale = [1, 1, 1]) => { const m = mesh(new THREE.SphereGeometry(r, 16, 12), color, p, null, role); m.scale.set(...scale); return m }
  // Verkleidungsteil: Seitenansicht als [z, y]-Punkte, Breite w, um x versetzt
  const panel = (pts, w, color, x = 0, role = 'player') => {
    const s = new THREE.Shape(pts.map(p => new THREE.Vector2(...p)))
    const geo = new THREE.ExtrudeGeometry(s, { depth: w, bevelEnabled: true, bevelSize: 0.012, bevelThickness: 0.012, bevelSegments: 2 })
    return mesh(geo.translate(0, 0, -w / 2).rotateY(-Math.PI / 2), color, [x, 0, 0], null, role)
  }
  const wheel = (r, t) => {
    const g = new THREE.Group(), turned = geo => geo.rotateY(Math.PI / 2)
    g.add(mesh(turned(new THREE.TorusGeometry(r - t, t, 10, 32)), BLACK, null, null, 'wheel'), mesh(turned(new THREE.TorusGeometry(r - t * 2, 0.016, 8, 32)), BLUE, null, null, 'player'),
      rod([-0.07, 0, 0], [0.07, 0, 0], 0.045, STEEL), mesh(turned(new THREE.TorusGeometry(0.1, 0.012, 6, 24)), STEEL, [0.08, 0, 0]))
    // Speichen und Stollen als je ein Instanz-Mesh
    const M = new THREE.Matrix4(), R = new THREE.Matrix4()
    const ring = (geo, n, y, color, role, xs) => { const m = new THREE.InstancedMesh(geo, new THREE.MeshBasicMaterial(), n); m.userData.role = role; m.userData.matOpts = { color }; for (let i = 0; i < n; i++) m.setMatrixAt(i, M.makeRotationX(i / n * Math.PI * 2).multiply(R.makeTranslation(xs[i % xs.length], y, 0))); g.add(m) }
    ring(new THREE.BoxGeometry(0.007, r - t * 2, 0.007), 18, (r - t * 2) / 2, STEEL, 'metal', [-0.025, 0.025])
    ring(new THREE.BoxGeometry(0.045, 0.035, 0.04), 48, r, BLACK, 'wheel', [-0.045, 0, 0.045])
    return g
  }
  const wf = wheel(0.35, 0.05), wr = wheel(0.34, 0.062); wr.position.set(0, 0.35, -0.7)
  bike.add(wr,
    // Motor mit Kühlrippen, Rahmen, Schwinge
    box(0.2, 0.22, 0.36, 0x3a3f47, [0, 0.46, 0.02]), rod([-0.14, 0.47, -0.02], [0.14, 0.47, -0.02], 0.1, 0x2a2e35),
    ...[0, 1, 2, 3, 4].map(i => box(0.2, 0.014, 0.2, STEEL, [0, 0.6 + i * 0.035, 0.08], [0.2, 0, 0])), box(0.15, 0.2, 0.15, 0x3a3f47, [0, 0.67, 0.08], [0.2, 0, 0]),
    rod([0, 1.02, 0.36], [0, 0.4, 0.27], 0.028, STEEL), rod([0, 1, 0.34], [0, 0.82, -0.3], 0.03, STEEL), rod([0, 0.84, -0.22], [0, 0.4, -0.22], 0.035, STEEL),
    rod([0, 0.85, -0.26], [0, 0.5, -0.38], 0.04, NEON, 'player'),
    ...[-0.1, 0.1].flatMap(x => [rod([x, 0.42, -0.2], [x, 0.35, -0.72], 0.028, STEEL), rod([x * 1.1, 0.34, -0.08], [x * 2.2, 0.34, -0.08], 0.02, STEEL)]),
    rod([0.1, 0.5, -0.04], [0.1, 0.41, -0.7], 0.009, GOLD), rod([0.1, 0.39, -0.04], [0.1, 0.29, -0.7], 0.009, GOLD),
    // Krümmer und Endtopf
    mesh(new THREE.TubeGeometry(new THREE.CatmullRomCurve3([[0, 0.7, 0.16], [-0.06, 0.66, 0.3], [-0.14, 0.48, 0.22], [-0.16, 0.58, -0.1], [-0.15, 0.74, -0.38]].map(p => new THREE.Vector3(...p))), 28, 0.024, 8), 0xa9793f),
    rod([-0.15, 0.73, -0.36], [-0.15, 0.87, -0.82], 0.05, STEEL, 'metal', 0.058), rod([-0.15, 0.868, -0.81], [-0.15, 0.885, -0.86], 0.052, BLACK, 'wheel', 0.04),
    // Verkleidung: Tank, Kühler-Spoiler, Sitzbank, Seitenteile, Heck
    panel([[0.36, 1.02], [0.3, 0.86], [-0.1, 0.84], [-0.16, 0.96], [0.08, 1.06], [0.28, 1.07]], 0.2, BLUE), rod([0, 1.06, 0.2], [0, 1.1, 0.2], 0.035, BLACK),
    panel([[0.2, 1.05], [-0.15, 0.97], [-0.8, 0.99], [-0.84, 0.94], [-0.2, 0.87], [0.12, 0.96]], 0.15, BLACK, 0, 'crate'),
    ...[-0.13, 0.13].flatMap(x => [
      panel([[0.5, 1.0], [0.46, 0.84], [0.16, 0.6], [0.04, 0.68], [0.0, 0.9], [0.22, 1.02]], 0.035, BLUE, x), panel([[0.44, 0.93], [0.38, 0.83], [0.12, 0.68], [0.1, 0.75]], 0.045, NEON, x),
      panel([[-0.14, 0.9], [-0.2, 0.7], [-0.42, 0.66], [-0.66, 0.9], [-0.62, 0.95]], 0.025, WHITE, x * 0.85)]),
    panel([[-0.5, 0.93], [-0.8, 0.95], [-1.16, 1.05], [-1.17, 1.02], [-0.82, 0.9], [-0.5, 0.88]], 0.17, BLUE))

  bars.position.set(0, 0, 0.42); wf.position.set(0, 0.35, 0.33)
  for (const x of [-0.105, 0.105]) bars.add(rod([x, 0.35, 0.33], [x, 0.74, 0.17], 0.03, BLACK), rod([x, 0.7, 0.187], [x, 1.1, 0.02], 0.025, GOLD), panel([[0.34, 0.36], [0.4, 0.4], [0.24, 0.72], [0.19, 0.7]], 0.02, WHITE, x * 1.3))
  bars.add(wf, box(0.27, 0.035, 0.1, BLACK, [0, 1.07, 0.03]), box(0.26, 0.035, 0.1, BLACK, [0, 0.82, 0.14]),
    // Hoher Kotflügel und Startnummer-Tafel
    panel([[-0.12, 0.8], [0.1, 0.85], [0.4, 0.86], [0.68, 0.77], [0.69, 0.74], [0.4, 0.82], [0.1, 0.81], [-0.12, 0.76]], 0.17, BLUE), panel([[0.12, 0.865], [0.4, 0.875], [0.6, 0.815], [0.4, 0.865]], 0.05, NEON),
    panel([[0.13, 1.16], [0.19, 0.9], [0.17, 0.89], [0.1, 1.15]], 0.2, WHITE),
    // Lenker mit Strebe und Polster
    rod([-0.13, 1.1, 0.02], [0.13, 1.1, 0.02], 0.014, NEON, 'player'), rod([-0.2, 1.19, 0], [0.2, 1.19, 0], 0.011, STEEL), rod([-0.12, 1.195, 0], [0.12, 1.195, 0], 0.032, BLUE, 'crate'))
  // Hände und Tacho als eigene Gruppen: bleiben auch mit einem eigenen Motorrad-Modell sichtbar
  const hands = new THREE.Group(), gauge = new THREE.Group(); bars.add(hands, gauge)
  for (const q of [-1, 1]) {
    bars.add(rod([q * 0.13, 1.1, 0.02], [q * 0.24, 1.2, 0], 0.014, NEON, 'player'), rod([q * 0.24, 1.2, 0], [q * 0.42, 1.21, -0.05], 0.013, NEON, 'player'), rod([q * 0.3, 1.205, -0.02], [q * 0.43, 1.212, -0.052], 0.02, BLACK, 'wheel'),
      rod([q * 0.27, 1.2, 0.03], [q * 0.41, 1.19, 0.05], 0.007, STEEL), rod([q * 0.25, 1.2, 0.02], [q * 0.08, 1.0, 0.1], 0.006, BLACK, 'wheel'))
    // Handschuh mit Fingern, Unterarm
    hands.add(ball([q * 0.36, 1.23, -0.055], 0.052, BLACK, 'crate', [1.1, 0.75, 1]), ...[0, 1, 2, 3].map(i => rod([q * (0.32 + i * 0.027), 1.245, -0.03], [q * (0.32 + i * 0.027), 1.215, 0.015], 0.013, i % 2 ? BLUE : BLACK, 'crate')),
      rod([q * 0.37, 1.225, -0.09], [q * 0.4, 1.23, -0.15], 0.037, NEON, 'crate'), rod([q * 0.4, 1.23, -0.14], [q * 0.48, 1.27, -0.4], 0.04, BLUE, 'crate', 0.055))
  }
  // Handschützer, Startnummern, Bremsen, Kühler, Motorschutz
  const tube = (pts, r, color, role = 'player') => mesh(new THREE.TubeGeometry(new THREE.CatmullRomCurve3(pts.map(p => new THREE.Vector3(...p))), 20, r, 8), color, null, null, role)
  const num = textTex(128, 128, c => { c.fillStyle = '#f2f4f7'; c.fillRect(0, 0, 128, 128); c.fillStyle = '#16181d'; c.font = 'italic 900 112px sans-serif'; c.textAlign = 'center'; c.textBaseline = 'middle'; c.fillText('7', 60, 70) })
  const plate = (w, h, pos, rot) => { const m = mesh(new THREE.PlaneGeometry(w, h), 0xffffff, pos, rot, 'player'); m.userData.matOpts.map = num; return m }
  bars.add(plate(0.17, 0.2, [0, 1.02, 0.187], [-0.23, 0, 0]), mesh(new THREE.CylinderGeometry(0.13, 0.13, 0.008, 28).rotateZ(Math.PI / 2), STEEL, [-0.075, 0.35, 0.33]), box(0.04, 0.1, 0.07, NEON, [-0.085, 0.42, 0.24], null, 'player'))
  for (const q of [-1, 1]) {
    bars.add(tube([[q * 0.22, 1.2, 0.03], [q * 0.28, 1.2, 0.1], [q * 0.38, 1.2, 0.1], [q * 0.46, 1.21, 0.02], [q * 0.45, 1.212, -0.05]], 0.016, BLACK), tube([[q * 0.26, 1.23, 0.1], [q * 0.34, 1.235, 0.125], [q * 0.43, 1.23, 0.075]], 0.026, BLUE), tube([[q * 0.27, 1.19, 0.105], [q * 0.34, 1.19, 0.13], [q * 0.43, 1.19, 0.08]], 0.02, NEON))
    bike.add(plate(0.17, 0.15, [q * 0.139, 0.82, -0.43], [0, q * Math.PI / 2, 0]), box(0.07, 0.26, 0.12, 0x23272e, [q * 0.11, 0.78, 0.3], [-0.2, 0, 0]), ...[0, 1, 2, 3].map(i => box(0.075, 0.008, 0.125, STEEL, [q * 0.11, 0.69 + i * 0.055, 0.315 - i * 0.011], [-0.2, 0, 0])))
  }
  bike.add(panel([[0.33, 0.5], [0.28, 0.33], [-0.12, 0.28], [-0.14, 0.31], [0.24, 0.37], [0.3, 0.51]], 0.22, BLACK, 0, 'wheel'))
  // Digital-Tacho am Lenker
  const dc = document.createElement('canvas'); dc.width = 192; dc.height = 96
  const dg = dc.getContext('2d'), dt = new THREE.CanvasTexture(dc); dt.colorSpace = THREE.SRGBColorSpace
  const screen = new THREE.Mesh(new THREE.PlaneGeometry(0.13, 0.065), new THREE.MeshBasicMaterial({ map: dt }))
  screen.position.set(0, 1.262, 0.045); screen.rotation.set(0.75, Math.PI, 0)
  gauge.add(box(0.15, 0.085, 0.02, BLACK, [0, 1.253, 0.056], [0.75, 0, 0], 'wheel'), screen)
  let shown = -1
  const dash = (kmh, gas) => {
    const key = kmh * 100 + Math.round(gas * 10); if (key === shown) return; shown = key
    dg.fillStyle = '#0b1220'; dg.fillRect(0, 0, 192, 96); dg.fillStyle = '#d8f21d'; dg.font = '900 62px sans-serif'; dg.textAlign = 'right'; dg.textBaseline = 'alphabetic'; dg.fillText(kmh, 132, 62)
    dg.font = '700 20px sans-serif'; dg.fillText('km/h', 186, 62); dg.fillStyle = gas > 0.95 ? '#ff4d2e' : '#37a7ff'; dg.fillRect(8, 76, 176 * gas, 12); dt.needsUpdate = true
  }
  bike.add(bars)

  rider.add(rod([0, 1.04, -0.36], [0, 1.52, -0.16], 0.15, BLUE, 'crate', 0.2), ball([0, 1.52, -0.15], 0.2, BLUE, 'crate', [1.05, 0.6, 0.8]), rod([0, 1.22, -0.29], [0, 1.3, -0.255], 0.18, NEON, 'crate', 0.186),
    ball([0, 1.79, -0.06], 0.165, WHITE, 'player', [0.92, 1, 1.12]), ball([0, 1.69, 0.08], 0.09, WHITE, 'player', [1, 0.7, 1.2]), ball([0, 1.79, 0.055], 0.11, BLACK, 'glass', [1.05, 0.62, 0.75]),
    panel([[-0.02, 1.94], [0.22, 1.95], [0.22, 1.935], [0.04, 1.89]], 0.2, BLUE))
  for (const q of [-1, 1]) rider.add(rod([q * 0.2, 1.52, -0.14], [q * 0.46, 1.34, 0.02], 0.065, BLUE, 'crate', 0.052),
    rod([q * 0.1, 1.04, -0.36], [q * 0.2, 0.86, 0.04], 0.095, WHITE, 'crate', 0.07), ball([q * 0.2, 0.86, 0.04], 0.075, NEON, 'crate'),
    rod([q * 0.2, 0.86, 0.04], [q * 0.19, 0.42, -0.1], 0.07, BLACK, 'crate', 0.06), box(0.1, 0.08, 0.27, BLACK, [q * 0.19, 0.4, -0.04], null, 'wheel'))
  bike.add(rider)
  return { bike, bars, rider, wf, wr, dash, hands, gauge, seat: 0 }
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
  const B = spec.bike, T = buildTrack(design(spec.track, B)), rnd = seeded(7)
  const ctx = { scene, renderer, lights: [] }, fx = createFx(scene), root = new THREE.Group(); scene.add(root)
  const cams = spec.camera; let camIndex = 0, style = spec.style, quality = spec.quality, inp = {}
  const g = { score: 0, combo: 1, over: false, paused: false, fx, rnd, text: spec.text || {}, toast: (t, ms = 1400) => hud.toast(t, ms), enemies: () => [] }
  const call = (n, ...a) => { try { spec.on?.[n]?.(g, ...a) } catch (e) { console.error('Hook', n, e) } }

  // ---------- Landschaft ----------
  const grain = textTex(256, 256, c => {
    c.fillStyle = '#e8e8e8'; c.fillRect(0, 0, 256, 256)
    for (let i = 0; i < 5000; i++) { const v = 150 + Math.floor(rnd() * 105), s = 1 + rnd() * 3; c.fillStyle = `rgba(${v},${v},${v},.55)`; c.fillRect(rnd() * 256, rnd() * 256, s, s) }
    // Klumpen mit Licht- und Schattenseite, über den Rand hinaus gezeichnet, damit die Kachel nahtlos bleibt
    for (let i = 0; i < 260; i++) {
      const x = rnd() * 256, y = rnd() * 256, r = 1.5 + rnd() * 4
      for (const ox of [-256, 0, 256]) for (const oy of [-256, 0, 256]) {
        c.fillStyle = 'rgba(95,95,95,.5)'; c.beginPath(); c.arc(x + ox + r * 0.35, y + oy + r * 0.35, r, 0, 7); c.fill()
        c.fillStyle = 'rgba(245,245,245,.6)'; c.beginPath(); c.arc(x + ox, y + oy, r * 0.8, 0, 7); c.fill()
      }
    }
  })
  grain.wrapS = grain.wrapT = THREE.RepeatWrapping; grain.anisotropy = 8
  const chunks = [], CH = 60
  for (let cz = 0; cz < T.nz - 1; cz += CH) for (let cx = 0; cx < T.nx - 1; cx += CH) {
    const w = Math.min(CH, T.nx - 1 - cx), l = Math.min(CH, T.nz - 1 - cz), P = [], Nn = [], UV = [], cells = [], I = []
    // Fern der Strecke reicht ein grobes Netz: spart bei der großen Karte den Großteil der Dreiecke
    let close = false
    for (let j = 0; j <= l && !close; j++) for (let i = 0; i <= w; i++) if (T.lat[(cz + j) * T.nx + cx + i] < 900) { close = true; break }
    const st = close ? 1 : 4, steps = n => { const a = []; for (let i = 0; i < n; i += st) a.push(i); a.push(n); return a }, xs = steps(w), zs = steps(l)
    for (const [jj, j] of zs.entries()) for (const [ii, i] of xs.entries()) {
      const X = cx + i + T.x0, Z = cz + j + T.z0, gx = T.height(X - 1, Z) - T.height(X + 1, Z), gz = T.height(X, Z - 1) - T.height(X, Z + 1), q = Math.hypot(gx, 2, gz)
      const c = (cz + j) * T.nx + cx + i
      P.push(X, T.H[c], Z); UV.push((cx + i) / 5, (cz + j) / 5);Nn.push(gx / q, 2 / q, gz / q); cells.push(c)
      if (i < w && j < l) { const a = jj * xs.length + ii, b = a + xs.length; I.push(a, b, a + 1, a + 1, b, b + 1) }
    }
    const geo = new THREE.BufferGeometry()
    geo.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); geo.setAttribute('normal', new THREE.Float32BufferAttribute(Nn, 3))
    geo.setAttribute('uv', new THREE.Float32BufferAttribute(UV, 2))
    geo.setAttribute('color',new THREE.Float32BufferAttribute(new Float32Array(P.length), 3)); geo.setIndex(I)
    const m = mesh(geo, 0xffffff, null, null, 'rock'); m.userData.matOpts = { color: 0xffffff, vertexColors: true, map: grain, bump: grain, bumpScale: 1.4 }; m.userData.castShadow = false
    root.add(m); chunks.push({ geo, cells })
  }
  // Zwei Bergketten am Horizont, wandern mit der Kamera mit (also immer gleich weit weg)
  const hills = [[500, 22, 34, 3], [560, 46, 52, 8]].map(([r, base, amp, seed]) => {
    const P = [], I = [], n = 180
    for (let i = 0; i <= n; i++) {
      const a = i / n * Math.PI * 2, q = Math.sin(a * 5 + seed) * 0.4 + Math.sin(a * 11 + seed * 2) * 0.3 + Math.sin(a * 23 + seed * 3) * 0.18 + Math.sin(a * 47 + seed) * 0.12
      P.push(Math.cos(a) * r, -80, Math.sin(a) * r, Math.cos(a) * r, base + amp * (0.5 + 0.5 * q), Math.sin(a) * r)
      if (i < n) { const k = i * 2; I.push(k, k + 1, k + 2, k + 2, k + 1, k + 3) }
    }
    const geo = new THREE.BufferGeometry(); geo.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); geo.setIndex(I)
    const m = new THREE.Mesh(geo, new THREE.MeshBasicMaterial({ side: THREE.DoubleSide, fog: false })); m.frustumCulled = false; root.add(m); return m
  })
  function paint() {
    const pal = COLORS[style] || COLORS.toon, a = new THREE.Color(pal.grass), b = new THREE.Color(pal.dirt), dry = new THREE.Color(pal.dry), c = new THREE.Color()
    hills.forEach((m, i) => m.material.color.set(pal.hills[i]))
    // Erde: festgefahrene Fahrspur dunkel, loser Rand hell; Rampen dunkler, Kante und Landehang hell – so liest man Sprünge früher
    const tone = k => {
      const l = T.lat[k]; if (l > T.W + 1) return 1
      let v = l > 1 && l < 2.2 ? 0.8 : l <= 1 ? 0.9 : l > T.W - 1.6 ? 1.1 : 1
      const s = T.pts[T.near[k]].s, f = T.featAt(s)
      if (f?.type === 'double') { const u = s - f.s; v *= u > f.up - 1.2 && u < f.up + 0.6 ? 1.3 : u < f.up ? 0.88 : u > f.up + f.gap ? 1.1 : 1 }
      return v
    }
    for (const ch of chunks) {
      const at = ch.geo.attributes.color
      ch.cells.forEach((k, i) => {
        const rut = tone(k), X = k % T.nx, Z = Math.floor(k / T.nx)
        c.copy(a).lerp(dry, clamp(0.3 + 0.35 * Math.sin(X * 0.045 + Math.sin(Z * 0.03) * 2.5) + 0.2 * Math.sin(Z * 0.12 + X * 0.07), 0, 0.8)).lerp(b, T.dirt[k])
        // große Flecken: feuchte und trockene Erde, sattes und helles Gras
        const patch = 1 + 0.1 * Math.sin(X * 0.13 + Math.sin(Z * 0.09) * 2) * Math.sin(Z * 0.11 + 1) + 0.06 * Math.sin(X * 0.37 + Z * 0.29)
        c.multiplyScalar(patch * rut * (0.92 + ((k * 7919) % 97) / 97 * 0.16)); at.setXYZ(i, c.r, c.g, c.b)
      })
      at.needsUpdate = true
    }
  }

  // ---------- Deko ----------
  const M = new THREE.Matrix4(), V = new THREE.Vector3(), Q = new THREE.Quaternion(), S = new THREE.Vector3(), UP = new THREE.Vector3(0, 1, 0)
  function instanced(geo, color, role, list) {
    const m = new THREE.InstancedMesh(geo, new THREE.MeshBasicMaterial(), list.length)
    m.userData.role = role; if (color != null) m.userData.matOpts = { color }; m.frustumCulled = false
    const tint = new THREE.Color()
    list.forEach((t, i) => {
      m.setMatrixAt(i, M.compose(V.set(t.x, t.y, t.z), Q.setFromAxisAngle(UP, t.r || 0), S.setScalar(t.s || 1)))
      if (t.c) m.setColorAt(i, tint.setRGB(t.c, t.c, t.c * 0.92))
    })
    root.add(m); return m
  }
  // Zufallspunkte, deren Abstand zur Streckenmitte zwischen a und b liegt
  const scatter = (n, a, b, make) => {
    const out = []
    for (let k = 0; k < n * 12 && out.length < n; k++) {
      const p = T.pts[Math.floor(rnd() * T.N)], d = (rnd() < 0.5 ? -1 : 1) * (a + rnd() * (b - a)), x = p.x + Math.cos(p.yaw) * d, z = p.z - Math.sin(p.yaw) * d, l = T.lat[T.cell(x, z)]
      if (l >= a - 0.5) out.push({ x, z, y: T.height(x, z), r: rnd() * 6.3, c: 0.75 + rnd() * 0.45, ...make() })
    }
    return out
  }
  const trees = []
  for (let k = 0; k < 5000 && trees.length < 420; k++) {
    const x = T.x0 + 6 + rnd() * (T.nx - 12), z = T.z0 + 6 + rnd() * (T.nz - 12)
    if (T.lat[T.cell(x, z)] > 17) trees.push({ x, z, y: T.height(x, z) - 0.1, s: 0.9 + rnd() * 1.2, r: rnd() * 6.3, c: 0.75 + rnd() * 0.5 })
  }
  instanced(new THREE.CylinderGeometry(0.14, 0.28, 2.6, 8).translate(0, 1.3, 0), null, 'trunk', trees)
  // Nadelbäume aus vier Etagen, Laubbäume aus drei Kronen-Ballen
  const firs = trees.filter((_, i) => i % 3), leafy = trees.filter((_, i) => !(i % 3))
  for (const [r, h, y] of [[1.7, 2, 2.2], [1.4, 1.9, 3.2], [1.05, 1.7, 4.2], [0.65, 1.5, 5.1]]) instanced(new THREE.ConeGeometry(r, h, 10).translate(0, y, 0), null, 'tree', firs)
  for (const [r, x, y, z] of [[1.5, 0, 3.6, 0], [1.1, 0.9, 3.1, 0.4], [1.05, -0.8, 3.2, -0.5]]) instanced(new THREE.IcosahedronGeometry(r, 2).scale(1, 0.85, 1).translate(x, y, z), 0x587a34, 'tree', leafy)
  // Grasbüschel, Steine, Erdklumpen, Strohballen: Kleinkram macht Tempo spürbar
  const detail = []
  {
    const P = [], Nn = []
    for (let i = 0; i < 5; i++) {
      const a = i * 1.26, x = Math.cos(a) * 0.12, z = Math.sin(a) * 0.12, w = 0.035, dx = -Math.sin(a) * w, dz = Math.cos(a) * w, tip = [x * 2.6, 0.32 + (i % 3) * 0.1, z * 2.6]
      const l = [x - dx, 0, z - dz], r = [x + dx, 0, z + dz]
      P.push(...l, ...r, ...tip, ...r, ...l, ...tip); for (let n = 0; n < 6; n++) Nn.push(0, 1, 0)
    }
    const geo = new THREE.BufferGeometry(); geo.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); geo.setAttribute('normal', new THREE.Float32BufferAttribute(Nn, 3))
    detail.push(instanced(geo, 0x6f8f42, 'tree', scatter(11000, T.W + 2.5, T.W + 13, () => ({ s: 0.7 + rnd() }))))
    detail.push(instanced(new THREE.DodecahedronGeometry(0.1), 0x5d4330, 'rock', scatter(3200, 2.4, T.W + 2, () => ({ s: 0.3 + rnd() * 1.1 }))))
    instanced(new THREE.DodecahedronGeometry(0.7, 1).scale(1.2, 0.7, 1), null, 'rock', scatter(200, T.W + 5, T.W + 16, () => ({ s: 0.4 + rnd() * 1.3 })))
    for (const m of detail) m.userData.castShadow = false
    const hay = []
    T.pts.forEach((p, i) => { if (p.k && i % 4 === 0) { const d = -Math.sign(p.k) * (T.W + 1.9), x = p.x + Math.cos(p.yaw) * d, z = p.z - Math.sin(p.yaw) * d; hay.push({ x, z, y: T.height(x, z) + 0.3, r: p.yaw, c: 0.85 + rnd() * 0.25 }) } })
    instanced(new THREE.BoxGeometry(0.85, 0.8, 1.9), 0xd2ab52, 'crate', hay)
  }
  const showDetail = () => { for (const m of detail) m.visible = quality !== 'low' }
  // Heißluftballons am Himmel
  const balloons = []
  for (let i = 0; i < 5; i++) {
    const p = T.at(T.L * (i + 0.5) / 5), b = new THREE.Group(), col = [0xe63946, 0xffb703, 0x2a9df4, 0x8ac926, 0xff6b9d][i]
    b.add(mesh(new THREE.SphereGeometry(6, 20, 14), col, [0, 9, 0], null, 'crate'), mesh(new THREE.CylinderGeometry(5.1, 1.2, 5, 20, 1, true), 0xffffff, [0, 3.6, 0], null, 'crate'), box(1.6, 1.2, 1.6, 0x8a5a2b, [0, -1.6, 0], null, 'crate'))
    for (const x of [-0.7, 0.7]) for (const z of [-0.7, 0.7]) b.add(box(0.05, 2.4, 0.05, 0x333333, [x, 0.1, z]))
    b.position.set(p.x + Math.cos(p.yaw) * (i % 2 ? 35 : -35), 34 + rnd() * 18, p.z - Math.sin(p.yaw) * (i % 2 ? 35 : -35)); root.add(b); balloons.push({ b, y: b.position.y })
  }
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
    if (f.v0) { // Tempo-Tafel am Rand: rot = Vollgas-Sprung
      const p = side(f.s - 12, -(T.W + 2.2)), grp = new THREE.Group(); grp.position.set(p.x, p.y, p.z); grp.rotation.y = p.yaw
      const tex = textTex(256, 160, (c, w, h) => { c.fillStyle = f.gas ? '#d62828' : '#1747c9'; c.fillRect(0, 0, w, h); c.fillStyle = '#fff'; c.textAlign = 'center'; c.font = '900 92px sans-serif'; c.fillText(Math.round((f.min || f.v0) * 3.6) + '+', w / 2, 92); c.font = '700 36px sans-serif'; c.fillText('km/h', w / 2, 140) })
      const b = new THREE.Mesh(new THREE.PlaneGeometry(2.2, 1.4), new THREE.MeshBasicMaterial({ map: tex })); b.position.y = 2.2; b.rotation.y = Math.PI
      grp.add(b, box(0.1, 2.6, 0.1, 0x30343c, [0, 1.2, 0.06])); root.add(grp)
    }
    if (f.type !== 'double') continue
    // Markierungen: rot = Absprungkante, gelb = ab hier beginnt der Landehang
    for (const [s, col] of [[f.s + f.up - 0.6, 0xe63946], [f.s + f.up + f.gap + 0.4, 0xffd60a]]) for (const d of [-1, 1]) { const p = side(s, d * (T.W - 0.6)); root.add(box(1.2, 0.5, 0.25, col, [p.x, p.y + 0.15, p.z], [0, p.yaw, 0])) }
    for (let i = 0; i < (f.bus || 0); i++) {
      const p = side(f.s + f.up + 4 + i * 4, 0), bus = new THREE.Group(); bus.position.set(p.x, T.base[T.near[T.cell(p.x, p.z)]], p.z); bus.rotation.y = p.yaw
      bus.add(box(11.4, 2.5, 2.7, i % 2 ? 0x2a9df4 : 0xffc21a, [0, 1.6, 0]))
      for (const z of [-1.37, 1.37]) { bus.add(box(10, 0.75, 0.04, 0x223344, [0, 2.1, z])); for (const x of [-3.8, 3.8]) bus.add(mesh(new THREE.CylinderGeometry(0.5, 0.5, 0.1, 14), 0x22223b, [x, 0.5, z], [Math.PI / 2, 0, 0])) }
      root.add(bus)
    }
    for (let i = 0; i < (f.cows || 0); i++) { const p = side(f.s + f.up + 4 + i * 4, (i % 2 ? 1 : -1) * (1.5 + rnd() * 2.5)), c = buildCow(); c.position.set(p.x, p.y, p.z); c.rotation.y = rnd() * 6; root.add(c); cows.push(c) }
    if (f.ring) {
      // Ring dort, wo man bei gutem Tempo den höchsten Punkt erreicht
      const a = f.theta, v = f.vLip * 0.97, t = v * Math.sin(a) / B.gravity, p = side(f.s + f.up + v * Math.cos(a) * t, 0), lip = side(f.s + f.up - 1, 0)
      const m = new THREE.Mesh(new THREE.TorusGeometry(3, 0.2, 8, 32), new THREE.MeshBasicMaterial({ color: 0xffd60a })); m.position.set(p.x, lip.y + 1.2 + v * Math.sin(a) * t / 2, p.z); m.rotation.y = p.yaw; root.add(m); rings.push(m)
    }
    for (let i = 0; i < 16; i++) { const p = side(f.s + f.up + rnd() * f.gap, (i % 2 ? 1 : -1) * (T.W + 6 + rnd() * 5)); fans.push({ ...p, ph: rnd() * 6 }) }
  }
  // Tribünen links und rechts der Startgeraden
  {
    const p = side(18, 0), grp = new THREE.Group(); grp.position.set(p.x, p.y, p.z); grp.rotation.y = p.yaw; root.add(grp)
    for (const d of [-1, 1]) {
      for (let j = 0; j < 4; j++) {
        const h = 0.6 + j * 0.6, off = T.W + 4.5 + j * 1.3
        grp.add(box(1.3, h + 2, 22, j % 2 ? 0x8f969f : 0xa9b0b8, [d * off, h / 2 - 1, 0], null, 'crate'))
        for (let i = 0; i < 11; i++) fans.push({ ...side(18 + (i - 5) * 1.9 + rnd() * 0.8, d * off), y: p.y + h, ph: rnd() * 6 })
      }
      for (const z of [-10.6, 0, 10.6]) grp.add(box(0.18, 7.4, 0.18, 0x30343c, [d * (T.W + 9.3), 2.7, z]))
      grp.add(box(6.6, 0.16, 23, 0x1747c9, [d * (T.W + 6.5), 6.4, 0], [0, 0, d * 0.08], 'crate'), box(0.12, 0.8, 22, 0xe63946, [d * (T.W + 3.75), 0.4, 0], null, 'crate'))
    }
  }
  // Wehende Fahnen an Start und Absprüngen
  const flags = [[], []]
  for (const f of T.feats) if (f.type === 'double' || f.type === 'start') for (const d of [-1, 1]) for (const o of [0, 4]) flags[o ? 1 : 0].push(side(f.s + (f.up || 0) - 2 - o, d * (T.W + 2.6)))
  instanced(new THREE.CylinderGeometry(0.03, 0.04, 4, 6).translate(0, 2, 0), 0xdfe3e8, 'metal', flags.flat())
  const cloth = flags.map((l, i) => instanced(new THREE.BoxGeometry(0.75, 2.5, 0.03).translate(0.4, 2.65, 0), i ? 0x1747c9 : 0xffc21a, 'crate', l))
  const fanMesh = instanced(new THREE.CapsuleGeometry(0.3, 0.9, 3, 8).translate(0, 0.75, 0), 0xffffff, 'crate', fans)
  fans.forEach((_, i) => fanMesh.setColorAt(i, new THREE.Color().setHSL(rnd(), 0.8, 0.6)))
  const fanHeads = instanced(new THREE.SphereGeometry(0.2, 10, 8).translate(0, 1.72, 0), 0xd9a47e, 'crate', fans)
  let cheer = 0
  const ovation = t => { if (cheer <= 0) audio.play('cheer'); cheer = Math.max(cheer, t) }

  // Reifenspur: Band aus Vierecken hinter dem Hinterrad, die ältesten werden überschrieben
  const TR = 600, trPos = new THREE.BufferAttribute(new Float32Array(TR * 12), 3)
  {
    const geo = new THREE.BufferGeometry(), I = []; for (let i = 0; i < TR; i++) { const k = i * 4; I.push(k, k + 2, k + 1, k + 1, k + 2, k + 3) }
    trPos.setUsage(THREE.DynamicDrawUsage); geo.setAttribute('position', trPos); geo.setIndex(I)
    const m = new THREE.Mesh(geo, new THREE.MeshBasicMaterial({ color: 0x1d130c, transparent: true, opacity: 0.4, depthWrite: false, side: THREE.DoubleSide, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2 }))
    m.frustumCulled = false; root.add(m)
  }
  let trI = 0, trLast = null
  function track() {
    if (!b.ground || b.crash) { trLast = null; return }
    const x = b.x - Math.sin(b.yaw) * 0.7, z = b.z - Math.cos(b.yaw) * 0.7
    const gone = trLast ? Math.hypot(x - trLast.x, z - trLast.z) : 0
    if (trLast && gone < 0.6) return
    if (gone > 3) trLast = null // zurückgesetzt: keine Spur quer über die Karte
    const c = Math.cos(b.yaw) * 0.08, s = Math.sin(b.yaw) * 0.08, y = H(x, z) + 0.045, now = { x, z, e: [x - c, y, z + s, x + c, y, z - s] }
    if (trLast) { trPos.array.set(trLast.e, trI * 12); trPos.array.set(now.e, trI * 12 + 6); trPos.needsUpdate = true; trI = (trI + 1) % TR }
    trLast = now
  }

  // Geist: fährt die schnellste aufgezeichnete Runde nach (10 Punkte pro Sekunde)
  const GHOST = 'dreckflug-ghost-8', ghostMat = new THREE.MeshBasicMaterial({ color: 0x7fd4ff, transparent: true, opacity: 0, depthWrite: false }), ghostGrp = new THREE.Group()
  for (const [geo, x, y, z] of [[new THREE.TorusGeometry(0.29, 0.06, 8, 24).rotateY(Math.PI / 2), 0, 0.35, 0.75], [new THREE.TorusGeometry(0.29, 0.06, 8, 24).rotateY(Math.PI / 2), 0, 0.35, -0.7], [new THREE.BoxGeometry(0.22, 0.35, 1.3), 0, 0.82, -0.1], [new THREE.CapsuleGeometry(0.19, 0.5, 4, 10), 0, 1.35, -0.2], [new THREE.SphereGeometry(0.17, 14, 10), 0, 1.85, -0.08]]) {
    const m = new THREE.Mesh(geo, ghostMat); m.position.set(x, y, z); ghostGrp.add(m)
  }
  ghostGrp.visible = false; root.add(ghostGrp)
  let ghost = null, rec = [], recN = 0, splits = [], lapOk = true, far = 0
  try { const q = JSON.parse(localStorage.getItem(GHOST)); if (q?.t > 0 && Array.isArray(q.r) && Array.isArray(q.sp)) ghost = q } catch { }
  function showGhost() {
    const i = Math.floor(lapT * 10), f = lapT * 10 - i, r = ghost?.r, k = i * 5
    ghostGrp.visible = !!(spec.extras?.ghost && r && lapOk && k + 9 < r.length); if (!ghostGrp.visible) return
    const mix = j => r[k + j] + (r[k + 5 + j] - r[k + j]) * f, turn = j => r[k + j] + wrap(r[k + 5 + j] - r[k + j]) * f
    ghostGrp.position.set(mix(0), mix(1), mix(2)); ghostGrp.rotation.set(-turn(4), turn(3), 0, 'YXZ')
    ghostMat.opacity = 0.5 * smooth(3, 11, ghostGrp.position.distanceTo(camera.position)) // dicht vor der Kamera ausblenden
  }
  // Medaillen: Zielzeit aus Streckenlänge und nötigem Durchschnittstempo
  const ICONS = ['🥇', '🥈', '🥉'], goals = (spec.medals || []).map(v => T.L / v)

  // Weiche Staubwolken (feste Anzahl, wird wiederverwendet)
  const soft = textTex(64, 64, c => { const r = c.createRadialGradient(32, 32, 0, 32, 32, 32); r.addColorStop(0, 'rgba(255,255,255,.8)'); r.addColorStop(0.5, 'rgba(255,255,255,.3)'); r.addColorStop(1, 'rgba(255,255,255,0)'); c.fillStyle = r; c.fillRect(0, 0, 64, 64) })
  const puffs = Array.from({ length: 70 }, () => { const m = new THREE.Sprite(new THREE.SpriteMaterial({ map: soft, transparent: true, depthWrite: false, opacity: 0 })); m.visible = false; root.add(m); return { m, t: 1, life: 1, vx: 0, vy: 0, vz: 0, s: 1 } })
  let puffI = 0
  function puff(x, y, z, s, vx, vz) {
    const p = puffs[puffI++ % puffs.length], r = () => Math.random() - 0.5
    p.m.material.color.set((COLORS[style] || COLORS.toon).dirt).lerp(WHITE, 0.3); p.m.position.set(x + r() * 0.5, y + 0.2, z + r() * 0.5); p.m.visible = true
    p.t = 0; p.life = 0.8 + Math.random() * 0.7; p.s = s * (0.7 + Math.random() * 0.6); p.vx = vx + r() * 2; p.vy = 0.6 + Math.random(); p.vz = vz + r() * 2
  }
  function stepPuffs(dt) {
    for (const p of puffs) {
      if (!p.m.visible) continue
      p.t += dt; const q = p.t / p.life
      if (q >= 1) { p.m.visible = false; continue }
      p.m.position.x += p.vx * dt; p.m.position.y += p.vy * dt; p.m.position.z += p.vz * dt
      p.m.scale.setScalar(p.s * (0.5 + q * 2)); p.m.material.opacity = 0.45 * (1 - q) * Math.min(1, q * 8)
    }
  }

  // ---------- Motorrad ----------
  const model = buildBike(); root.add(model.bike)
  const b = { x: 0, y: 0, z: 0, vx: 0, vy: 0, vz: 0, yaw: 0, pitch: 0, pv: 0, yv: 0, speed: 0, steer: 0, lean: 0, ground: true, crash: 0, trick: 0, hd: 0, gp: 0, sus: 0, sv: 0 } // hd = Fahrtrichtung, sus = Federweg
  let air = null, rider = null, lapT = 0, lap = 1, cp = 0, comboT = 0, best = null, clock = 0, mooT = 0
  try { best = +localStorage.getItem('dreckflug-best-8') || null } catch { }
  const H = T.height
  const slope = (x, z, yaw, d0, d1) => Math.atan((H(x + Math.sin(yaw) * d1, z + Math.cos(yaw) * d1) - H(x + Math.sin(yaw) * d0, z + Math.cos(yaw) * d0)) / (d1 - d0))

  function place(s, speed) {
    const p = T.at(s); Object.assign(b, { x: p.x, z: p.z, y: H(p.x, p.z), yaw: p.yaw, pv: 0, yv: 0, speed, ground: true, crash: 0, trick: 0, vx: 0, vy: 0, vz: 0, hd: p.yaw, hv: speed, sus: 0, sv: 0, gas: speed ? B.cruise : 0, brk: 0, wh: 0, n: 1, side: 0 })
    b.gp = b.pitch = slope(b.x, b.z, b.yaw, -0.7, 0.7); air = null; rider = null
  }
  let lastS = 0
  function respawn() {
    // Direkt vor dem verpatzten (oder nächsten) Sprung einsetzen, mit genau dem Tempo, das er braucht
    const jumps = T.feats.filter(f => f.v0), cur = jumps.findLast(f => f.s <= lastS), next = jumps.find(f => f.s > lastS)
    const t = cur && lastS < cur.end + 2 ? cur : next && next.s - lastS < 30 ? next : null
    if (t) place(t.s - Math.min(t.run, 22) + 1, t.v0); else place(lastS - 4, spec.track.cornerSpeed)
  }
  function crash(why) {
    if (b.crash) return
    b.crash = 2.1; g.combo = 1; comboT = 0; air = null
    if (b.ground) { b.vx = Math.sin(b.yaw) * b.speed; b.vz = Math.cos(b.yaw) * b.speed; b.vy = 2 }
    rider = { x: b.x, y: b.y + 1.3, z: b.z, vx: b.vx * 0.75, vy: Math.abs(b.vy) * 0.4 + 6, vz: b.vz * 0.75, rot: 0 }
    b.vx *= 0.4; b.vz *= 0.4; b.vy = 4
    audio.play('crash'); audio.play('boing'); fx.shake(0.7); fx.slowmo(0.35); dust(25); call('crash', why)
  }
  const dust = (n, o = {}) => { for (let i = 0; i < Math.min(8, Math.ceil(n / 2)); i++) puff(b.x - Math.sin(b.yaw) * 0.8, b.y, b.z - Math.cos(b.yaw) * 0.8, n > 5 ? 1.3 : 0.8, b.vx * 0.2, b.vz * 0.2); clods(Math.max(1, Math.round(n / 3)), { size: 0.09, ...o }) }
  const clods = (n, o = {}) => fx.spawn(new THREE.Vector3(b.x - Math.sin(b.yaw) * 0.8, b.y + 0.15, b.z - Math.cos(b.yaw) * 0.8), { n, color: (COLORS[style] || COLORS.toon).dirt, speed: 3, size: 0.22, life: 0.6, up: 2, glow: false, ...o })
  // Beim Abheben dreht das Motorrad so weiter, wie die Flugbahn sich krümmt
  const arcRate = () => { const h = Math.hypot(b.vx, b.vz), v2 = h * h + b.vy * b.vy; return v2 > 9 ? -B.gravity * h / v2 : 0 }
  function takeoff() {
    // Flammen an der Kante der Vollgas-Sprünge
    const f = T.feats.find(f => f.gas && Math.abs(lastS - f.s - f.up) < 3)
    if (f) { for (const d of [-1, 1]) { const p = side(f.s + f.up, d * (T.W + 1)); fx.spawn(new THREE.Vector3(p.x, p.y + 0.5, p.z), { n: 26, color: 0xff7b00, speed: 2.5, size: 0.4, life: 0.8, up: 8 }) } audio.play('turbo'); ovation(2) }
    b.ground = false; b.pv = arcRate(); b.yv = 0; air = { x: b.x, z: b.z, t: 0, pitch: 0, yaw: 0, trick: 0, whip: 0, armP: !(inp.throttle > 0), armY: !inp.steer } }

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
    if (impact > 20) return crash('crash')
    b.ground = true; b.y = H(b.x, b.z); b.gp = gs; b.pv *= 0.4; b.yv = 0; b.n = 1.6; b.speed = sp; b.hd = hv > 2 ? hd : b.yaw; b.sv += impact * 0.5; air = null
    b.hv = sp * Math.cos(gs); b.vy = sp * Math.sin(gs)
    if (a.t < 0.35) return
    const q = bad < 0.24 && impact < 7.5 ? 2 : bad < 0.55 && impact < 13 ? 1 : 0
    b.speed *= [0.86, 0.98, 1][q]; dust(6 + impact); fx.shake(q ? 0.15 : 0.5)
    audio.play(q ? 'land' : 'hard'); if (q === 2) audio.play('perfect')
    const flips = Math.floor((Math.abs(a.pitch) + 0.9) / (2 * Math.PI)), spins = Math.floor((Math.abs(a.yaw) + 0.7) / (2 * Math.PI)), names = []
    if (flips) names.push((flips > 1 ? flips + '× ' : '') + (a.pitch > 0 ? 'BACKFLIP' : 'FRONTFLIP'))
    if (spins) names.push(spins * 360 + 'er'); else if (a.whip > 0.45) names.push('WHIP')
    if (a.trick > 0.3) names.push(b.side ? 'NAC-NAC' : 'SUPERMAN')
    let pts = a.t * 100 + flips * 1000 + spins * 800 + (a.whip > 0.45 && !spins ? 300 : 0) + a.trick * 600
    if (a.t > 0.7 || names.length) {
      pts = Math.round(pts * [0.5, 1, 1.5][q] * g.combo / 10) * 10; g.score += pts
      const dist = Math.hypot(b.x - a.x, b.z - a.z); hud.pop(`+${pts} · ${Math.round(dist)} m`)
      if (dist > far + 0.5) { if (far > 0 && dist > 15) hud.pop('WEITESTER SPRUNG!'); far = dist }
      if (q) { g.combo = Math.min(8, g.combo + 1); comboT = 9 } else g.combo = 1
      const name = names.join(' + ')
      if (name || q === 2) g.toast((name || 'PERFEKT') + (name && q === 2 ? ' · PERFEKT!' : '!'), 1400)
      if (flips || spins || a.t > 1.6) ovation(2.5)
      call('jump', { air: a.t, dist, flips, spins, name, quality: q, points: pts })
    }
    if (!q) call('hard')
    const f = T.feats.find(f => f.bus && lastS > f.s + f.up && lastS < f.s + f.up + f.gap); if (f) call('bus')
  }

  function step(dt) {
    if (g.paused) return
    clock += dt; lapT += dt; cheer = Math.max(0, cheer - dt); mooT -= dt
    if (recN++ % 6 === 0 && rec.length < 30000) for (const v of [b.x, b.y, b.z, b.yaw, b.pitch]) rec.push(Math.round(v * 100) / 100)
    track()
    b.sv += (((b.ground ? 0.03 : -0.07) - b.sus) * 180 - b.sv * 14) * dt; // in der Luft federn die Räder aus
 b.sus = clamp(b.sus + b.sv * dt, -0.08, 0.3) // Feder + Dämpfer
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
    // Gas und Bremse wandern weich: kurz antippen = dosieren. Normales Gas ist Reisetempo, Leertaste dreht voll auf.
    const move = (from, to, up, down) => from + clamp(to - from, -down * dt, up * dt)
    b.gas = move(b.gas, inp.brake || inp.alt ? 1 : Math.max(0, thr) * B.cruise, 3, 5); b.brk = move(b.brk, Math.max(0, -thr), 5, 10)
    const c = T.cell(b.x, b.z), idx = T.near[c], onTrack = T.lat[c] < T.W + 1.5
    b.steer += (st - b.steer) * Math.min(1, dt * 9)
    if (b.ground) {
      const front = slope(b.x, b.z, b.hd, 0, 1)
      if (front > 1.1) { if (b.speed > 8) return crash('wall'); b.speed = Math.min(b.speed, -1.5) }
      const gp = slope(b.x, b.z, b.hd, -0.35, 0.35)
      const top = onTrack ? B.topSpeed : B.topSpeed * 0.65
      // Radlast: in Senken und Rampen viel Druck auf dem Reifen, über Kuppen fast keiner – dann greift weder Gas noch Lenkung
      const lost = 1 - clamp(b.n * 1.3, 0, 1), engine = Math.max(-3, B.accel * wt(B) * (b.gas - b.speed / top))
      const push = accel(B, b.speed, b.gas, gp, top, onTrack ? 0.3 : 2) - engine * lost + (thr < 0 ? (b.speed > 0.5 ? -b.brk * B.brake : b.speed > -4 ? -5 : 0) : 0)
      b.speed += push * dt
      b.wh += (clamp(push * 0.009, -0.07, 0.09) - b.wh) * Math.min(1, dt * 7) // Vorderrad wird beim Gasgeben leicht, taucht beim Bremsen
      const rate = Math.min(B.turn, Math.abs(b.speed) * 0.35) / (1 + Math.abs(b.speed) * 0.02)
      b.yaw += b.steer * rate * dt * (b.speed < 0 ? -1 : 1)
      if (idx >= 0 && onTrack && b.speed > 4) { // leichte Spurhilfe: Anlieger tragen einen mit
        const tp = T.pts[idx], off = (b.x - tp.x) * Math.cos(tp.yaw) - (b.z - tp.z) * Math.sin(tp.yaw)
        const d = wrap(tp.yaw - off * 0.025 - b.yaw) // zieht ganz leicht zur Ideallinie
        if (Math.abs(d) < 1) b.yaw += T.pts[idx].k * b.speed * dt * 0.8 + (Math.abs(st) < 0.1 ? d * 1.6 * dt : 0)
      }
      for (const f of T.feats) if (f.type === 'turbo' && onTrack && lastS >= f.s && lastS < f.end && b.speed > 2 && b.speed < f.speed) { b.speed = f.speed; audio.play('turbo'); fx.shake(0.2); dust(12) }
      // Reifen: Fahrtrichtung folgt dem Lenker nur, soweit der Grip reicht. Zu schnell = Hinterrad rutscht.
      let turn = 0
      if (Math.abs(b.speed) > 2) {
        const bank = onTrack && idx >= 0 ? Math.min(BANK, Math.abs(T.pts[idx].k) * 20) * B.gravity : 0
        // Vollgas kostet Seitenhalt: in der Kurve bricht das Heck aus
        const max = (onTrack ? B.grip + bank : B.grip * 0.6) * (1 - clamp(b.gas - B.cruise, 0, 1)) * clamp(b.n, 0.3, 1.25) / Math.abs(b.speed), slip = clamp(wrap(b.yaw - b.hd), -0.6, 0.6)
        b.yaw = b.hd + slip; turn = clamp(slip * 12, -max, max); b.hd += turn * dt
        b.speed -= Math.sign(b.speed) * Math.max(0, Math.abs(slip) - 0.08) * 12 * dt
        if (Math.abs(slip) > 0.2 && Math.random() < 0.6) dust(2)
      } else b.hd = b.yaw
      b.lat = turn * b.speed
      const press = wrap(gp - b.gp) / dt * b.speed
      b.n += (clamp(Math.cos(gp) + press / B.gravity, 0, 2.2) - b.n) * Math.min(1, dt * 10)
      b.sv += clamp(press, -10, 40) * 0.6 * dt; b.gp = gp // Rampe drückt in die Federung
      // Der Boden kann nur drücken, nie ziehen: Fällt er schneller weg als die Schwerkraft zieht, fliegt das Motorrad
      // mit genau dem Schwung weiter, den die Rampe ihm gegeben hat.
      const free = b.vy - B.gravity * dt, surf = Math.sin(gp) * b.speed, flying = b.speed > 3 && free > surf + 0.12
      if (flying) { b.vy = free; b.speed = Math.hypot(b.hv, free) } else { b.vy = surf; b.hv = Math.cos(gp) * b.speed }
      b.vx = Math.sin(b.hd) * b.hv; b.vz = Math.cos(b.hd) * b.hv
      b.x += b.vx * dt; b.y += b.vy * dt; b.z += b.vz * dt
      // Setzt ein Rad zuerst auf, klappt das andere mit Masse und Dämpfung nach statt sofort zu kleben
      if (!flying) { b.pv += (wrap(gp - b.pitch) * 900 - b.pv * 50) * dt; b.pitch += b.pv * dt }
      const h = H(b.x, b.z)
      if (b.y - h > (flying ? 0.1 : 0.3)) takeoff()
      else if (!flying || b.y < h) b.y = h
      if (b.gas > 0.1 && b.speed > 3 && Math.random() < b.gas * b.gas * 0.6) dust(1)
    } else {
      air.t += dt; b.vy -= B.gravity * dt; b.wh *= 1 - Math.min(1, dt * 5)
      if (thr <= 0) air.armP = true; if (!st) air.armY = true
      const p = air.armP ? thr : 0, y = air.armY ? st : 0, hv = Math.hypot(b.vx, b.vz), hd = hv > 1 ? Math.atan2(b.vx, b.vz) : b.yaw
      const drag = 1 - 0.0015 * Math.hypot(hv, b.vy) * dt; b.vx *= drag; b.vy *= drag; b.vz *= drag
      // Wie beim echten Motorrad: Gas dreht nach hinten (Nase hoch), Bremse nach vorne. Ohne Eingabe folgt die Nase der Flugkurve
      if (Math.abs(p) > 0.1) b.pv = clamp(b.pv + p * B.airPitch * dt, -5.2, 5.2)
      else b.pv += (wrap(Math.atan2(b.vy, Math.max(hv, 1)) - b.pitch) * B.assist - (b.pv - arcRate()) * 3) * dt
      if (Math.abs(y) > 0.1) b.yv = clamp(b.yv + y * B.airSpin * dt, -2.2, 2.2); else b.yv += (wrap(hd - b.yaw) * B.assist * 2 - b.yv * 3) * dt
      b.pitch += b.pv * dt; b.yaw += b.yv * dt; air.pitch += b.pv * dt; air.yaw += b.yv * dt
      air.whip = Math.max(air.whip, Math.abs(wrap(b.yaw - hd)))
      if (inp.brake || inp.alt) b.pv += 2.5 * dt // Vollgas in der Luft: das schneller drehende Hinterrad hebt die Nase
      if (trick) { if (!air.trick) b.side = Math.sign(st); air.trick += dt }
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
      if (cp < 3 && q > (cp + 1) * 0.25 && q < (cp + 2) * 0.25) {
        // Zwischenzeit gegen den Geist
        splits[cp] = lapT; const d = lapT - ghost?.sp[cp]; cp++
        if (lapOk && Number.isFinite(d)) { audio.play('split'); hud.pop(`${d < 0 ? '🟢 −' : '🔴 +'}${Math.abs(d).toFixed(1).replace('.', ',')} s`) }
      }
      if (cp === 3 && q < 0.1) {
        // Nur ganze Runden zählen (nach einem Neuladen mitten auf der Strecke nicht)
        const isBest = lapOk && (!best || lapT < best); if (isBest) { best = lapT; try { localStorage.setItem('dreckflug-best-8', String(best)) } catch { } }
        if (lapOk && (!ghost || lapT < ghost.t)) { ghost = { t: lapT, sp: splits, r: rec }; try { localStorage.setItem(GHOST, JSON.stringify(ghost)) } catch { } }
        const medal = lapOk ? ICONS[goals.findIndex(t => lapT <= t)] : undefined; if (medal || isBest) ovation(3)
        audio.play('wave'); call('lap', { lap, time: fmt(lapT), best: isBest, medal }); g.score += 1000; lap++; lapT = 0; cp = 0; lapOk = true; rec = []; recN = 0; splits = []; for (const r of rings) r.visible = true
      }
      lastS = s
    }
  }

  // ---------- Bild ----------
  const E = new THREE.Euler(0, 0, 0, 'YXZ'), camQ = new THREE.Quaternion(), want = new THREE.Quaternion(), look = new THREE.Vector3(), cp3 = new THREE.Vector3()
  const FLIP = new THREE.Quaternion().setFromEuler(new THREE.Euler(-0.2, Math.PI, 0, 'YXZ'))
  // Schattenkarte rastet auf ganze Pixel ein, sonst flimmern die Schattenkanten beim Fahren
  const SUN = new THREE.Vector3(30, 50, 20), sunZ = SUN.clone().normalize(), sunX = new THREE.Vector3().crossVectors(UP, sunZ).normalize(), sunY = new THREE.Vector3().crossVectors(sunZ, sunX), sunP = new THREE.Vector3()
  let lookY = 0, revs = false, rpmS = 0.35
  function render(dt, snap) {
    fx.update(dt)
    const m = model.bike, ego = cams[camIndex % cams.length] === 'ego'
    m.position.set(b.x, b.y - b.sus * 0.6, b.z); m.quaternion.setFromEuler(E.set(-b.pitch - b.wh, b.yaw, b.lean))
    model.bars.rotation.y = b.steer * 0.3; model.wf.rotation.x += b.speed * dt * 3; model.wr.rotation.x += b.speed * dt * 3
    model.dash(Math.round(Math.hypot(b.vx, b.vy, b.vz) * 3.6), b.gas)
    // Räder bleiben am Boden, der Rest taucht in Gabel und Dämpfer ein
    model.wf.position.y = 0.35 + b.sus * 0.6 - b.wh * 0.75; model.wr.position.y = 0.35 + b.sus * 0.6 + b.wh * 0.7
    model.hands.visible = !b.crash // beim Sturz lässt der Fahrer los
    const rig = model.rig
    if (rig) {
      rig.steer.quaternion.setFromAxisAngle(rig.axis, b.steer * 0.3)
      rig.wf.rotation.x += b.speed * dt / rig.radius; rig.wr.rotation.x += b.speed * dt / rig.radius
      rig.wf.position.y = rig.yf + b.sus * 0.6 - b.wh * 0.75; rig.wr.position.y = rig.yr + b.sus * 0.6 + b.wh * 0.7
    }
    stepPuffs(dt); for (const [i, q] of balloons.entries()) q.b.position.y = q.y + Math.sin(clock * 0.4 + i) * 1.5
    const r = model.rider
    r.visible = (!ego && !b.crash || !!b.crash && !ego) && !model.noRider
    if (rider) { // Fahrer fliegt getrennt vom Motorrad
      if (r.parent !== root) root.add(r)
      r.position.set(rider.x, rider.y - 0.5, rider.z); r.rotation.set(rider.rot, b.yaw, 0)
    } else {
      if (r.parent !== m) m.add(r)
      if (b.side) { r.position.set(b.side * b.trick * 0.5, b.trick * 0.3, model.seat); r.rotation.set(b.trick * 0.2, 0, b.side * b.trick * 0.45) }
      else { r.position.set(0, b.trick * 0.9, model.seat - b.trick * 0.5); r.rotation.set(b.trick * 1.1, 0, 0) }
    }
    const spd = Math.hypot(b.vx, b.vz), k = t => snap ? 1 : 1 - Math.exp(-dt * t)
    if (rider) {
      if (ego) camera.position.set(rider.x, rider.y + 0.5, rider.z)
      else camera.position.lerp(cp3.set(rider.x - Math.sin(b.yaw) * 6, rider.y + 3, rider.z - Math.cos(b.yaw) * 6), k(5))
      if (ego) look.set(b.x + Math.sin(b.yaw) * 2, b.y + 0.8, b.z + Math.cos(b.yaw) * 2); else look.set(rider.x, rider.y, rider.z)
      camera.lookAt(look); camQ.copy(camera.quaternion)
    } else if (ego) {
      // Kopf gleicht Neigung aus und schaut Richtung Landung; erst beim Salto dreht der Blick voll mit
      const wp = wrap(b.pitch), full = smooth(0.7, 1.4, Math.abs(wp))
      // In Kurven schaut der Kopf voraus auf den Kurvenausgang
      const ahead = wrap(T.at(lastS + 8 + spd * 0.4).yaw - b.hd), go = b.ground && spd > 6 && Math.abs(ahead) < 1.2 ? clamp(ahead, -0.6, 0.6) * (spec.extras?.look ?? 0.4) : 0
      lookY += (go - lookY) * k(4)
      want.setFromEuler(E.set(-wp * (0.5 + 0.5 * full), b.yaw + lookY, b.lean * 0.6)).multiply(FLIP); camQ.slerp(want, k(b.ground ? 16 : 30))
      cp3.set(b.side * b.trick * 0.35, 1.58 - b.sus * 0.8 + b.trick * 0.35 + (b.ground ? Math.sin(clock * 32) * spd * 0.0006 : 0), -0.25 + model.seat - b.trick * 0.5).applyQuaternion(m.quaternion)
      camera.position.copy(m.position).add(cp3); camera.quaternion.copy(camQ)
    } else {
      const hd = spd > 2 ? Math.atan2(b.vx, b.vz) : b.yaw
      cp3.set(b.x - Math.sin(hd) * 6.5, b.y + 3, b.z - Math.cos(hd) * 6.5); cp3.y = Math.max(cp3.y, H(cp3.x, cp3.z) + 1)
      camera.position.lerp(cp3, k(9)); look.set(b.x, b.y + 1.2, b.z); camera.lookAt(look); camQ.copy(camera.quaternion)
    }
    const sh = fx.shakeOffset() * 0.3; camera.position.x += (Math.random() - 0.5) * sh; camera.position.y += (Math.random() - 0.5) * sh
    camera.fov += ((ego ? 78 : 62) + spd * 0.5 - camera.fov) * k(5); camera.updateProjectionMatrix()
    if (ctx.sun) {
      // Schattenbereich liegt vor dem Motorrad, dort wo man hinschaut
      sunP.set(b.x + Math.sin(b.hd) * 22, b.y, b.z + Math.cos(b.hd) * 22)
      const px = 90 / ctx.sun.shadow.mapSize.x
      for (const ax of [sunX, sunY]) { const d = sunP.dot(ax); sunP.addScaledVector(ax, Math.round(d / px) * px - d) }
      ctx.sun.target.position.copy(sunP); ctx.sun.position.copy(sunP).add(SUN)
    }
    for (const h of hills) h.position.set(camera.position.x, 0, camera.position.z)
    showGhost()
    cloth.forEach((m, j) => { flags[j].forEach((f, i) => { M.compose(V.set(f.x, f.y, f.z), Q.setFromAxisAngle(UP, f.yaw + Math.sin(clock * 2.6 + i * 1.7) * 0.35 + Math.sin(clock * 7 + i) * 0.06), S.setScalar(1)); m.setMatrixAt(i, M) }); m.instanceMatrix.needsUpdate = true })
    for (const r of rings) r.scale.setScalar(1 + Math.sin(clock * 4) * 0.04)
    fans.forEach((f, i) => { M.makeTranslation(f.x, f.y + Math.abs(Math.sin(clock * (cheer ? 10 : 3) + f.ph)) * (cheer ? 1 : 0.12), f.z); fanMesh.setMatrixAt(i, M); fanHeads.setMatrixAt(i, M) }); fanHeads.instanceMatrix.needsUpdate = fanMesh.instanceMatrix.needsUpdate = true
    // Motorklang mit Gängen
    const gear = [0, 8, 15, 22, 29, 36, 70], gi = Math.max(1, gear.findIndex(x => x > Math.abs(b.speed))), thr = b.gas
    // Anzeige: Gasstellung und Tempo-Ampel für den nächsten Sprung
    const next = T.feats.find(f => f.v0 && f.s > lastS && f.s - lastS < 45), min = next ? next.min || next.v0 : 0, bars = Math.round(b.gas * 8)
    const gasChip = `<b>${b.gas > 0.95 ? 'VOLLGAS' : 'Gas'} ${'▮'.repeat(bars)}${'▯'.repeat(8 - bars)}</b>`
    const goal = next && b.ground ? `<b>${b.speed < min ? '🟡' : '🟢'} Sprung ab ${Math.round(min * 3.6)} km/h</b>` : ''
    const rpm = b.ground ? 0.35 + 0.65 * (Math.abs(b.speed) - gear[gi - 1]) / (gear[gi] - gear[gi - 1]) : 0.5 + thr * 0.6
    rpmS += (rpm - rpmS) * k(14) // Schwungmasse: Drehzahl springt nicht
    const off = b.crash || g.paused
    audio.motor(46 + rpmS * 125 + Math.sin(clock * 41) * (1 - thr) * 2, off ? 0.012 : 0.05 + thr * 0.06, off ? 0 : thr, g.paused ? 0 : clamp(spd / 42, 0, 1))
    // Gas schlagartig zu: Auspuff knallt
    if (thr > 0.7) revs = true
    else if (revs && thr < 0.15) { revs = false; if (!off) { audio.play('pop'); cp3.set(-0.15, 0.89, -0.9).applyQuaternion(m.quaternion).add(m.position); fx.spawn(cp3, { n: 5, color: 0xff9a3d, speed: 1.2, size: 0.09, life: 0.18, up: 0.5 }) } }
    const aim = goals.findLastIndex(t => !best || t < best), aimChip = lapT < 8 && aim >= 0 ? `<b>${ICONS[aim]} Ziel ${fmt(goals[aim])}</b>` : ''
    hud.update({ score: g.score, info: `Runde ${lap} · ${fmt(lapT)}${best ? ' · Beste ' + fmt(best) : ''}`, combo: g.combo, speed: Math.hypot(spd, b.vy) * 3.6, chips: gasChip + `<b>Gang ${gi}</b>` + goal + aimChip + (air && air.t > 0.3 ? `<b>Luft ${air.t.toFixed(1)} s</b>` : '') })
  }

  return {
    async init(restore) {
      place(0, 0)
      if (restore) {
        if (restore.v === 3) style = restore.style || style
        quality = restore.quality || quality; camIndex = Math.max(0, cams.indexOf(restore.cam)); g.score = restore.score || 0
        lastS = (restore.s || 0) % T.L; if (lastS > 5) { respawn(); lapOk = false }
      }
      // Eigenes Motorrad-Modell (spec.bike.model): ersetzt den eingebauten Rahmen, Fahrer bleibt (rider: false blendet ihn aus)
      const bm = modelSpec(B.model, { size: 2.1 })
      if (bm) {
        try {
          let obj = await loadModel(bm.url, { spec, ...bm })
          if (bm.rig) {
            // Räder drehen, Lenker lenkt. Hände und Tacho wandern an den Lenker des Modells, Sitz und Blick rücken passend nach
            const rig = rigBike(obj, bm.rig), gp = rig.grip; obj = rig.group; model.rig = rig
            const dy = gp ? gp.y - 1.21 : 0, z = gp ? gp.z + 0.036 : 0.42
            model.hands.scale.x = gp ? clamp(gp.x / 0.36, 0.8, 1.1) : 1
            for (const part of [model.hands, model.gauge]) { part.position.set(0, dy, z).sub(rig.pivot); rig.steer.add(part) }
            model.seat = clamp(z - 0.42, -0.2, 0.2) * 0.7
          }
          for (const c of model.bike.children) if (c !== model.rider && !(bm.keepWheels && (c === model.wf || c === model.wr))) c.visible = false
          model.bike.add(obj); model.custom = obj; model.noRider = bm.rider === false
        } catch (e) { reportModelError(e, hud) }
      }
      // Eigenes Hände-Modell (spec.bike.hands): ersetzt die eingebauten Handschuhe und greift um den Lenker
      const hm = modelSpec(B.hands)
      if (hm) {
        try {
          const posed = poseHands(await loadModel(hm.url, { spec }), hm.pose)
          for (const c of model.hands.children) c.visible = false
          model.hands.add(posed)
        } catch (e) { reportModelError(e, hud) }
      }
      paint(); showDetail(); applyStyle(ctx, style, quality); camera.position.set(b.x, b.y + 3, b.z - 6); render(0, true); call('start')
    },
    setInput(i) { inp = i; if (i.camNext) camIndex++ },
    step, render,
    setStyle(s) { style = s; paint(); applyStyle(ctx, style, quality) },
    setQuality(q) { quality = q; showDetail(); applyStyle(ctx, style, quality) },
    setCamera(c) { camIndex = Math.max(0, cams.indexOf(c)) },
    get style() { return style }, get quality() { return quality }, get camera() { return cams[camIndex % cams.length] }, get cameras() { return cams },
    state: () => ({ v: 3, style, quality, cam: cams[camIndex % cams.length], score: g.score, s: lastS, player: { p: [b.x, b.y, b.z], hp: 100, ammo: {} } }),
    g, player: () => b, bikeModel: () => model.custom?.userData.model || null,
    dispose() { fx.clear(); scene.remove(root); root.traverse(o => { o.geometry?.dispose?.(); o.material?.dispose?.() }) },
  }
}
