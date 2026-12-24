// Alpen-Deko für Motocross (world.alpin): Almhütten, Holzstapel und eine Seilbahn mit fahrenden Gondeln quer über die Karte.
// Dazu die Teile der Sprünge `huette` (Hütte in der Lücke, Dach befahrbar) und `schlucht` (Wasser am Grund).
import * as THREE from 'three/webgpu'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'
import { builder, faceTrack } from './deko.js'

const PARTS = { holz: { role: 'crate', lib: 'holz_dunkel' }, stein: { role: 'rock', lib: 'steinmauer' }, dach: { role: 'rock', lib: 'schieferdach' }, bunt: { role: 'crate' }, scheit: { role: 'trunk', lib: 'holz_fassade' }, metall: { role: 'metal', opts: { metalness: 0.35, rau: 0.55 } } }
// Maße der Sprung-Hütte: das Gelände (moto.js, featHeight) formt daraus das befahrbare Dach
export const HUETTE = { halb: 5, trauf: 2.5, first: 2.2, breit: 5.4 }

const giebel = (l, h, w) => {
  const s = new THREE.Shape(); s.moveTo(-l / 2, 0); s.lineTo(l / 2, 0); s.lineTo(0, h); s.closePath()
  return new THREE.ExtrudeGeometry(s, { depth: w, bevelEnabled: false }).translate(0, 0, -w / 2).rotateY(Math.PI / 2)
}

/** Eine Hütte in B (Sammler): First quer (lokal x), Dachflächen nach vorn/hinten (lokal z). y = Boden, w × l = Grundfläche */
function huette(B, { x, y, z, yaw, w, l, wand, first, schnee = 0, sockel = 1.4 }) {
  const cy = Math.cos(yaw), sy = Math.sin(yaw)
  const at = (lx, ly, lz) => [x + cy * lx + sy * lz, y + ly, z - sy * lx + cy * lz], R = [0, yaw, 0]
  B.box(w + 0.3, sockel + 0.7, l + 0.3, 0xd0ccc4, 'stein', at(0, (0.7 - sockel) / 2, 0), R, true)
  B.box(w, wand - 0.6, l, 0xffffff, 'holz', at(0, 0.6 + (wand - 0.6) / 2, 0), R, true)
  B.add(giebel(l, first, w), 0xffffff, 'holz', at(0, wand, 0), R, undefined, true)
  // Dach: zwei Platten mit Überstand, im Schnee mit weißer Haube
  const tan = first / (l / 2), a = Math.atan(tan), lauf = l / 2 + 0.7, sl = lauf / Math.cos(a)
  for (const s of [-1, 1]) {
    const my = wand + first - tan * lauf / 2
    B.box(w + 1.3, 0.16, sl, 0xc8c8c8, 'dach', at(0, my + 0.1, s * lauf / 2), [s * a, yaw, 0], true)
    if (schnee) B.box(w + 1.2, 0.2, sl * 0.97, 0xf2f6fc, 'bunt', at(0, my + 0.26, s * lauf / 2 * 0.98), [s * a, yaw, 0])
  }
  // Vorderseite (+z): Tür, Fenster mit roten Läden, Blumenkästen
  const vz = l / 2 + 0.03
  B.box(1.1, 1.9, 0.08, 0x3a2416, 'bunt', at(0, 1.55, vz), R)
  for (const s of [-1, 1]) {
    const fx = s * w * 0.3
    B.box(0.95, 0.85, 0.06, 0x1b262e, 'bunt', at(fx, 1.8, vz), R)
    for (const [w, h, dx, dy] of [[1.09, 0.07, 0, 0.45], [1.09, 0.07, 0, -0.45], [0.07, 0.9, -0.5, 0], [0.07, 0.9, 0.5, 0], [0.04, 0.85, 0, 0], [0.95, 0.04, 0, 0.08]]) B.box(w, h, 0.1, 0xcfc4ae, 'bunt', at(fx + dx, 1.8 + dy, vz), R) // Rahmen und Sprossen
    for (const k of [-1, 1]) B.box(0.34, 0.95, 0.09, 0x6e2f28, 'bunt', at(fx + k * 0.74, 1.8, vz), R)
    B.box(1.25, 0.2, 0.28, 0x6b4426, 'bunt', at(fx, 1.22, vz + 0.12), R)
    for (let i = 0; i < 5; i++) B.box(0.2, 0.18, 0.2, i % 2 ? 0xd62a3c : 0xf08ab0, 'bunt', at(fx - 0.48 + i * 0.24, 1.4, vz + 0.14), R)
  }
  if (!schnee) B.box(0.7, 1.4, 0.7, 0xb8b2a8, 'stein', at(w * 0.28, wand + first + 0.1, -l * 0.12), R, true)
}

