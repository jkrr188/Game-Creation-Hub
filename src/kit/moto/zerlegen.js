// Motorrad-Modelle ohne eigene Teile (nur nach Farbe getrennt, z. B. aus Tinkercad) fürs Spiel aufbereiten:
// zusammenhängende Körper finden → Vorderrad, Hinterrad, Gabel + Lenker, Rest; stark vereinfachen; Rot umfärben.
// Ergebnis hat dieselben Gruppen-Namen wie fertige Modelle (fork…, front_wheel…, rear_wheel…), Blickrichtung +z.
import * as THREE from 'three/webgpu'
import { loadModel } from '../assets.js'

const FEIN = 180000, GROB = 45000// Dreiecke: eigenes Motorrad (Helmsicht) und Gegner
const TEILE = ['rahmen', 'fork', 'front_wheel', 'rear_wheel']
const werk = new Map()

// Gleiche Ecken verschmelzen (je Material), Motorrad-Raum in Metern
function einlesen(obj) {
  obj.updateMatrixWorld(true)
  const meshes = [], mats = []; let nv = 0, ni = 0
  obj.traverse(o => { if (!o.isMesh || !o.geometry.index) return; meshes.push(o); nv += o.geometry.attributes.position.count; ni += o.geometry.index.count; if (!mats.includes(o.material)) mats.push(o.material) })
  if (!ni) throw new Error('Motorrad-Modell hat keine Flächen')
  const P = new Float32Array(nv * 3), M = new Uint8Array(nv), I = new Uint32Array(ni), v = new THREE.Vector3()
  let n = 0, t = 0
  mats.forEach((mat, mi) => {
    const seen = new Map(), q = x => Math.round((x + 1.5) * 40000)
    for (const o of meshes) {
      if (o.material !== mat) continue
      const A = o.geometry.attributes.position, ix = o.geometry.index, map = new Uint32Array(A.count)
      for (let i = 0; i < A.count; i++) {
        v.fromBufferAttribute(A, i).applyMatrix4(o.matrixWorld)
        const key = (q(v.x) * 131072 + q(v.y)) * 131072 + q(v.z)
        let k = seen.get(key)
        if (k === undefined) { k = n++; seen.set(key, k); P[k * 3] = v.x; P[k * 3 + 1] = v.y; P[k * 3 + 2] = v.z; M[k] = mi }
        map[i] = k
      }
      for (let i = 0; i < ix.count; i += 3) {
        const a = map[ix.getX(i)], b = map[ix.getX(i + 1)], c = map[ix.getX(i + 2)]
        if (a !== b && b !== c && a !== c) { I[t++] = a; I[t++] = b; I[t++] = c }
      }
    }
  })
  return { P: P.slice(0, n * 3), M: M.slice(0, n), I: I.slice(0, t), farben: mats.map(m => m.color.clone()) }
}

