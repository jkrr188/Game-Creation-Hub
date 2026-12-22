// Verdeckung (AO) für die Ego-Waffen, einmal beim Bauen gerechnet: Ecken in Fugen, unter Schienen und zwischen Teilen
// werden dunkler. Dafür kommt die Waffe in ein Raster aus 4-mm-Würfeln, von jeder Ecke laufen kurze Strahlen hindurch.
import * as THREE from 'three/webgpu'

// Lange Kanten halbieren, bis keine länger als max ist (sonst hätte eine große Fläche nur vier Messpunkte).
// Die Regel hängt nur an der Kante selbst: Nachbardreiecke teilen gleich, es entstehen keine Risse.
export function teileFein(g, max) {
  const A = Object.entries(g.attributes).map(([name, a]) => ({ name, k: a.itemSize, arr: a.array, out: [] }))
  const off = {}; let W = 0; for (const a of A) { off[a.name] = W; W += a.k }
  const P = off.position, stapel = [], n = g.attributes.position.count, m2 = max * max
  const lies = i => { const v = new Array(W); for (const a of A) for (let k = 0; k < a.k; k++) v[off[a.name] + k] = a.arr[i * a.k + k]; return v }
  const mitte = (a, b) => a.map((x, i) => (x + b[i]) / 2)
  const d2 = (a, b) => (a[P] - b[P]) ** 2 + (a[P + 1] - b[P + 1]) ** 2 + (a[P + 2] - b[P + 2]) ** 2
  const pp = g.attributes.position.array, lang = (i, j) => (pp[i * 3] - pp[j * 3]) ** 2 + (pp[i * 3 + 1] - pp[j * 3 + 1]) ** 2 + (pp[i * 3 + 2] - pp[j * 3 + 2]) ** 2 > m2
  for (let i = 0; i < n; i += 3) {
    // die allermeisten Dreiecke sind schon klein genug: unverändert übernehmen
    if (!lang(i, i + 1) && !lang(i + 1, i + 2) && !lang(i + 2, i)) { for (const x of A) for (let k = i * x.k, e = k + 3 * x.k; k < e; k++) x.out.push(x.arr[k]); continue }
    stapel.push([lies(i), lies(i + 1), lies(i + 2)])
    while (stapel.length) {
      const [a, b, c] = stapel.pop(), ab = d2(a, b), bc = d2(b, c), ca = d2(c, a), l = Math.max(ab, bc, ca)
      if (l > m2) {
        if (l === ab) { const m = mitte(a, b); stapel.push([a, m, c], [m, b, c]) } else if (l === bc) { const m = mitte(b, c); stapel.push([a, b, m], [a, m, c]) } else { const m = mitte(c, a); stapel.push([a, b, m], [m, b, c]) }
        continue
      }
      for (const v of [a, b, c]) for (const x of A) for (let k = 0; k < x.k; k++) x.out.push(v[off[x.name] + k])
    }
  }
  g.dispose()
  const r = new THREE.BufferGeometry()
  for (const x of A) r.setAttribute(x.name, new THREE.BufferAttribute(new Float32Array(x.out), x.k))
  return r
}

const RICHTUNGEN = []
for (let x = -1; x <= 1; x++) for (let y = -1; y <= 1; y++) for (let z = -1; z <= 1; z++) if (x || y || z) { const l = Math.hypot(x, y, z); RICHTUNGEN.push(x / l, y / l, z / l) }
const RI = new Float64Array(RICHTUNGEN)

// Setzt je Geometrie das Attribut vw = (Abnutzung, Licht 0…1) und entfernt 'wear'
export function verdeckung(geos, R = 0.004) {
  const box = new THREE.Box3(); for (const g of geos) { g.computeBoundingBox(); box.union(g.boundingBox) }
  box.expandByScalar(R * 2)
  const nx = Math.ceil((box.max.x - box.min.x) / R), ny = Math.ceil((box.max.y - box.min.y) / R), nz = Math.ceil((box.max.z - box.min.z) / R), V = new Uint8Array(nx * ny * nz)
  const { x: bx, y: by, z: bz } = box.min
  const zelle = (x, y, z) => { const i = Math.floor((x - bx) / R), j = Math.floor((y - by) / R), k = Math.floor((z - bz) / R); return i < 0 || j < 0 || k < 0 || i >= nx || j >= ny || k >= nz ? -1 : i + nx * (j + ny * k) }
  for (const g of geos) {
    const p = g.attributes.position.array
    for (let i = 0; i < p.length; i += 9) {
      const l = Math.max(Math.hypot(p[i + 3] - p[i], p[i + 4] - p[i + 1], p[i + 5] - p[i + 2]), Math.hypot(p[i + 6] - p[i], p[i + 7] - p[i + 1], p[i + 8] - p[i + 2]), Math.hypot(p[i + 6] - p[i + 3], p[i + 7] - p[i + 4], p[i + 8] - p[i + 5]))
      const s = Math.max(1, Math.ceil(l / (R * 0.8)))
      for (let a = 0; a <= s; a++) for (let b = 0; b <= s - a; b++) {
        const u = a / s, v = b / s, w = 1 - u - v, c = zelle(p[i] * w + p[i + 3] * u + p[i + 6] * v, p[i + 1] * w + p[i + 4] * u + p[i + 7] * v, p[i + 2] * w + p[i + 5] * u + p[i + 8] * v)
        if (c >= 0) V[c] = 1
      }
    }
  }
  const N = 9
  for (const g of geos) {
    const p = g.attributes.position.array, n = g.attributes.normal.array, w = g.attributes.wear.array, out = new Float32Array(w.length * 2), merk = new Map()
    for (let i = 0; i < w.length; i++) {
      const x = p[i * 3], y = p[i * 3 + 1], z = p[i * 3 + 2], a = n[i * 3], b = n[i * 3 + 1], c = n[i * 3 + 2]
      const key = ((x * 2000 | 0) + 4000) + ((y * 2000 | 0) + 4000) * 8192 + ((z * 2000 | 0) + 4000) * 67108864 + ((a * 2 + 2 | 0) * 25 + (b * 2 + 2 | 0) * 5 + (c * 2 + 2 | 0)) / 128
      let l = merk.get(key)
      if (l === undefined) {
        let sum = 0, zu = 0
        const gx = (x - bx) / R + a * 0.9, gy = (y - by) / R + b * 0.9, gz = (z - bz) / R + c * 0.9
        for (let r = 0; r < RI.length; r += 3) {
          const dx = RI[r], dy = RI[r + 1], dz = RI[r + 2], cos = dx * a + dy * b + dz * c; if (cos < 0.25) continue
          sum += cos
          for (let s = 0; s < N; s++) {
            const t = 1.9 + s * 1.05, X = gx + dx * t, Y = gy + dy * t, Z = gz + dz * t
            if (X < 0 || Y < 0 || Z < 0 || X >= nx || Y >= ny || Z >= nz) break
            if (V[(X | 0) + nx * ((Y | 0) + ny * (Z | 0))]) { zu += cos * (1 - s / (N + 3)); break }
          }
        }
        l = 1 - zu / sum * 0.9; merk.set(key, l)
      }
      out[i * 2] = w[i]; out[i * 2 + 1] = l
    }
    g.deleteAttribute('wear'); g.setAttribute('vw', new THREE.BufferAttribute(out, 2))
  }
}
