// Bau-Kit: Fahrzeuge. Karosserien aus Querschnitten entlang der Längsachse (runde Schultern, freie Radkästen, gewölbte
// Haube), Scheiben mit Innenraum im Bild, Räder mit Felgen. Vorne = +z, Ursprung am Boden in der Mitte.
//   autoForm(b, L, W, H, art, o)   Alltagswagen; art 0 Limousine, 1 Kombi, 2 Kleinwagen; o.schuss = Rng → zerschossen
//   streifenwagen(b, o)            wie Limousine, in den Farben des KORDON (erfunden); o.an = Lichter blinken
//   mannschaftswagen(b, o)         vergitterter Transporter 5,4 × 2,1 × 2,55 m; o.brand = ausgebrannt
//   bus(b, o)                      Linienbus 10,5 × 2,5 × 2,9 m, ausgebrannt und bemalt
// b.grob = einfache Form (Niedrig und Ferne). Lack über Schlüssel auto_lack (Farbe je Wagen), Rest in auto_teile (Vertex-Farbe).
import * as THREE from 'three/webgpu'
import { zeichen } from './spuren.js'
import { flaeche as roh, stange, wandFleck } from './krieg.js'

const T = 'auto_teile', GUMMI = 0x141415, DUNKEL = 0x1a1b1d, KUNST = 0x26282b
export const KORDON = { blau: 0x1f2b45, weiss: 0xdfe4e8, gelb: 0xcfd94e, hell: 0x86a3c6 }
const _m = new THREE.Matrix4(), _e = new THREE.Euler(), _q = new THREE.Quaternion(), _s = new THREE.Vector3(), _p = new THREE.Vector3()
const lage = (x, y, z, rx = 0, ry = 0, rz = 0, sx = 1, sy = 1, sz = 1) => _m.compose(_p.set(x, y, z), _q.setFromEuler(_e.set(rx, ry, rz, 'YXZ')), _s.set(sx, sy, sz)).clone()

// ---------- Werkzeug ----------
// Fläche mit gewünschter Außenseite n: dreht die Reihenfolge der Ecken selbst
export function flaeche(b, key, P, o = {}) {
  if (o.n) {
    const [a, c, d] = P, x1 = c[0] - a[0], y1 = c[1] - a[1], z1 = c[2] - a[2], x2 = d[0] - a[0], y2 = d[1] - a[1], z2 = d[2] - a[2]
    if ((y1 * z2 - z1 * y2) * o.n[0] + (z1 * x2 - x1 * z2) * o.n[1] + (x1 * y2 - y1 * x2) * o.n[2] < 0) { P = [...P].reverse(); if (o.uvs) o = { ...o, uvs: [...o.uvs].reverse() } }
  }
  roh(b, key, P, o)
}
const lager = new Map()
const merke = (id, fn) => { let g = lager.get(id); if (!g) lager.set(id, (g = fn())); return g }
// Haut über Querschnitte: reihen[i] = Punkte von rechts unten über das Dach nach links unten, i von hinten nach vorne
function haut(reihen) {
  const g = new THREE.BufferGeometry(), n = reihen[0].length, P = [], I = []
  for (const r of reihen) for (const p of r) P.push(...p)
  for (let i = 0; i < reihen.length - 1; i++) for (let j = 0; j < n - 1; j++) { const a = i * n + j, d = a + n; I.push(a, a + 1, d + 1, a, d + 1, d) }
  g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.setIndex(I); g.computeVertexNormals()
  return g
}
const kurve = (K, u, k) => { let i = 0; while (i < K.length - 2 && u > K[i + 1][0]) i++; const a = K[i], b = K[i + 1], t = Math.max(0, Math.min(1, (u - a[0]) / (b[0] - a[0]))), s = t * t * (3 - 2 * t) * 0.35 + t * 0.65; return a[k] + (b[k] - a[k]) * s }
// Rad: Reifen mit runder Schulter, vertiefte Felge mit fünf Speichen
const REIFEN = () => merke('reifen', () => { const p = [[0.19, -0.1], [0.27, -0.105], [0.31, -0.085], [0.32, -0.05], [0.32, 0.05], [0.31, 0.085], [0.27, 0.105], [0.19, 0.1], [0.19, 0.03]].map(([r, y]) => new THREE.Vector2(r, y)); return new THREE.LatheGeometry(p, 16) })
const ROLLE = (n, a = 1) => merke('rolle' + n + a, () => new THREE.CylinderGeometry(1, a, 1, n))
function rad(b, x, z, s, wr = 0.32, platt = 0) {
  const k = wr / 0.32, y = wr - platt
  if (b.grob) { b.geo(T, ROLLE(8), lage(x, y, z, 0, 0, Math.PI / 2, wr, 0.2 * k, wr), { uv: 'box', color: GUMMI }); b.geo('felge', ROLLE(8), lage(x + s * 0.005, y, z, 0, 0, Math.PI / 2, wr * 0.58, 0.21 * k, wr * 0.58), { uv: 'box' }); return }
  b.geo(T, REIFEN(), lage(x, y, z, 0, 0, -s * Math.PI / 2, k, k, k), { uv: 'box', color: GUMMI })
  b.geo(T, ROLLE(12), lage(x + s * 0.035 * k, y, z, 0, 0, Math.PI / 2, 0.195 * k, 0.01, 0.195 * k), { uv: 'box', color: 0x2a2b2d })
  for (let i = 0; i < 5; i++) { const w = i / 5 * 6.283 + z; b.box('felge', [x + s * 0.066 * k, y + Math.sin(w) * 0.1 * k, z + Math.cos(w) * 0.1 * k], [0.025, 0.045 * k, 0.2 * k], { rotX: -w }) }
  b.geo('felge', ROLLE(8), lage(x + s * 0.07 * k, y, z, 0, 0, Math.PI / 2, 0.05 * k, 0.04, 0.05 * k), { uv: 'box' })
  b.geo('felge', merke('ring', () => new THREE.TorusGeometry(0.195, 0.016, 4, 16)), lage(x + s * 0.085 * k, y, z, 0, Math.PI / 2, 0, k, k, k), { uv: 'box' })
}
// Scheibe aus dem Bild (2 × 2: Seite, Front, Seite gesprungen, Front gesprungen); P = 4 Ecken unten links, unten rechts, oben rechts, oben links
const FELD = { seite: [0, 0.5], front: [0.5, 0.5], seiteX: [0, 0], frontX: [0.5, 0] }
function scheibe(b, P, feld, n) { const [u, v] = FELD[feld], e = 0.004, a = u + e, c = u + 0.5 - e, d = v + e, f = v + 0.5 - e; flaeche(b, 'autofenster', P, { n, uvs: [[a, d], [c, d], [c, f], [a, f]] }) }
/** Zeichen aus dem Marken-Atlas auf eine Fläche: Mitte, Richtung u (nach rechts gelesen) und v (nach oben) */
export function aufdruck(b, name, c, u, v, w, h, color, n) {
  const [u0, v0, u1, v1] = zeichen(name), P = [[-1, -1], [1, -1], [1, 1], [-1, 1]].map(([i, j]) => [0, 1, 2].map(k => c[k] + u[k] * i * w / 2 + v[k] * j * h / 2))
  flaeche(b, 'zeichen', P, { uvs: [[u0, v0], [u1, v0], [u1, v1], [u0, v1]], color, n })
}