// Jeder Körper gehört zu genau einem Teil. Gibt je Teil die Ecken-Nummern der Dreiecke und die Radmitten zurück
function aufteilen({ P, M, I }) {
  const n = M.length
  // Vorne = wo der breite Lenker sitzt
  let vorn = 0
  for (let i = 0; i < n; i++) if (Math.abs(P[i * 3]) > 0.3 && P[i * 3 + 1] > 0.8) vorn += Math.sign(P[i * 3 + 2])
  if (vorn < 0) for (let i = 0; i < n; i++) { P[i * 3] *= -1; P[i * 3 + 2] *= -1 }

  const up = new Uint32Array(n).map((_, i) => i)
  const find = i => { while (up[i] !== i) { up[i] = up[up[i]]; i = up[i] } return i }
  for (let t = 0; t < I.length; t += 3) { const a = find(I[t]); up[find(I[t + 1])] = a; up[find(I[t + 2])] = find(a) }
  const koerper = new Map(); let zMin = 9, zMax = -9, reifen = 0
  for (let i = 0; i < n; i++) {
    const r = find(i), x = P[i * 3], y = P[i * 3 + 1], z = P[i * 3 + 2]
    let k = koerper.get(r); if (!k) koerper.set(r, k = { mat: M[i], n: 0, x0: 9, x1: -9, y0: 9, y1: -9, z0: 9, z1: -9, ax0: 9, ax1: 0, sy: 0, sz: 0, sf: 0, f0: 9, rv: 0, rh: 0, teil: 0 })
    k.n++; k.x0 = Math.min(k.x0, x); k.x1 = Math.max(k.x1, x); k.y0 = Math.min(k.y0, y); k.y1 = Math.max(k.y1, y); k.z0 = Math.min(k.z0, z); k.z1 = Math.max(k.z1, z)
    k.ax0 = Math.min(k.ax0, Math.abs(x)); k.ax1 = Math.max(k.ax1, Math.abs(x)); k.sy += y; k.sz += z
    if (z > zMax) { zMax = z; reifen = M[i] } // ganz vorne ist immer der Reifen
    zMin = Math.min(zMin, z)
  }
  // Räder: größter runder, schmaler Körper vorne und hinten, sonst aus den Außenmaßen
  const rad = sg => {
    let best = null
    for (const k of koerper.values()) { const h = k.y1 - k.y0, l = k.z1 - k.z0, z = (k.z0 + k.z1) / 2; if (h > 0.4 && h < 0.85 && Math.abs(h - l) < h * 0.08 && k.y0 < 0.12 && z * sg > 0.4 && k.x1 - k.x0 < 0.25 && (!best || h > best.h)) best = { h, z, y: (k.y0 + k.y1) / 2 } }
    const ende = sg > 0 ? zMax : -zMin
    return best ? { y: best.y, z: best.z, r: Math.max(best.h / 2, Math.min(ende - best.z * sg, best.h / 2 + 0.09)) } : { y: 0.33, z: (ende - 0.33) * sg, r: 0.33 }
  }
  const V = rad(1), H = rad(-1), s = Math.sin(0.45), c = Math.cos(0.45)
  for (let i = 0; i < n; i++) {
    const k = koerper.get(find(i)), y = P[i * 3 + 1], z = P[i * 3 + 2], f = (y - V.y) * s + (z - V.z) * c // f = Abstand vor der Lenkachse
    k.sf += f; k.f0 = Math.min(k.f0, f); k.rv = Math.max(k.rv, Math.hypot(y - V.y, z - V.z)); k.rh = Math.max(k.rh, Math.hypot(y - H.y, z - H.z))
  }
  const imRad = (k, R, r) => r <= R.r * 1.04 && (Math.hypot(k.sy / k.n - R.y, k.sz / k.n - R.z) < 0.05 && k.ax1 < 0.16 || k.ax1 <= 0.075 && (k.mat === reifen || k.ax0 < 0.04))
  for (const k of koerper.values()) {
    const f = k.sf / k.n
    if (imRad(k, V, k.rv)) k.teil = 2
    else if (imRad(k, H, k.rh)) k.teil = 3
    else if (k.z0 > 0 && f > -0.06 && k.f0 > -0.4) k.teil = 1 // Gabel, Kotflügel, Startnummer
    else if (k.z0 > 0 && k.y0 > 0.8 && k.ax1 > 0.25) k.teil = 1 // Lenker, Griffe, Hebel
    else if (k.z0 > 0 && k.y0 > 0.9 && f > -0.16 && k.f0 > -0.25) k.teil = 1 // Klemmung, Polster
  }
  const listen = TEILE.map(() => [])
  for (let t = 0; t < I.length; t += 3) {
    const k = koerper.get(find(I[t])); let teil = k.teil
    // Reifen, der mit etwas anderem verschmolzen ist: Dreiecke einzeln zuordnen
    if (teil < 2 && k.mat === reifen) for (const [R, nr] of [[V, 2], [H, 3]]) if ([0, 1, 2].every(j => { const i = I[t + j] * 3; return Math.abs(P[i]) < 0.08 && Math.hypot(P[i + 1] - R.y, P[i + 2] - R.z) <= R.r * 1.04 })) teil = nr
    listen[teil].push(I[t], I[t + 1], I[t + 2])
  }
  return { listen, V, H }
}

// Nur benutzte Ecken behalten
function packen(P, M, I) {
  const map = new Int32Array(M.length).fill(-1), out = new Uint32Array(I.length); let n = 0
  for (let i = 0; i < I.length; i++) { if (map[I[i]] < 0) map[I[i]] = n++; out[i] = map[I[i]] }
  const p = new Float32Array(n * 3), m = new Uint8Array(n)
  for (let i = 0; i < map.length; i++) if (map[i] >= 0) { const k = map[i]; p[k * 3] = P[i * 3]; p[k * 3 + 1] = P[i * 3 + 1]; p[k * 3 + 2] = P[i * 3 + 2]; m[k] = M[i] }
  return { P: p, M: m, I: out }
}

function vereinfachen(opt, teile, ziel, fehler) {
  const summe = teile.reduce((a, t) => a + t.I.length / 3, 0), q = Math.min(1, ziel / summe)
  if (q === 1) return teile
  return teile.map(t => t.I.length ? packen(t.P, t.M, opt.simplify(t.I, t.P, 3, Math.floor(t.I.length * q / 3) * 3, fehler, ['Prune'])[0]) : t)
}