/**
 * baueAlpin({ T, root, side, rnd, zones, deko }) → { zones, update(clock, sicht) }
 * deko: true = Almhütten + Seilbahn. Die Sprung-Teile (huette, schlucht) entstehen immer, wenn die Strecke sie hat.
 */
export function baueAlpin({ T, root, side, rnd, zones = [], deko = true }) {
  const B = builder(), H = T.height, W = T.W, neu = [], schneeAn = (x, z) => (T.snow?.[T.cell(x, z)] ?? 0) > 0.45

  for (const f of T.feats) {
    if (f.huette) {
      const p = side(f.s + f.up + f.gap / 2, 0), y = T.base[T.near[T.cell(p.x, p.z)]]
      huette(B, { x: p.x, y, z: p.z, yaw: p.yaw + Math.PI, w: 12, l: HUETTE.halb * 2 + 0.6, wand: HUETTE.trauf, first: HUETTE.first, sockel: 2 })
    }
    if (f.schlucht) {
      // Bach am Grund: Wasserfläche knapp über dem flachen Boden, die Felswände begrenzen sie
      const p = side(f.s + f.up + f.gap / 2, 0), m = new THREE.Mesh(new THREE.PlaneGeometry(104, Math.max(6, f.gap - 6)).rotateX(-Math.PI / 2), new THREE.MeshBasicMaterial())
      m.position.set(p.x, f.grund + 0.7, p.z); m.rotation.y = p.yaw; m.name = 'bach'
      m.userData.role = 'glass'; m.userData.matOpts = { color: 0x2f7f86 }; m.userData.castShadow = false; root.add(m)
    }
  }

  let update = () => { }
  if (deko) {
    // ---------- Almhütten mit Holzstapel ----------
    let n = 0
    for (let k = 0; k < 40 && n < 8; k++) {
      const s = 40 + k * T.L / 40, sd = k % 2 ? 1 : -1, d = sd * (W + 17 + rnd() * 9), p = side(s, d), yaw = faceTrack(p.yaw, d) + (rnd() - 0.5) * 0.5
      let hi = -1e9, lo = 1e9, ok = !zones.some(q => Math.hypot(q.x - p.x, q.z - p.z) < q.r + 7) && !neu.some(q => Math.hypot(q.x - p.x, q.z - p.z) < 60)
      for (let a = -6; a <= 6 && ok; a += 3) for (let b = -6; b <= 6; b += 3) {
        const c = T.cell(p.x + a, p.z + b), h = H(p.x + a, p.z + b)
        if (T.lat[c] < W + 8 || T.schlucht?.[c] > 0.01) { ok = false; break }
        hi = Math.max(hi, h); lo = Math.min(lo, h)
      }
      if (!ok || hi - lo > 5) continue
      n++
      const w = 7.5 + rnd() * 2.5, l = 6 + rnd() * 1.5, y = (hi + lo) / 2 + 0.2, sch = schneeAn(p.x, p.z)
      huette(B, { x: p.x, y, z: p.z, yaw, w, l, wand: 2.9, first: 1.9, schnee: sch, sockel: y - lo + 0.4 })
      // Holzstapel an der Seitenwand
      const ax = Math.cos(yaw), az = -Math.sin(yaw), hx = p.x + ax * (w / 2 + 1.1), hz = p.z + az * (w / 2 + 1.1), hy = H(hx, hz)
      for (let r = 0; r < 4; r++) for (let i = 0; i < 8 - r; i++) {
        const q = (i - (7 - r) / 2) * 0.36
        B.add(new THREE.CylinderGeometry(0.17, 0.17, 1.1, 7).rotateZ(Math.PI / 2), i % 3 ? 0xd8b48a : 0xffe6c0, 'scheit', [hx + Math.sin(yaw) * q, hy + 0.17 + r * 0.31, hz + Math.cos(yaw) * q], [0, yaw, 0])
      }
      neu.push({ x: p.x, z: p.z, r: 9 })
    }

    // ---------- Seilbahn: Stützen, zwei Seile, Gondeln in beide Richtungen ----------
    const zc = T.z0 + T.nz * 0.52, xa = T.x0 + T.nx - 22, xb = T.x0 + 22, N = 6, tops = []
    for (let i = 0; i <= N; i++) {
      let x = xa + (xb - xa) * i / N
      for (let k = 0; k < 12 && T.lat[T.cell(x, zc)] < W + 5; k++) x -= 3
      const g = H(x, zc), h = 21
      tops.push({ x, y: g + h })
      B.add(new THREE.CylinderGeometry(0.28, 0.5, h + 1, 10), 0x8e979e, 'metall', [x, g + h / 2 - 0.5, zc])
      B.box(0.5, 0.4, 6.4, 0x5c666e, 'metall', [x, g + h, zc])
      for (const s of [-1, 1]) B.box(1.8, 0.3, 0.3, 0x2f363c, 'metall', [x, g + h + 0.1, zc + s * 2.8])
      neu.push({ x, z: zc, r: 4 })
    }
    const seil = t => { // t 0..1 entlang der Bahn → Punkt mit Durchhang
      const q = Math.min(N - 1e-6, Math.max(0, t * N)), i = Math.floor(q), k = q - i, a = tops[i], b = tops[i + 1]
      return { x: a.x + (b.x - a.x) * k, y: a.y + (b.y - a.y) * k - Math.sin(k * Math.PI) * 2.2 }
    }
    for (let i = 0, M = N * 8; i < M; i++) {
      const a = seil(i / M), b = seil((i + 1) / M), dx = b.x - a.x, dy = b.y - a.y
      for (const s of [-1, 1]) B.box(Math.hypot(dx, dy), 0.07, 0.07, 0x23282c, 'metall', [(a.x + b.x) / 2, (a.y + b.y) / 2, zc + s * 2.8], [0, 0, Math.atan2(dy, dx)])
    }
    const teil = (g, col) => { const q = g.index ? g.toNonIndexed() : g, c = new THREE.Color(col), n = q.attributes.position.count, C = new Float32Array(n * 3); for (let i = 0; i < n; i++) C.set([c.r, c.g, c.b], i * 3); q.setAttribute('color', new THREE.BufferAttribute(C, 3)); return q }
    const box = (w, h, l, y, col) => teil(new THREE.BoxGeometry(w, h, l).translate(0, y, 0), col)
    const kabine = mergeGeometries([box(2.5, 0.95, 2.1, -3.5, 0x8c2a2c), box(2.44, 0.95, 2.04, -2.55, 0x1c2a34), box(2.6, 0.2, 2.2, -2.0, 0xe8e8e8), box(0.12, 2, 0.12, -1, 0x4a5258), box(0.8, 0.2, 0.25, 0, 0x2f363c)])
    const ANZ = 12, gondeln = new THREE.InstancedMesh(kabine, new THREE.MeshBasicMaterial(), ANZ), M4 = new THREE.Matrix4(), Q = new THREE.Quaternion(), E = new THREE.Euler(), V = new THREE.Vector3(), S = new THREE.Vector3(1, 1, 1)
    gondeln.userData.role = 'crate'; gondeln.userData.matOpts = { color: 0xffffff, vertexColors: true }; gondeln.frustumCulled = false; gondeln.name = 'gondeln'; root.add(gondeln)
    update = clock => {
      for (let i = 0; i < ANZ; i++) {
        const hin = i % 2, t = (clock * 0.011 + (i >> 1) / (ANZ / 2) + hin * 0.08) % 1, p = seil(hin ? t : 1 - t)
        gondeln.setMatrixAt(i, M4.compose(V.set(p.x, p.y, zc + (hin ? 2.8 : -2.8)), Q.setFromEuler(E.set(Math.sin(clock * 0.8 + i * 1.7) * 0.03, 0, Math.sin(clock * 0.6 + i) * 0.04)), S))
      }
      gondeln.instanceMatrix.needsUpdate = true
    }
    update(0)
  }
  for (const m of B.meshes(PARTS)) root.add(m)
  return { zones: neu, update }
}