// ---------- Alltagswagen ----------
// Profil: [u = Längslage −1..1, Oberkante, halbe Breite]. haube/heck so, dass die Kabine auf ihrem Kollisionskasten sitzt
const PROFIL = [
  { t: [[-1, 0.62, 0.8], [-0.985, 0.8, 0.89], [-0.93, 0.9, 0.955], [-0.62, 0.935, 1], [0.1, 0.93, 1], [0.66, 0.925, 0.99], [0.86, 0.85, 0.955], [0.95, 0.77, 0.9], [0.985, 0.66, 0.85], [1, 0.52, 0.8]], unten: [-1.42, 1.44], oben: [-0.9, 0.62] },
  { t: [[-1, 0.62, 0.86], [-0.985, 0.86, 0.93], [-0.94, 0.925, 0.97], [-0.5, 0.935, 1], [0.3, 0.93, 1], [0.44, 0.93, 0.99], [0.76, 0.86, 0.965], [0.93, 0.76, 0.9], [0.985, 0.64, 0.85], [1, 0.5, 0.8]], unten: [-2.24, 1.0], oben: [-2.02, 0.32] },
  { t: [[-1, 0.6, 0.86], [-0.98, 0.84, 0.92], [-0.9, 0.93, 0.97], [-0.4, 0.945, 1], [0.4, 0.94, 1], [0.7, 0.93, 0.985], [0.88, 0.85, 0.94], [0.965, 0.74, 0.88], [0.99, 0.62, 0.84], [1, 0.5, 0.8]], unten: [-1.7, 1.2], oben: [-1.42, 0.5] },
]
const HOEHEN = [0, 0.3, 0.62, 0.88, 0.97, 1, 1.02], BREITEN = [0.955, 1, 1, 0.985, 0.93, 0.6, 0]
function rumpf(L, W, art, ax, grob) {
  return merke(`rumpf|${L}|${W}|${art}|${grob}`, () => {
    const ra = 0.385, wr = 0.32, us = new Set([-1, -0.985, -0.94, 0.94, 0.985, 1, 0, 0.66]), rand = [-0.75, 0.8]
    for (const u of rand) us.add(u)
    const w = grob ? [-1, 0, 1] : [-1, -0.98, -0.88, -0.68, -0.36, 0, 0.36, 0.68, 0.88, 0.98, 1]
    for (const s of [-1, 1]) for (const k of w) us.add((s * ax + k * ra) / (L / 2))
    const reihen = [...us].filter(u => u >= -1 && u <= 1).sort((a, b) => a - b).map(u => {
      const z = u * L / 2, top = kurve(PROFIL[art].t, u, 1), hw = kurve(PROFIL[art].t, u, 2) * W / 2
      let bot = 0.2 + Math.max(0, Math.abs(u) - 0.9) * 1.1; const d = Math.abs(Math.abs(z) - ax); if (d < ra) bot = Math.max(bot, wr + Math.sqrt(ra * ra - d * d))
      const halb = HOEHEN.map((h, i) => [hw * (d < ra && i === 0 ? 1.0 : BREITEN[i]), i ? Math.max(bot + i * 0.012, 0.2 + (top - 0.2) * h) : bot, z])
      return [...halb, ...halb.slice(0, -1).reverse().map(([x, y, q]) => [-x, y, q])]
    })
    const kappe = (r, dz) => r.map(([x, y, z]) => [x * 0.98, 0.42 + (y - 0.42) * 0.02, z + dz])
    return haut([kappe(reihen[0], 0), ...reihen, kappe(reihen[reihen.length - 1], 0)])
  })
}
function dach(W, z0, z1, y, grob) {
  return merke(`dach|${W}|${z0}|${z1}|${y}|${grob}`, () => {
    const hw = W / 2 - 0.21, zs = grob ? [z0 - 0.05, z0 + 0.1, z1 - 0.1, z1 + 0.05] : [z0 - 0.06, z0 - 0.02, z0 + 0.12, (z0 + z1) / 2, z1 - 0.12, z1 + 0.02, z1 + 0.06]
    return haut(zs.map((z, i) => { const e = i === 0 || i === zs.length - 1, k = e ? 0.92 : 1, h = e ? -0.035 : 0
      const halb = [[hw + 0.03, y - 0.03], [hw + 0.01, y + 0.02 + h], [hw - 0.1, y + 0.05 + h], [0, y + 0.065 + h]].map(([x, q]) => [x * k, q, z])
      return [...halb, ...halb.slice(0, -1).reverse().map(([x, q, v]) => [-x, q, v])] }))
  })
}
export function autoForm(b, L, W, H, art, o = {}) {
  const g = !!b.grob, r = o.schuss, ax = L / 2 - (art === 2 ? 0.62 : 0.78), P = PROFIL[art], lack = 'auto_lack', vorn = L / 2
  b.geo(lack, rumpf(L, W, art, ax, g), lage(0, 0, 0), { uv: 'box' })
  // Unterboden und dunkle Radkästen
  b.box({ all: T, py: null }, [0, 0.3, 0], [W - 0.5, 0.2, L - 0.5], { color: DUNKEL })
  for (const s of [-1, 1]) for (const t of [-1, 1]) {
    if (!g) b.geo(T, merke('kasten', () => { const q = new THREE.CylinderGeometry(0.385, 0.385, 1, 10, 1, true, -Math.PI / 2, Math.PI); q.index.array.reverse(); q.attributes.normal.array.forEach((v, i, a) => { a[i] = -v }); return q.applyMatrix4(new THREE.Matrix4().makeBasis(new THREE.Vector3(0, 0, 1), new THREE.Vector3(1, 0, 0), new THREE.Vector3(0, 1, 0))) }), lage(s * (W / 2 - 0.16), 0.32, t * ax, 0, 0, 0, 0.3, 1, 1), { uv: 'box', color: 0x0d0d0e })
    b.box(s > 0 ? { px: T } : { nx: T }, [s * (W / 2 - 0.3), 0.5, t * ax], [0.02, 0.44, 0.78], { color: 0x0d0d0e })
    rad(b, s * (W / 2 - 0.125), t * ax, s, 0.32, r && s < 0 && t > 0 ? 0.045 : 0)
  }
  // Kabine: Scheiben, Säulen, Dach
  const y0 = 0.915, y1 = H - 0.065, [u0, u1] = P.unten, [o0, o1] = P.oben, wu = W / 2 - 0.085, wo = W / 2 - 0.225, X = r ? 'X' : ''
  for (const s of [-1, 1]) {
    const Q = [[s * wu, y0, u0], [s * wu, y0, u1], [s * wo, y1, o1], [s * wo, y1, o0]]
    scheibe(b, Q, r && r() < 0.7 ? 'seiteX' : 'seite', [s, 0.3, 0]) // u läuft nach vorn: Lenkrad auf beiden Seiten vorn
    const saeule = (zu, zo, d, br) => { const e = s * 0.012; flaeche(b, lack, [[s * wu + e, y0, zu - br], [s * wu + e, y0, zu + br], [s * wo + e, y1, zo + d], [s * wo + e, y1, zo - d]], { n: [s, 0.2, 0], color: b.tint ?? 0xffffff }) }
    stange(b, lack, [s * (wu + 0.004), y0 - 0.01, u1 + 0.01], [s * (wo + 0.004), y1 + 0.01, o1 + 0.01], 0.034, 0.03, g ? 3 : 5); stange(b, lack, [s * (wu + 0.004), y0 - 0.01, u0], [s * (wo + 0.004), y1 + 0.01, o0], 0.036, 0.034, g ? 3 : 5)
    const m0 = (u0 + u1) / 2 - 0.12, mo = (o0 + o1) / 2; saeule(m0, mo, 0.035, 0.045)
    if (art === 1) saeule(u0 + 0.95, o0 + 0.86, 0.035, 0.05); else if (art === 0) saeule(u0 + 0.2, o0 + 0.11, 0.1, 0.2); else saeule(u0 + 0.12, o0 + 0.08, 0.08, 0.13)
    flaeche(b, T, [[s * (wu + 0.02), y0 - 0.012, u0], [s * (wu + 0.02), y0 - 0.012, u1], [s * (wu + 0.012), y0 + 0.02, u1], [s * (wu + 0.012), y0 + 0.02, u0]], { n: [s, 0, 0], color: KUNST })
    if (!g) {
      for (const z of [u1 - 0.32, m0, art === 1 ? u0 + 0.95 : u0 + 0.42]) if (Math.abs(Math.abs(z) - ax) > 0.05) b.box(s > 0 ? { px: T } : { nx: T }, [s * (W / 2 + 0.002), z < -ax + 0.4 ? 0.8 : 0.58, z], [0.001, z < -ax + 0.4 ? 0.14 : 0.56, 0.012], { color: 0x0b0b0c })
      for (const z of [m0 + 0.12, u0 + (art === 1 ? 1.1 : 0.55)]) b.box({ all: T }, [s * (W / 2 + 0.008), 0.775, z], [0.024, 0.026, 0.16], { color: 0x9a9ea2 })
      b.geo(lack, ROLLE(8), lage(s * (W / 2 + 0.06), y0 + 0.09, u1 - 0.32, Math.PI / 2, 0, 0, 0.1, 0.09, 0.062), { uv: 'box' }); b.box(T, [s * (W / 2 - 0.02), y0 + 0.045, u1 - 0.32], [0.1, 0.03, 0.05], { color: KUNST })
      b.box({ px: T, nx: T, py: T }, [s * (W / 2 - 0.005), 0.235, 0], [0.03, 0.07, 2 * ax - 0.8], { color: KUNST }) // Schweller
    }
  }
  const mitte = (y, z) => [[-wu, y0, z[0]], [wu, y0, z[0]], [wo, y1, z[1]], [-wo, y1, z[1]]], F = mitte(0, [u1, o1]), R = mitte(0, [u0, o0])
  scheibe(b, F, r && r() < 0.75 ? 'frontX' : 'front', [0, 0.4, 1]); scheibe(b, [R[1], R[0], R[3], R[2]], r && r() < 0.6 ? 'frontX' : 'front', [0, 0.4, -1])
  b.geo(lack, dach(W, o0, o1, y1 - 0.005, g), lage(0, 0, 0), { uv: 'box' })
  if (!g) for (const z of [o0, o1]) stange(b, lack, [-wo - 0.01, y1 + 0.012, z], [wo + 0.01, y1 + 0.012, z], 0.034, 0.034, 5) // Rahmen über Front- und Heckscheibe
  // Leuchten, Grill, Stoßfänger, Schilder: vorne und hinten auf der runden Nase
  const nase = u => [kurve(P.t, u, 1), kurve(P.t, u, 2) * W / 2]
  for (const s of [-1, 1]) {
    const [, hv] = nase(0.975), [, hh] = nase(-0.985)
    // Scheinwerfer: dunkles Gehäuse, zwei Lampen, orange Blinker außen
    b.at(s * (hv - 0.19), 0, vorn - 0.052, s * 0.2, q => {
      q.box(T, [0, 0.665, 0], [0.37, 0.135, 0.1], { color: g ? 0xaeb4b4 : 0x24272a })
      if (g) return
      for (const k of [-1, 1]) q.geo(T, ROLLE(10), lage(k * 0.075 - s * 0.03, 0.665, 0.052, Math.PI / 2, 0, 0, 0.052, 0.012, 0.052), { uv: 'box', color: r && s > 0 ? 0x33363a : 0xd2d8d8 })
      q.box(T, [s * 0.155, 0.665, 0.012], [0.045, 0.11, 0.095], { color: 0xb8682a })
    })
    b.box(T, [s * (hh - 0.13), 0.72, -vorn + 0.03], [0.24, art === 1 ? 0.2 : 0.13, 0.07], { color: 0x6b1210 }); if (!g) b.box(T, [s * (hh - 0.13), 0.7, -vorn + 0.005], [0.2, 0.035, 0.05], { color: 0xc9a27a })
  }
  const breit = kurve(P.t, 1, 2) * W
  b.box(T, [0, 0.36, vorn - 0.02], [breit, 0.17, 0.1], { color: KUNST }); b.box(T, [0, 0.38, -vorn + 0.02], [breit, 0.18, 0.1], { color: KUNST })
  if (!g) {
    b.box(T, [0, 0.6, vorn - 0.012], [0.62, 0.1, 0.03], { color: 0x0e0f10 }); for (let i = 0; i < 3; i++) b.box('felge', [0, 0.57 + i * 0.03, vorn + 0.006], [0.6, 0.007, 0.01])
    for (const s of [-1, 1]) b.box({ pz: T, nz: T }, [0, s > 0 ? 0.4 : 0.56, s * (vorn + 0.035)], [0.5, 0.11, 0.012], { color: 0xcfcdc2 })
    for (const s of [-1, 1]) stange(b, T, [s * 0.05, y0 + 0.03, u1 + 0.02], [s * 0.05 + 0.5, y0 + 0.055, u1 - 0.03], 0.008, 0.006, 3, 0x0c0c0d) // Wischer
  }
  if (r && !g) schuesse(b, r, W / 2 + 0.004, L)
}
/** Derselbe Wagen für die Ferne (ab etwa 80 m): Umriss, Scheiben, Räder als Flächen, unter 60 Dreiecke. streife = Farben des KORDON */
export function autoFern(b, L, W, H, art, streife = false) {
  const { unten: [u0, u1], oben: [o0, o1] } = PROFIL[art], h = L / 2, w = W / 2, wu = w - 0.085, wo = w - 0.225, y0 = 0.92, y1 = H - 0.03, c = streife ? KORDON.blau : b.tint ?? 0xffffff, F = (P, n, key = 'auto_lack', color = c) => flaeche(b, key, P, { n, color })
  const heck = art === 0 ? 0.86 : 0.9
  for (const s of [-1, 1]) {
    F([[s * w, 0.24, -h], [s * w, 0.24, h], [s * w, 0.68, h], [s * w, y0, u1], [s * w, y0, u0], [s * w, heck, -h]], [s, 0, 0]); scheibe(b, [[s * wu, y0, u0], [s * wu, y0, u1], [s * wo, y1, o1], [s * wo, y1, o0]], 'seite', [s, 0.3, 0])
    if (streife) F([[s * (w + 0.006), 0.32, -0.98], [s * (w + 0.006), 0.32, 0.98], [s * (w + 0.006), 0.86, 0.98], [s * (w + 0.006), 0.86, -0.98]], [s, 0, 0], T, KORDON.weiss)
    for (const t of [-1, 1]) { const z = t * (h - (art === 2 ? 0.62 : 0.78)), x = s * (w + 0.01), R = [[-0.33, 0.2], [-0.16, 0], [0.16, 0], [0.33, 0.2], [0.33, 0.46], [0.16, 0.64], [-0.16, 0.64], [-0.33, 0.46]]; F(R.map(([a, y]) => [x, y, z + a]), [s, 0, 0], T, GUMMI); F([[x + s * 0.004, 0.18, z - 0.14], [x + s * 0.004, 0.18, z + 0.14], [x + s * 0.004, 0.46, z + 0.14], [x + s * 0.004, 0.46, z - 0.14]], [s, 0, 0], T, 0x7c7f82) }
    F([[s * (w - 0.42), 0.6, h + 0.006], [s * (w - 0.08), 0.6, h + 0.006], [s * (w - 0.08), 0.72, h + 0.006], [s * (w - 0.42), 0.72, h + 0.006]], [0, 0, 1], T, 0xaeb4b4); F([[s * (w - 0.34), 0.64, -h - 0.006], [s * (w - 0.08), 0.64, -h - 0.006], [s * (w - 0.08), 0.78, -h - 0.006], [s * (w - 0.34), 0.78, -h - 0.006]], [0, 0, -1], T, 0x6b1210)
  }
  const quer = (a, za, c2, zb, wa, wb, n, key, col) => F([[-wa, a, za], [wa, a, za], [wb, c2, zb], [-wb, c2, zb]], n, key, col)
  quer(0.24, h, 0.68, h, w, w, [0, 0, 1]); quer(0.68, h, y0, u1, w, w, [0, 1, 0.2]); quer(y1, o1, y1, o0, wo, wo, [0, 1, 0]); quer(y0, u0, heck, -h, w, w, [0, 1, 0]); quer(0.24, -h, heck, -h, w, w, [0, 0, -1])
  quer(0.28, h + 0.004, 0.45, h + 0.004, w, w, [0, 0, 1], T, KUNST); quer(0.28, -h - 0.004, 0.47, -h - 0.004, w, w, [0, 0, -1], T, KUNST)
  scheibe(b, [[-wu, y0, u1], [wu, y0, u1], [wo, y1, o1], [-wo, y1, o1]], 'front', [0, 0.4, 1]); scheibe(b, [[wu, y0, u0], [-wu, y0, u0], [-wo, y1, o0], [wo, y1, o0]], 'front', [0, 0.4, -1])
}
// Einschussreihen an den Flanken, dunkle Löcher mit blankem Rand
function schuesse(b, r, x, L) {
  for (const s of [-1, 1]) for (let i = 0; i < 2; i++) { const z = (r() - 0.5) * L * 0.62, y = 0.6 + r() * 0.12; b.at(s * x, 0, z, s * Math.PI / 2, q => { wandFleck(q, r() < 0.5 ? 'garbe1' : 'garbe2', 0.008, y - 0.006, 0, 0.95, 0.5, 0xb9b4aa); wandFleck(q, r() < 0.5 ? 'garbe1' : 'garbe2', 0, y, 0.002, 0.95, 0.5, 0x0c0b0a) }) }
}