// Glatte Flächen weich, Kanten ab 40° scharf. Ohne Index, mit = Material je Ecke
function flaechen({ P, M, I }) {
  const nt = I.length / 3, F = new Float32Array(I.length), U = new Float32Array(I.length), start = new Uint32Array(M.length + 1), liste = new Uint32Array(I.length)
  const a = new THREE.Vector3(), b = new THREE.Vector3(), c = new THREE.Vector3()
  for (let t = 0; t < nt; t++) {
    a.fromArray(P, I[t * 3] * 3); b.fromArray(P, I[t * 3 + 1] * 3).sub(a); c.fromArray(P, I[t * 3 + 2] * 3).sub(a)
    b.cross(c).toArray(F, t * 3); b.normalize().toArray(U, t * 3)
  }
  for (const i of I) start[i + 1]++
  for (let i = 0; i < M.length; i++) start[i + 1] += start[i]
  const pos = start.slice()
  for (let i = 0; i < I.length; i++) liste[pos[I[i]]++] = Math.floor(i / 3)
  const p = new Float32Array(I.length * 3), N = new Float32Array(I.length * 3), mit = new Uint8Array(I.length)
  for (let i = 0; i < I.length; i++) {
    const e = I[i], t = Math.floor(i / 3) * 3; a.set(0, 0, 0)
    for (let j = start[e]; j < start[e + 1]; j++) { const o = liste[j] * 3; if (U[t] * U[o] + U[t + 1] * U[o + 1] + U[t + 2] * U[o + 2] > 0.77) { a.x += F[o]; a.y += F[o + 1]; a.z += F[o + 2] } }
    if (a.lengthSq() < 1e-24) a.set(0, 1, 0)
    a.normalize().toArray(N, i * 3); p[i * 3] = P[e * 3]; p[i * 3 + 1] = P[e * 3 + 1]; p[i * 3 + 2] = P[e * 3 + 2]; mit[i] = M[I[t]]
  }
  return { pos: new THREE.BufferAttribute(p, 3), nor: new THREE.BufferAttribute(N, 3), mit }
}

async function vorbereiten(ms, spec) {
  const obj = await loadModel(ms.url, { ...ms, spec: Object.create(spec, { quality: { value: 'high' } }) }) // vereinfacht wird hier
  const { MeshoptSimplifier: opt } = await import('three/addons/libs/meshopt_simplifier.module.js')
  if (!opt.supported) throw new Error('Motorrad-Modell braucht WebAssembly zum Vereinfachen')
  await opt.ready
  const roh = einlesen(obj), { listen, V, H } = aufteilen(roh)
  const fein = vereinfachen(opt, listen.map(l => packen(roh.P, roh.M, l)), FEIN, 0.006), grob = vereinfachen(opt, fein, GROB, 0.05)
  return { fein: fein.map(flaechen), grob: grob.map(flaechen), farben: roh.farben, V, H, info: obj.userData.model }
}

/**
 * Fertiges Motorrad aus { url, rotateY, size, zerlegen: true, farbe }. farbe = neue Farbe für alles Rote (ohne: Original).
 * fein = eigenes Motorrad, sonst sparsame Fassung für Gegner. Datei wird nur einmal zerlegt.
 */
export async function zerlegtesMotorrad(ms, { spec, fein = false } = {}) {
  const key = [ms.url, ms.size, ms.rotateY].join()
  if (!werk.has(key)) werk.set(key, vorbereiten(ms, spec).catch(e => { werk.delete(key); throw e }))
  const w = await werk.get(key), neu = ms.farbe == null ? null : new THREE.Color(ms.farbe)
  const farben = w.farben.map(c => neu && c.r > 0.5 && c.g < 0.1 && c.b < 0.1 ? neu : c)
  const mat = new THREE.MeshStandardMaterial({ color: 0xffffff, vertexColors: true, roughness: 0.5, metalness: 0, side: THREE.DoubleSide })
  mat.userData.eckfarben = true
  const out = new THREE.Group(); out.name = 'model:' + ms.url; out.userData.model = w.info
  const gruppen = TEILE.map(name => { const g = new THREE.Group(); g.name = name; return g })
  gruppen.forEach((g, i) => {
    const t = (fein ? w.fein : w.grob)[i], R = i === 2 ? w.V : i === 3 ? w.H : null
    if (R) { g.position.set(0, R.y, R.z); g.rotation.y = Math.PI } // Räder drehen um ihre Achse, Drehsinn wie bei fertigen Modellen
    ;(i === 2 ? gruppen[1] : out).add(g)
    if (!t.mit.length) return
    const col = new Float32Array(t.mit.length * 3); for (let k = 0; k < t.mit.length; k++) farben[t.mit[k]].toArray(col, k * 3)
    const geo = new THREE.BufferGeometry(); geo.setAttribute('position', t.pos); geo.setAttribute('normal', t.nor); geo.setAttribute('color', new THREE.BufferAttribute(col, 3))
    const m = new THREE.Mesh(geo, mat); m.castShadow = m.receiveShadow = true
    if (R) { m.position.set(0, -R.y, R.z); m.rotation.y = Math.PI } // hebt die Lage der Radgruppe auf
    g.add(m)
  })
  return out
}