// ---------- KORDON ----------
// Lichtbalken: Sockel, zwei blinkende Hauben, helles Mittelstück
function lichtbalken(b, y, z, w, an) {
  b.box(T, [0, y + 0.03, z], [w, 0.05, 0.26], { color: 0x202226 })
  for (const s of [-1, 1]) b.box(an ? (s > 0 ? 'blaulicht' : 'blaulicht2') : T, [s * w * 0.31, y + 0.1, z], [w * 0.34, 0.1, 0.22], { color: 0x25406e })
  b.box(T, [0, y + 0.09, z], [w * 0.2, 0.08, 0.2], { color: 0xc9ced2 })
}
export function streifenwagen(b, o = {}) {
  const L = 4.4, W = 1.8, H = 1.45, t0 = b.tint; b.tint = KORDON.blau
  autoForm(b, L, W, H, 0, o); b.tint = t0
  for (const s of [-1, 1]) { // weiße Türen, gelbes Karoband, Schriftzug, Ringzeichen auf dem Kotflügel
    const x = v => s * (W / 2 * v + 0.004), z0 = -0.98, z1 = 0.98, S = [[0.3, 0.985], [0.42, 1], [0.66, 1], [0.86, 0.985]]
    for (let i = 0; i < 3; i++) flaeche(b, T, [[x(S[i][1]), S[i][0], z0], [x(S[i][1]), S[i][0], z1], [x(S[i + 1][1]), S[i + 1][0], z1], [x(S[i + 1][1]), S[i + 1][0], z0]], { n: [s, 0, 0], color: KORDON.weiss })
    const u = [0, 0, -s], v = [0, 1, 0]
    aufdruck(b, 'kordon', [x(1.004), 0.635, 0], u, v, 1.5, 0.3, KORDON.blau, [s, 0, 0]); aufdruck(b, 'karo', [x(1.004), 0.4, 0], u, v, 1.9, 0.12, KORDON.gelb, [s, 0, 0])
    aufdruck(b, 'karo', [x(1.004), 0.8, -1.66], u, v, 0.8, 0.08, KORDON.gelb, [s, 0, 0])
  }
  aufdruck(b, 'ring', [0, 0.955, -1.75], [-1, 0, 0], [0, 0, 1], 0.4, 0.4, KORDON.weiss, [0, 1, 0]); aufdruck(b, 'k7', [0, H + 0.008, -0.45], [1, 0, 0], [0, 0, -1], 0.62, 0.4, KORDON.weiss, [0, 1, 0])
  lichtbalken(b, H + 0.005, 0.12, 1.22, o.an)
}
/** Reste der KORDON-Bemalung auf einem Wrack (autoWrack zeichnet den Rest) */
export function streifenRest(b, W = 1.8, H = 1.45) {
  for (const s of [-1, 1]) { const x = s * (W / 2 + 0.012); flaeche(b, 'wrack', [[x, 0.5, -0.8], [x, 0.5, 0.7], [x, 0.8, 0.62], [x, 0.8, -0.86]], { n: [s, 0, 0], color: 0x9aa0a4 }); aufdruck(b, 'kordon', [x + s * 0.004, 0.655, -0.06], [0, 0, -s], [0, 1, 0], 1.3, 0.26, 0x1c2336, [s, 0, 0]) }
  b.box(T, [0.05, H - 0.03, 0.05], [1.15, 0.07, 0.24], { color: 0x17181a, rotZ: 0.05, rotY: 0.06 }); b.box(T, [0.4, H + 0.03, 0.06], [0.3, 0.07, 0.2], { color: 0x1c2a44, rotZ: 0.05 })
}
const TRANSPORT = [[-1, 2.1, 0.94], [-0.985, 2.38, 0.98], [-0.93, 2.48, 1], [0.36, 2.5, 1], [0.46, 2.43, 0.99], [0.76, 1.36, 0.985], [0.9, 1.16, 0.95], [0.975, 0.98, 0.9], [1, 0.62, 0.86]]
function kasten(b, id, L, W, K, ax, wr, farbe, key) {
  const g = !!b.grob, geo = merke(`${id}|${g}`, () => {
    const ra = wr + 0.07, us = new Set([...K.map(k => k[0]), 0.6, 0]), w = g ? [-1, 0, 1] : [-1, -0.9, -0.6, 0, 0.6, 0.9, 1]
    for (const a of ax) for (const k of w) us.add((a + k * ra) / (L / 2))
    const R = [...us].filter(u => u >= -1 && u <= 1).sort((p, q) => p - q).map(u => {
      const z = u * L / 2, top = kurve(K, u, 1), hw = kurve(K, u, 2) * W / 2, d = Math.min(...ax.map(a => Math.abs(z - a))); let bot = 0.32; if (d < ra) bot = Math.max(bot, wr + Math.sqrt(ra * ra - d * d))
      const halb = [[0.97, 0], [1, 0.08], [1, 0.42], [0.98, 0.78], [0.945, 0.93], [0.8, 0.985], [0, 1.005]].map(([x, h], i) => [hw * x, i ? Math.max(bot + i * 0.012, 0.32 + (top - 0.32) * h) : bot, z])
      return [...halb, ...halb.slice(0, -1).reverse().map(([x, y, q]) => [-x, y, q])] })
    const kappe = r => r.map(([x, y, z]) => [x * 0.99, 0.5 + (y - 0.5) * 0.02, z]); return haut([kappe(R[0]), ...R, kappe(R[R.length - 1])])
  })
  b.geo(key, geo, lage(0, 0, 0), { uv: 'box', color: farbe }); b.box({ all: T, py: null }, [0, 0.42, 0], [W - 0.5, 0.24, L - 0.5], { color: DUNKEL })
  for (const s of [-1, 1]) for (const a of ax) { b.box(s > 0 ? { px: T } : { nx: T }, [s * (W / 2 - 0.34), 0.6, a], [0.02, 0.6, wr * 2.4], { color: 0x0d0d0e }) }
}
export function mannschaftswagen(b, { brand = false, an = false, r } = {}) {
  const L = 5.4, W = 2.1, g = !!b.grob, key = brand ? 'wrack' : 'auto_lack_vc', wr = 0.38, ax = [-1.55, 1.62]
  kasten(b, 'transport', L, W, TRANSPORT, ax, wr, brand ? 0x5c5753 : KORDON.blau, key)
  for (const s of [-1, 1]) for (const a of ax) brand ? b.geo('wrack', ROLLE(10), lage(s * (W / 2 - 0.16), 0.27, a, 0, 0, Math.PI / 2, 0.27, 0.2, 0.27), { uv: 'box', color: 0x4a423c }) : rad(b, s * (W / 2 - 0.15), a, s, wr)
  const glas = (P, feld, n) => brand ? flaeche(b, 'innen_dunkel', P, { n }) : scheibe(b, P, feld, n)
  for (const s of [-1, 1]) {
    const x = s * (W / 2 + 0.004), xo = s * (W / 2 * 0.985 + 0.004), n = [s, 0, 0]
    if (!brand) { flaeche(b, T, [[x, 0.62, -2.45], [x, 0.62, 1.05], [x, 1.22, 1.05], [x, 1.22, -2.45]], { n, color: KORDON.weiss }); aufdruck(b, 'karo', [x + s * 0.003, 0.7, -0.7], [0, 0, -s], [0, 1, 0], 3.4, 0.16, KORDON.gelb, n) } else flaeche(b, 'wrack', [[x, 0.7, -2.3], [x, 0.7, 0.9], [x, 1.18, 0.7], [x, 1.18, -2.4]], { n, color: 0x8d9296 })
    aufdruck(b, 'kordon', [x + s * 0.004, 0.99, -0.75], [0, 0, -s], [0, 1, 0], 2.2, 0.4, brand ? 0x232a3a : KORDON.blau, n)
    for (const z of [-1.95, -1.0, -0.05]) { const q = [[xo, 1.46, z - 0.4], [xo, 1.46, z + 0.4], [xo - s * 0.03, 2.02, z + 0.4], [xo - s * 0.03, 2.02, z - 0.4]]; glas(q, 'seite', n)
      if (!g) for (let i = -3; i <= 3; i++) b.box('metall_schwarz', [xo + s * 0.025, 1.74, z + i * 0.125], [0.014, 0.6, 0.014]); for (const y of g ? [] : [1.48, 1.74, 2.0]) b.box('metall_schwarz', [xo + s * 0.025, y, z], [0.02, 0.02, 0.86]) }
    const t = [[x, 1.38, 0.62], [x, 1.38, 1.6], [xo - s * 0.02, 2.04, 1.12], [xo - s * 0.03, 2.04, 0.62]]; glas(t, 'seite', n)
    if (!g) { for (const z of [0.5, 1.24, -0.52]) b.box(s > 0 ? { px: T } : { nx: T }, [x, 1.2, z], [0.001, 1.6, 0.014], { color: 0x0b0b0c }); b.box(T, [s * (W / 2 + 0.12), 1.55, 1.62], [0.16, 0.26, 0.08], { color: KUNST }) }
    b.box(T, [s * 0.74, 0.86, L / 2 - 0.03], [0.34, 0.18, 0.1], { color: brand ? 0x1a1816 : 0xd8dcda }); b.box(T, [s * 0.88, 1.0, -L / 2 + 0.02], [0.14, 0.5, 0.06], { color: brand ? 0x1a1816 : 0x6b1210 })
  }
  const f0 = 1.42, z0 = 0.745 * L / 2 + 0.03, z1 = 0.48 * L / 2 + 0.03; glas([[-0.86, f0, z0], [0.86, f0, z0], [0.8, 2.34, z1], [-0.8, 2.34, z1]], 'front', [0, 0.5, 1])
  if (!g) { for (let i = -5; i <= 5; i++) stange(b, 'metall_schwarz', [i * 0.155, f0 - 0.02, z0 + 0.05], [i * 0.145, 2.36, z1 + 0.05], 0.008, 0.008, 3); for (const k of [0, 0.33, 0.66, 1]) b.box('metall_schwarz', [0, f0 + k * 0.92, z0 + (z1 - z0) * k + 0.05], [1.72, 0.022, 0.022]) }
  b.box(T, [0, 0.5, L / 2 + 0.02], [1.86, 0.26, 0.14], { color: KUNST }); for (const y of [0.78, 1.0]) b.box('metall_schwarz', [0, y, L / 2 + 0.1], [1.3, 0.05, 0.05]); for (const x of [-0.6, 0, 0.6]) b.box('metall_schwarz', [x, 0.8, L / 2 + 0.1], [0.05, 0.6, 0.05]) // Rammbügel
  if (brand) b.box({ ny: T }, [0, 0.36, 0], [W - 0.05, 0.02, L - 0.06], { color: 0x141312 })
  if (brand && !g) { for (const a of ax) b.box(T, [0, 0.3, a], [W - 0.4, 0.12, 0.12], { color: 0x191715 }); for (const s of [-1, 1]) b.box(T, [s * 0.42, 0.28, 0], [0.12, 0.1, L - 0.5], { color: 0x201d1a }); stange(b, T, [0.2, 0.24, -2.5], [0.12, 0.26, 1.2], 0.05, 0.05, 6, 0x3a2a20); b.box(T, [-0.1, 0.26, 1.55], [0.6, 0.3, 0.7], { color: 0x23201d }) } // Unterseite: Rahmen, Achsen, Auspuff
  aufdruck(b, 'ring', [0, 1.72, -L / 2 - 0.008], [-1, 0, 0], [0, 1, 0], 0.62, 0.62, brand ? 0x3a3f4a : KORDON.weiss, [0, 0, -1]); aufdruck(b, 'k7', [0, 2.53, -0.8], [1, 0, 0], [0, 0, -1], 1.3, 0.8, brand ? 0x6a6e76 : KORDON.weiss, [0, 1, 0])
  if (brand) b.box('wrack', [0, 2.52, 0.75], [1.4, 0.08, 0.26], { color: 0x201d1b, rotZ: 0.04 }); else lichtbalken(b, 2.5, 0.75, 1.5, an)
}
const BUSP = [[-1, 2.5, 0.95], [-0.99, 2.78, 0.985], [-0.965, 2.86, 1], [0.955, 2.86, 1], [0.985, 2.72, 0.98], [1, 2.3, 0.94]]
export function bus(b, { r = Math.random, farbe = 0x9a8a5c } = {}) {
  const L = 10.5, W = 2.5, wr = 0.46, ax = [-2.9, 3.2], K = 'wrack', g = !!b.grob
  kasten(b, 'bus', L, W, BUSP, ax, wr, farbe, K)
  for (const s of [-1, 1]) {
    for (const a of ax) b.geo(K, ROLLE(12), lage(s * (W / 2 - 0.2), 0.36, a, 0, 0, Math.PI / 2, 0.36, 0.26, 0.36), { uv: 'box', color: 0x3a3430 })
    const x = s * (W / 2 + 0.004), n = [s, 0, 0]
    flaeche(b, K, [[x, 1.22, -5.1], [x, 1.22, 5.1], [x, 1.34, 5.1], [x, 1.34, -5.1]], { n, color: 0x4d5f4c })
    for (let i = 0; i < 8; i++) { const z = -4.45 + i * 1.25; if (s < 0 && (i === 2 || i === 6)) { flaeche(b, 'innen_dunkel', [[x, 0.42, z - 0.52], [x, 0.42, z + 0.52], [x, 2.42, z + 0.52], [x, 2.42, z - 0.52]], { n }); continue }
      flaeche(b, 'innen_dunkel', [[x, 1.42, z - 0.55], [x, 1.42, z + 0.55], [x, 2.4, z + 0.55], [x, 2.4, z - 0.55]], { n })
      if (!g) { for (let k = 0; k < 4; k++) { const u = z - 0.5 + r() * 0.8, l = 0.15 + r() * 0.5, o = r() < 0.5; flaeche(b, 'glas_dunkel', o ? [[x + s * 0.004, 1.42, u], [x + s * 0.004, 1.42, u + 0.24], [x + s * 0.004, 1.42 + l, u + 0.1]] : [[x + s * 0.004, 2.4, u], [x + s * 0.004, 2.4, u + 0.24], [x + s * 0.004, 2.4 - l, u + 0.12]], { n }) } if (r() < 0.6) b.at(x + s * 0.012, 0, z, s * Math.PI / 2, q => wandFleck(q, r() < 0.5 ? 'russ1' : 'russ2', 0, 2.75, 0, 1.6, 1.1, 0x0c0a09)) } }
    if (!g) for (let i = 0; i < 9; i++) b.box(K, [x, 1.9, -5.08 + i * 1.25], [0.03, 1.0, 0.1], { color: 0x4a443a })
  }
  for (const s of [-1, 1]) { const z = s * (L / 2 + 0.006); flaeche(b, 'innen_dunkel', [[-1.02, 1.3, z], [1.02, 1.3, z], [0.98, 2.3, z], [-0.98, 2.3, z]], { n: [0, 0, s] }); b.box(T, [0, 0.52, z], [2.3, 0.3, 0.08], { color: 0x2a2826 }); for (const t of [-1, 1]) b.box(T, [t * 0.92, 0.88, z], [0.3, 0.2, 0.04], { color: s > 0 ? 0x8d8f8a : 0x4a1210 }) }
  b.box(T, [0, 2.6, L / 2 + 0.02], [1.7, 0.26, 0.06], { color: 0x111213 })
}
