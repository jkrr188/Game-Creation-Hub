// Bau-Kit: umkämpfte Stadt – viertel({ krieg: 0..1 }). Zeichnet Kampfspuren in dieselben Sammel-Geometrien wie die Stadt
// (= ein Draw-Call je Material für das ganze Viertel): kaputte Fenster, Rußfahnen, Granattrichter, Ruinen-Oberkanten,
// Balkone, Fallrohre, Wracks, Sandsäcke, Barrikaden, Schutthaufen, Kabel, Papier. Dazu Rauch, Feuer und treibende Asche als
// drei Meshes, die allein der Grafikchip bewegt. Eigener Zufall: Straßen, Häuser und Autos des Viertels bleiben dieselben.
// Was Deckung ist, bekommt eine Kollision in seiner Form; was keine hat, ist flacher als 25 cm oder hängt über den Köpfen.
import * as THREE from 'three/webgpu'
import { attribute, cameraPosition, clamp, dFdx, dFdy, float, floor, fract, mix, positionView, saturate, sin, smoothstep, texture, uv, varying, vec2, vec3, vec4 } from 'three/tsl'
import { Batch, seeded } from './geo.js'
import { licht } from './mats.js'
import { ps1An } from '../ps1.js'
import { fleck, rauschen, zeichen } from './spuren.js'

const _p = new THREE.Vector3(), _n = new THREE.Vector3(), _a = new THREE.Vector3(), _b = new THREE.Vector3(), _q = new THREE.Quaternion(), _e = new THREE.Euler(), _c = new THREE.Color(), _b2 = new THREE.Color(), Y = new THREE.Vector3(0, 1, 0)
const lage = (x, y, z, ry = 0, rx = 0, rz = 0, sx = 1, sy = 1, sz = 1) => new THREE.Matrix4().compose(new THREE.Vector3(x, y, z), _q.setFromEuler(_e.set(rx, ry, rz, 'YXZ')).clone(), new THREE.Vector3(sx, sy, sz))

/** Freie Dreiecke in den Sammler: pts [[x,y,z]…] im Fächer, eigene UVs und Farbe. n = Normale (sonst gerechnet) */
export function flaeche(b, key, pts, { uvs, n, color = 0xffffff, normalen } = {}) {
  const k = b.bucket(key), base = k.pos.length / 3, N = new THREE.Matrix3().setFromMatrix4(b.m)
  if (!n) { _a.set(...pts[1]).sub(_p.set(...pts[0])); _b.set(...pts[2]).sub(_p); _n.crossVectors(_a, _b).normalize() } else _n.set(...n)
  _n.applyMatrix3(N).normalize(); _c.set(color)
  pts.forEach((p, i) => {
    _p.set(...p).applyMatrix4(b.m); k.pos.push(_p.x, _p.y, _p.z)
    if (normalen) { _a.set(...normalen[i]).applyMatrix3(N).normalize(); k.nor.push(_a.x, _a.y, _a.z) } else k.nor.push(_n.x, _n.y, _n.z)
    k.uv.push(...(uvs ? uvs[i] : [p[0], p[1]])); k.col.push(_c.r, _c.g, _c.b)
  })
  k.vc = true
  for (let i = 1; i < pts.length - 1; i++) k.idx.push(base, base + i, base + i + 1)
  b.tris += pts.length - 2
}
// Fleck an einer Wand (lokal: x entlang, y hoch, z nach außen) bzw. auf dem Boden
export const wandFleck = (b, name, x, y, z, w, h, color, dreh = 0) => {
  const [u0, v0, u1, v1] = fleck(name), c = Math.cos(dreh), s = Math.sin(dreh)
  flaeche(b, 'fleck', [[-1, -1], [1, -1], [1, 1], [-1, 1]].map(([i, j]) => [x + (i * c * w - j * s * h) / 2, y + (i * s * w + j * c * h) / 2, z]), { uvs: [[u0, v0], [u1, v0], [u1, v1], [u0, v1]], n: [0, 0, 1], color })
}
export const bodenFleck = (b, name, x, y, z, w, l, color, yaw = 0) => {
  const [u0, v0, u1, v1] = fleck(name), c = Math.cos(yaw), s = Math.sin(yaw)
  flaeche(b, 'fleck', [[-1, 1], [1, 1], [1, -1], [-1, -1]].map(([i, j]) => [x + (i * c * w + j * s * l) / 2, y, z + (-i * s * w + j * c * l) / 2]), { uvs: [[u0, v0], [u1, v0], [u1, v1], [u0, v1]], n: [0, 1, 0], color })
}
// Stange zwischen zwei Punkten (sechskantig, ohne Deckel)
const ROHR = new Map()
export function stange(b, key, p, q, r0, r1 = r0, seg = 5, color) {
  const k = seg + '|' + (r1 / r0).toFixed(2); let g = ROHR.get(k); if (!g) ROHR.set(k, (g = new THREE.CylinderGeometry(r1 / r0, 1, 1, seg, 1, true)))
  _a.set(...p); _b.set(...q); const l = _a.distanceTo(_b), M = new THREE.Matrix4().compose(_a.clone().add(_b).multiplyScalar(0.5), new THREE.Quaternion().setFromUnitVectors(Y, _b.clone().sub(_a).normalize()), new THREE.Vector3(r0, l, r0))
  b.geo(key, g, M, { uv: 'box', color })
}

// ---------- Baum: verzweigter Stamm, Krone aus Blattkarten (Normalen zeigen von der Kronenmitte weg → weiches Licht) ----------
const LAUB = [0x5f7a34, 0x6f8a3a, 0x86953c, 0x4c682e, 0x9a9440, 0x566f30]
export function baumForm(b, { kahl = false, karten = 84, gross = 1 } = {}) {
  const r = seeded(kahl ? 41 : 77), spitzen = []
  const ast = (p, d, l, w, t) => {
    const m = [p[0] + d[0] * l, p[1] + d[1] * l, p[2] + d[2] * l]
    stange(b, 'rinde', p, m, w, w * 0.66, t > 1 ? 4 : 6)
    if (t >= 1) spitzen.push(m)
    if (t >= 3 || (t === 2 && !kahl) || (t === 1 && karten < 60)) return
    const n = t === 0 ? 5 : 3, w0 = r() * 6.28
    for (let i = 0; i < n; i++) {
      const a = w0 + i / n * 6.28 + r() * 0.6, k = t === 0 ? 0.75 + r() * 0.35 : 0.6 + r() * 0.5, v = [d[0] + Math.cos(a) * k, d[1] * (t === 0 ? 0.85 : 0.75) + 0.15, d[2] + Math.sin(a) * k], q = Math.hypot(...v)
      ast(m, v.map(x => x / q), l * (t === 0 ? 0.62 : 0.68) * (0.8 + r() * 0.35), w * 0.58, t + 1)
    }
  }
  ast([0, 0, 0], [0.02, 1, 0.03], 2.35, 0.17, 0)
  if (kahl) return
  const M = [0, 4.3, 0]
  for (let i = 0; i < karten; i++) {
    const s = spitzen[i % spitzen.length], c = [s[0] + (r() - 0.5) * 1.15, s[1] + (r() - 0.35) * 1.0, s[2] + (r() - 0.5) * 1.15], g = (0.62 + r() * 0.4) * gross
    const E = new THREE.Matrix4().makeRotationFromEuler(_e.set((r() - 0.5) * 2.2, r() * 6.28, (r() - 0.5) * 1.4)), u = i % 2 / 2, v = (i >> 1) % 2 / 2
    const pts = [[-g, -g], [g, -g], [g, g], [-g, g]].map(([x, y]) => { _p.set(x, y, 0).applyMatrix4(E); return [_p.x + c[0], _p.y + c[1], _p.z + c[2]] })
    const innen = Math.min(1, Math.hypot(c[0], (c[1] - M[1]) * 0.9, c[2]) / 1.9)
    _c.set(LAUB[Math.floor(r() * LAUB.length)]).multiplyScalar(0.4 + innen * 0.75)
    flaeche(b, 'laub', pts, { uvs: [[u, v], [u + 0.5, v], [u + 0.5, v + 0.5], [u, v + 0.5]], color: _c.getHex(), normalen: pts.map(p => [p[0] - M[0], p[1] - M[1] + 0.9, p[2] - M[2]]) })
  }
}

// ---------- Deckung (Ursprung am Boden, Mitte; Breite 2,4 m, Tiefe 0,5 m, Höhe 1,05 m wie ihre Kollision) ----------
const SACK = [0x8a7d66, 0x7c715e, 0x958870, 0x6f6655, 0x857a68]
let sackG = null
function sackGeo() {
  if (sackG) return sackG
  const g = new THREE.BoxGeometry(1, 1, 1, 3, 1, 2), p = g.attributes.position, n = g.attributes.normal
  for (let i = 0; i < p.count; i++) { // Kissenform: Rand flach, Mitte bauchig, Enden zugenäht
    const x = p.getX(i) * 2, y = p.getY(i) * 2, z = p.getZ(i) * 2, bx = 1 - 0.2 * Math.abs(x) ** 3, bz = 1 - 0.22 * Math.abs(z) ** 3
    p.setXYZ(i, x / 2 * (1 - 0.05 * z * z), y / 2 * bx * bz * (1 - 0.18 * (Math.abs(x) > 0.9 ? 1 : 0)), z / 2 * (1 - 0.13 * x * x))
    _n.set(x ** 3 * 0.7, y * 0.9, z ** 3 * 0.8).normalize(); n.setXYZ(i, _n.x, _n.y, _n.z)
  }
  return (sackG = g)
}
export function sandsaecke(b, w = 2.4, h = 1.05, seed = 1, tiefe = 0.5, grob = false) {
  const r = seeded(seed), lagen = Math.round(h / (grob ? 0.26 : 0.15)), lh = h / lagen
  for (let l = 0; l < lagen; l++) {
    const n = Math.max(2, Math.round(w / 0.56)), bw = w / n, halb = l % 2 && l < lagen - 1
    for (let i = 0; i < (halb ? n + 1 : n); i++) {
      const rand = halb && (i === 0 || i === n), x = halb ? -w / 2 + i * bw + (i === 0 ? bw / 4 : i === n ? -bw / 4 : 0) : -w / 2 + (i + 0.5) * bw
      if (l === lagen - 1 && r() < 0.12) continue
      _c.set(r.pick(SACK)).multiplyScalar(0.72 + l / lagen * 0.3 + r() * 0.12)
      b.geo('sandsack', grob ? KISTE : sackGeo(), lage(x, (l + 0.5) * lh, (r() - 0.5) * 0.04, (r() - 0.5) * 0.12, 0, (r() - 0.5) * 0.06, (rand ? bw / 2 : bw) * 1.05, lh * (grob ? 0.94 : 1.3), tiefe * (0.96 + r() * 0.08)), { uv: 'box', color: _c.getHex() })
    }
  }
}
export function betonsperre(b, w = 2.4, h = 1.05, seed = 1) { // Leitwand mit schrägem Fuß, Warnstreifen, Macken und Ruß
  const r = seeded(seed), pr = [[0.25, 0], [0.25, 0.16], [0.17, 0.42], [0.15, h - 0.03], [0.12, h]], x0 = -w / 2, x1 = w / 2
  for (const s of [-1, 1]) for (let i = 0; i < pr.length - 1; i++) {
    const [z0, y0] = pr[i], [z1, y1] = pr[i + 1], P = [[x0, y0, s * z0], [x1, y0, s * z0], [x1, y1, s * z1], [x0, y1, s * z1]]
    flaeche(b, 'schutt', s > 0 ? P : P.reverse(), { color: [0x77746e, 0x989691, 0xa8a6a0, 0xb2b0aa][i] })
  }
  flaeche(b, 'schutt', [[x0, h, 0.12], [x1, h, 0.12], [x1, h, -0.12], [x0, h, -0.12]], { color: 0xcfc9bd, uvs: [[0, 0], [w, 0], [w, 0.24], [0, 0.24]] })
  for (const s of [-1, 1]) { const k = [...pr.map(([z, y]) => [s * w / 2, y, z]), ...pr.slice().reverse().map(([z, y]) => [s * w / 2, y, -z])]; flaeche(b, 'schutt', s > 0 ? k.reverse() : k, { color: 0xa8a297, n: [s, 0, 0], uvs: k.map(p => [p[2], p[1]]) }) }
  for (const s of [-1, 1]) { // Warnstreifen, abgestoßen
    const z = v => s * (0.17 - (v - 0.42) / (h - 0.45) * 0.02 + 0.006)
    for (let i = 0; i < 8; i++) if (r() < 0.86) { const x = x0 + 0.12 + i * (w - 0.24) / 8, d = (w - 0.24) / 16, P = [[x, 0.62, z(0.62)], [x + d, 0.62, z(0.62)], [x + d + 0.12, 0.82, z(0.82)], [x + 0.12, 0.82, z(0.82)]]; flaeche(b, 'schutt', s > 0 ? P : P.reverse(), { color: i % 2 ? 0x7a2015 : 0x8a2618 }) }
    b.at(0, 0, 0, s > 0 ? 0 : Math.PI, () => { wandFleck(b, r() < 0.5 ? 'garbe1' : 'garbe2', (r() - 0.5) * 1.4, 0.72, 0.185, 0.8, 0.5, 0x3a352f); wandFleck(b, 'russ1', (r() - 0.5) * 1.6, 0.52, 0.27, 1.0, 1.0, 0x1c1916) })
  }
  for (let i = 0; i < 7; i++) brocken(b, r, x0 + r() * w, 0.03, (r() < 0.5 ? -1 : 1) * (0.26 + r() * 0.2), 0.05 + r() * 0.09, 0xa39d92)
}
const BROCKEN = new THREE.IcosahedronGeometry(1, 0), BROCKEN_GROB = new THREE.OctahedronGeometry(1, 0), // grob: Stufe Niedrig
  ZIEGELF = [0x8f4a35, 0x9d5840, 0x7a3d2c, 0xa8705a], BETONF = [0x9a948a, 0x827d74, 0xb0aa9e, 0x6e6a63]
export function brocken(b, r, x, y, z, s, color) { b.geo('schutt', b.grob ? BROCKEN_GROB : BROCKEN, lage(x, y + s * 0.3, z, r() * 6, r() * 6, r() * 6, s * (0.7 + r() * 0.8), s * (0.5 + r() * 0.5), s * (0.7 + r() * 0.7)), { uv: 'box', color: color ?? (r() < 0.45 ? r.pick(ZIEGELF) : r.pick(BETONF)) }) }
function ziegel(b, r, x, y, z) { b.geo('schutt', KISTE, lage(x, y + 0.035, z, r() * 6, r() < 0.3 ? 0.4 : 0, 0, 0.23, 0.07, 0.11), { uv: 'box', color: r.pick(ZIEGELF) }) }
const KISTE = new THREE.BoxGeometry(1, 1, 1)
// Schutthügel: unregelmäßiger Kegel + Brocken + Bewehrung und Balken. rx/rz = Halbmesser, h = Höhe
export function schutthaufen(b, r, rx, rz, h, voll = 1) {
  const n = 15, ton = r.pick(BETONF), ringe = [[1, 0], [0.74, 0.42], [0.42, 0.82], [0, 1]], P = ringe.map(([k, y], j) => Array.from({ length: n }, (_, i) => { const a = i / n * 6.28, w = k * (0.84 + r() * 0.3); return [Math.cos(a) * rx * w, Math.max(j ? 0.02 : -0.02, y * h * (0.82 + r() * 0.3)), Math.sin(a) * rz * w] }))
  const top = [0, h, 0]
  for (let j = 0; j < 3; j++) for (let i = 0; i < n; i++) {
    const a = P[j][i], c = P[j][(i + 1) % n], d = j === 2 ? top : P[j + 1][(i + 1) % n], e = j === 2 ? null : P[j + 1][i], f = _c.set(ton).lerp(_b2.set(r() < 0.35 ? r.pick(ZIEGELF) : r.pick(BETONF)), 0.4).multiplyScalar(0.7 + j * 0.12).getHex(), Q = e ? [c, a, e, d] : [c, a, d]
    flaeche(b, 'schutt', Q, { color: f, uvs: Q.map(p => [p[0] + p[1], p[2]]) })
  }
  for (let i = 0; i < 52 * voll; i++) { const a = r() * 6.28, k = Math.sqrt(r()) * 1.12, y = Math.max(0, h * (1 - k) * 0.95); r() < 0.4 ? ziegel(b, r, Math.cos(a) * rx * k, y, Math.sin(a) * rz * k) : brocken(b, r, Math.cos(a) * rx * k, y, Math.sin(a) * rz * k, 0.08 + r() ** 2 * 0.27) }
  for (let i = 0; i < 4 * voll; i++) { const a = r() * 6.28, x = Math.cos(a) * rx * 0.5, z = Math.sin(a) * rz * 0.5; stange(b, 'metall_schwarz', [x, h * 0.35, z], [x + (r() - 0.5) * 0.7, h * (0.8 + r() * 0.5), z + (r() - 0.5) * 0.7], 0.012, 0.012, 3) }
  for (let i = 0; i < 2; i++) b.geo('bretter', KISTE, lage((r() - 0.5) * rx, h * 0.62, (r() - 0.5) * rz, r() * 6, 0.35 * (r() - 0.5), 0.5 * (r() - 0.5), 1.7, 0.09, 0.13), { uv: 'box', color: 0x6a5a48 })
}
// Barrikade aus Paletten, Reifen, Fass und Hausrat (2,6 × 1,2 × 0,9 m)
function barrikade(b, r) {

  for (const [x, z, ry, rx] of [[-0.68, 0.12, 0.08, -0.16], [0.62, 0.05, -0.1, -0.2]]) { // Paletten hochkant
    b.push(lage(x, 0, z, ry, rx))
    for (let i = 0; i < 7; i++) b.box({ all: 'bretter', ny: null }, [-0.52 + i * 0.173, 0.6, 0.06], [0.12, 1.2, 0.022], { color: r() < 0.3 ? 0x7d6a52 : 0xa08a6a })
    for (const y of [0.1, 0.6, 1.1]) b.box({ all: 'bretter', ny: null }, [0, y, 0], [1.2, 0.1, 0.09], { color: 0x86725a })
    b.pop()
  }
  const reif = new THREE.TorusGeometry(0.24, 0.1, b.grob ? 4 : 5, b.grob ? 6 : 10); for (let i = 0; i < 4; i++) b.geo('reifen', reif, lage(1.12 + (r() - 0.5) * 0.08, 0.1 + i * 0.19, -0.18, 0, Math.PI / 2 + (r() - 0.5) * 0.12), { uv: 'box' }); reif.dispose()
  fass(b, -1.08, 0, -0.18, r.pick([0x39506b, 0x7a3a26, 0x4d5a3a]))
  b.box('bretter', [-0.1, 0.36, -0.22], [0.75, 0.72, 0.42], { rotY: 0.2, color: 0x7a5c44 }); b.box('metall_schwarz', [-0.1, 0.36, -0.44], [0.6, 0.02, 0.02], { rotY: 0.2 })
  b.box('bretter', [0.15, 1.02, 0.02], [2.3, 0.14, 0.035], { rotZ: 0.07, rotX: -0.18, color: 0x9a8362 })
}
const FASS = new THREE.CylinderGeometry(0.29, 0.29, 0.86, 12), FASS_GROB = new THREE.CylinderGeometry(0.29, 0.29, 0.86, 7)
export function fass(b, x, y, z, color = 0x6a3a28) { b.geo('wrack', b.grob ? FASS_GROB : FASS, lage(x, y + 0.43, z), { uv: 'box', color }); if (!b.grob) for (const h of [0.02, 0.3, 0.58, 0.85]) b.geo('wrack', FASS, lage(x, y + h, z, 0, 0, 0, 1.05, 0.04, 1.05), { uv: 'box', color }) }

// ---------- Ausgebranntes Auto: dieselben Maße wie das Auto, dessen Kollision es behält ----------
export function autoWrack(b, r, L, W, H, art) {
  const lk = f => _c.set(f).multiplyScalar(0.8 + r() * 0.35).getHex(), K = 'wrack'
  const ax = L / 2 - (art === 2 ? 0.62 : 0.78), belt = 0.84, f0 = art === 1 ? 0.28 : 0.42, f1 = art === 1 ? -0.47 : art === 2 ? -0.4 : -0.3, cl = (f0 - f1) * L, cz = (f0 + f1) / 2 * L, dunkel = 0x3a332e
  const farb = [0x8a6a55, 0x6f5a4c, 0x4a423c, 0x9a745a]
  // Flanken: oberes Blech durchgehend, darunter Schweller zwischen den Rädern und kurze Ecken davor/dahinter → Radausschnitte bleiben frei
  const ra = 0.36, mi = 2 * (ax - ra), ek = L / 2 - ax - ra
  for (const s of [-1, 1]) {
    b.box(K, [s * (W / 2 - 0.05), 0.65, 0], [0.09, 0.34, L - 0.1], { color: lk(farb[0]), rotX: 0.008 * s }); b.box(K, [s * (W / 2 - 0.06), 0.34, 0], [0.08, 0.32, mi], { color: lk(farb[2]) })
    for (const t of [-1, 1]) b.box(K, [s * (W / 2 - 0.06), 0.36, t * (L / 2 - 0.05 - ek / 2)], [0.08, 0.28, ek], { color: lk(farb[1]) })
    if (!b.grob) for (const z of [cz + cl * 0.42, cz - 0.05, cz - cl * 0.4]) b.box('innen_dunkel', [s * (W / 2 - 0.002), 0.6, z], [0.008, 0.46, 0.022]) // Türfugen
    b.box(K, [s * (W / 2 - 0.045), 0.825, cz], [0.1, 0.025, cl], { color: dunkel })
  }
  for (const s of [-1, 1]) b.box(K, [0, 0.58, s * (L / 2 - 0.05)], [W - 0.1, 0.36, 0.09], { color: lk(farb[1]) })
  b.box(K, [0, belt - 0.02, L / 2 - (0.5 - f0) * L / 2], [W - 0.12, 0.04, (0.5 - f0) * L - 0.04], { color: lk(farb[3]), rotX: -0.16 }) // Haube aufgeworfen
  b.box(K, [0, belt - 0.04, -L / 2 + (0.5 + f1) * L / 2], [W - 0.12, 0.04, Math.max(0.1, (0.5 + f1) * L - 0.04)], { color: lk(farb[2]), rotX: 0.05 })
  b.box('innen_dunkel', [0, 0.4, 0], [W - 0.44, 0.3, L - 0.3]); b.box('innen_dunkel', [0, 0.68, L / 2 - 0.45], [W - 0.4, 0.2, 0.55])
  // Säulen und durchgesacktes Dach, Sitzgestelle, Lenkrad
  const yo = H - 0.1, z0 = cz + cl / 2, z1 = cz - cl / 2, d0 = z0 - cl * (art === 1 ? 0.17 : 0.26), d1 = z1 + cl * (art === 1 ? 0.03 : 0.14), wo = W / 2 - 0.2, wu = W / 2 - 0.09
  for (const s of [-1, 1]) for (const [p, q] of [[[s * wu, belt - 0.06, z0], [s * wo, yo, d0]], [[s * wu, belt - 0.06, cz - 0.05], [s * wo, yo - 0.02, cz - 0.08]], [[s * wu, belt - 0.06, z1], [s * wo, yo, d1]]]) stange(b, K, p, q, 0.045, 0.04, 4, lk(farb[2]))
  const D = [[-wo, yo, d0], [wo, yo - 0.03, d0], [wo, yo - 0.02, d1], [-wo, yo, d1]], m = [0.1, yo - 0.17, (d0 + d1) / 2]
  for (let i = 0; i < 4; i++) { const p = D[i], q = D[(i + 1) % 4]; flaeche(b, K, [p, q, m], { color: lk(farb[3]), uvs: [p, q, m].map(v => [v[0], v[2]]) }); flaeche(b, K, [q, p, m], { color: 0x2a2522 }) }
  if (!b.grob) for (const s of [-1, 1]) { b.box(K, [s * 0.38, 0.72, cz + 0.12], [0.44, 0.5, 0.07], { rotX: -0.25, color: dunkel }); b.box(K, [s * 0.38, 0.52, cz + 0.36], [0.44, 0.07, 0.42], { color: dunkel }) }
  // Räder: nackte Felgen, vorne schief; eine Tür hängt offen
  const rad = new THREE.CylinderGeometry(0.23, 0.23, 0.2, b.grob ? 6 : 12)
  for (const s of [-1, 1]) for (const t of [-1, 1]) { b.geo(K, rad, lage(s * (W / 2 - 0.13), 0.22, t * ax, t > 0 ? s * 0.2 : 0, 0, Math.PI / 2 + (r() - 0.5) * 0.24), { uv: 'box', color: 0x5a504a }); b.geo('innen_dunkel', rad, lage(s * (W / 2 - 0.12), 0.22, t * ax, 0, 0, Math.PI / 2, 0.7, 1.06, 0.7), { uv: 'box' }) }
  rad.dispose()
  b.box(K, [0.3, 0.3, L / 2 + 0.02], [W * 0.6, 0.12, 0.06], { rotZ: 0.22, color: 0x2c2826 }) // Stoßstange hängt
  bodenFleck(b, 'brand1', 0, 0.012, 0, W + 2.2, L + 1.6, 0x0f0d0c)
  for (let i = 0; i < (b.grob ? 2 : 8); i++) brocken(b, r, (r() - 0.5) * (W + 1.4), 0.01, (r() - 0.5) * (L + 1), 0.03 + r() * 0.06, 0x2c2825)
}

// ---------- Rauch, Feuer, Asche ----------
// Alle drei: ein Mesh, Ecken im Shader zur Kamera gedreht. quads: [{ x, y, z, w, h, s (Zufall 0..1), k (Dichte) }]
function tafeln(quads) {
  const g = new THREE.BufferGeometry(), P = [], U = [], A = [], B = [], I = []
  for (const q of quads) { const b = P.length / 3; for (const [i, j] of [[-1, 0], [1, 0], [1, 1], [-1, 1]]) { P.push(q.x, q.y, q.z); U.push((i + 1) / 2, j); A.push(q.w, q.h, q.s, q.k); B.push(q.f ?? 0) } I.push(b, b + 1, b + 2, b, b + 2, b + 3) }
  g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(U, 2)); g.setAttribute('kA', new THREE.Float32BufferAttribute(A, 4)); g.setAttribute('kF', new THREE.Float32BufferAttribute(B, 1)); g.setIndex(I)
  return g
}
const mesh = (g, m, name, order) => { const o = new THREE.Mesh(g, m); o.name = name; o.frustumCulled = false; o.castShadow = o.receiveShadow = o.userData.castShadow = false; o.renderOrder = order; o.userData.ownMat = true; o.raycast = () => { }; return o }
/** kriegsluft({ rauch: [...], feuer: [...], asche: n }) → Group. Farben folgen dem Tageslicht (licht.hell, licht.dunst). */
export function kriegsluft({ rauch = [], feuer = [], asche = 0 } = {}) {
  const gr = new THREE.Group(); gr.name = 'kriegsluft'
  const t = licht.zeit, N = rauschen(), A = attribute('kA', 'vec4'), basis = attribute('position', 'vec3'), F = attribute('kF', 'float')
  const zurKamera = () => { const d = cameraPosition.sub(basis), l = d.xz.length().max(0.01); return vec3(d.z.div(l), 0, d.x.div(l).negate()) } // waagrecht quer zum Blick
  // PS1-Shooter: Rauch und Feuer aus groben Bildpunkten (16 quer, Höhe passend) statt weicher Schwaden
  const grob = (q, hoch) => { const n = vec2(16, varying(hoch.mul(16)).max(8)); return mix(q, floor(q.mul(n)).add(0.5).div(n), ps1An) }
  const bild = (q, glatt) => texture(N, q).grad(dFdx(glatt), dFdy(glatt)) // Bildstufe aus der ungerundeten Koordinate, sonst Nähte zwischen den Klötzchen
  if (rauch.length) {
    const m = new THREE.MeshBasicNodeMaterial({ transparent: true, depthWrite: false, side: THREE.DoubleSide })
    const u0 = uv(), u = grob(u0, A.y.div(A.x)), neig = u0.y.mul(u0.y).mul(A.y).mul(0.32) // Wind drückt die Säule oben weg
    m.positionNode = basis.add(zurKamera().mul(u0.x.sub(0.5).mul(A.x))).add(vec3(neig, u0.y.mul(A.y), neig.mul(0.4)))
    const s = varying(A.z), k = varying(A.w), v = varying(A.y.div(A.x)), x = u.x.sub(0.5).mul(2)
    const lauf = t.mul(float(0.55).div(varying(A.y).max(4).sqrt()))
    const p1 = vec2(u.x.mul(0.42).add(s.mul(7)), u.y.mul(v).mul(0.42).sub(lauf)), n1 = bild(p1, u0.mul(vec2(1, v)).mul(0.42)), n2 = bild(vec2(u.x.mul(1.1).add(s.mul(3)).add(n1.r.mul(0.25)), u.y.mul(v).mul(1.1).sub(lauf.mul(1.7))), u0.mul(vec2(1, v)).mul(1.1))
    const n = n1.r.mul(0.6).add(n2.g.mul(0.4)), breite = mix(float(0.16), float(0.92), smoothstep(0, 0.75, u.y)), kern = float(1).sub(smoothstep(breite.mul(0.25), breite, x.add(n1.g.sub(0.5).mul(0.5)).abs()))
    m.opacityNode = saturate(kern.mul(smoothstep(0.26, 0.66, n.add(kern.mul(0.22)))).mul(smoothstep(0, 0.05, u.y)).mul(float(1).sub(smoothstep(0.55, 1, u.y))).mul(k)).mul(smoothstep(0.6, 3.5, positionView.z.negate()))
    const licht0 = mix(float(0.12), float(0.62), saturate(n2.r.mul(0.8).add(u.y.mul(0.4)).sub(kern.mul(0.25)))).mul(licht.hell)
    m.colorNode = vec4(licht.dunst.mul(licht0), 1)
    gr.add(mesh(tafeln(rauch), m, 'krieg-rauch', 1))
  }
  if (feuer.length) {
    const m = new THREE.MeshBasicNodeMaterial({ transparent: true, depthWrite: false, side: THREE.DoubleSide, blending: THREE.AdditiveBlending, fog: false })
    const u0 = uv(), u = grob(u0, A.y.div(A.x)); m.positionNode = basis.add(zurKamera().mul(u0.x.sub(0.5).mul(A.x))).add(vec3(0, u0.y.mul(A.y), 0))
    const s = varying(A.z), n1 = bild(vec2(u.x.mul(0.22).add(s.mul(5)), u.y.mul(0.3).sub(t.mul(0.62))), u0.mul(vec2(0.22, 0.3))), n2 = bild(vec2(u.x.mul(0.5).add(s.mul(9)), u.y.mul(0.55).sub(t.mul(1.15))), u0.mul(vec2(0.5, 0.55)))
    const x = u.x.sub(0.5).mul(2).add(n1.g.sub(0.5).mul(u.y).mul(1.1)).abs(), n = n1.r.mul(0.55).add(n2.g.mul(0.45))
    const d = saturate(float(1).sub(x.mul(1.15)).sub(u.y.mul(0.95)).add(n.sub(0.42).mul(1.7)).sub(float(1).sub(smoothstep(0, 0.08, u.y)).mul(0.3)).mul(1.5)).mul(float(1).sub(smoothstep(0.62, 0.98, u.y))).mul(float(1).sub(smoothstep(0.8, 1, u.x.sub(0.5).mul(2).abs())))
    m.colorNode = vec4(mix(mix(vec3(0.9, 0.09, 0.01), vec3(2.6, 0.75, 0.08), smoothstep(0.1, 0.5, d)), vec3(3.6, 2.3, 0.85), smoothstep(0.55, 1, d)).mul(smoothstep(0.02, 0.3, d)), 1)
    m.opacityNode = varying(A.w)
    gr.add(mesh(tafeln(feuer), m, 'krieg-feuer', 3))
  }
  if (asche > 0) { // Asche und Staub um die Kamera: 34 m großer Würfel, der sich mitdreht und an den Rändern umläuft
    const r = seeded(3), Q = []; for (let i = 0; i < asche; i++) { const glut = i % 9 === 0; Q.push({ x: r() * 34, y: r() * 14, z: r() * 34, w: glut ? 0.03 : 0.022 + r() * 0.05, h: glut ? 0.03 : 0.022 + r() * 0.05, s: r(), k: 1, f: glut ? 1 : 0 }) }
    const m = new THREE.MeshBasicNodeMaterial({ transparent: true, depthWrite: false, side: THREE.DoubleSide })
    const u = uv(), s = A.z, w = vec3(t.mul(0.9).add(sin(t.mul(0.7).add(s.mul(40))).mul(0.6)), t.mul(mix(float(-0.35), float(0.9), F)).add(sin(t.mul(1.3).add(s.mul(70))).mul(0.3)), t.mul(0.35).add(sin(t.mul(0.9).add(s.mul(55))).mul(0.5)))
    const G = vec3(34, 14, 34), c = fract(basis.add(w).sub(cameraPosition).div(G)).sub(0.5).mul(G).add(cameraPosition), rechts = vec3(cameraPosition.z.sub(c.z), 0, c.x.sub(cameraPosition.x)).normalize(), dreh = sin(t.mul(3).add(s.mul(90)))
    m.positionNode = c.add(rechts.mul(u.x.sub(0.5).mul(A.x))).add(vec3(0, u.y.sub(0.5).mul(A.y).mul(mix(dreh.abs().max(0.25), float(1), F)), 0))
    const g = varying(F), rund = float(1).sub(smoothstep(0.25, 0.5, u.sub(0.5).length()))
    m.colorNode = vec4(mix(licht.dunst.mul(licht.hell).mul(0.55), vec3(3.2, 0.9, 0.15), g), 1)
    m.opacityNode = rund.mul(smoothstep(0.7, 2, positionView.z.negate())).mul(float(1).sub(smoothstep(12, 17, positionView.z.negate()))).mul(clamp(mix(float(0.6), float(0.9), g), 0, 1))
    gr.add(mesh(tafeln(Q), m, 'krieg-asche', 4))
  }
  return gr
}

// ---------- Regie: gehört zu einem Viertel ----------
/** krieg({ seed, k, tier, kulisse }) → K. viertel() ruft beim Bauen K.fenster/K.wand/K.krone/K.platz/K.strasse auf. */
export function krieg({ seed = 1, k = 1, tier = 'high', kulisse = false, sammel = null, seg = null }) {
  const r = seeded(seed * 211 + 17), rich = tier !== 'low' && !kulisse, W = new Batch(sammel)
  if (sammel) W.seg = seg
  W.grob = !rich
  const K = {
    k, r, W, feuer: [], rauch: [], hindernisse: [], reich: rich,
    // Zustand eines Fensters
    fenster(eg) { const q = r() / k; return q < 0.2 ? 'kaputt' : q < 0.25 ? 'brand' : q < (eg ? 0.44 : 0.3) ? 'bretter' : 'heil' },
    laden() { const q = r(); return q < 0.42 ? 'rolltor' : q < 0.8 ? 'kaputt' : 'bretter' },
    glas(key) { return key === 'glas_licht' ? (r() < 0.42 ? 'glas_zimmer' : 'glas_tag') : key === 'glas_hell' ? 'glas_dunkel' : key },
    // Öffnung zeichnen (lokal: Wandebene z = 0, Laibung bis −dz). true = Rahmen weglassen
    oeffnung(b, art, x0, y0, x1, y1, dz, { laden = false } = {}) {
      const w = x1 - x0, h = y1 - y0, xm = (x0 + x1) / 2, ym = (y0 + y1) / 2, z = -dz + 0.004
      if (art === 'rolltor') {
        const auf = r() < 0.3 ? 0.35 + r() * 0.5 : 0
        if (auf) b.box({ pz: 'innen_dunkel' }, [xm, y0 + auf / 2, z], [w, auf, 0.001])
        b.box({ pz: 'rolltor' }, [xm, ym + auf / 2, z + 0.05], [w, h - auf, 0.001]); b.box({ pz: 'rahmen_anthrazit', ny: 'rahmen_anthrazit' }, [xm, y0 + auf + 0.04, z + 0.06], [w, 0.08, 0.05])
        if (rich) { if (r() < 0.6) wandFleck(b, r.pick(['schmier', 'pfeil', 'kreuz', 'stern']), xm + (r() - 0.5) * w * 0.3, ym, z + 0.075, 1.7, 1.5, r.pick([0xb8b2a4, 0x7a1f16, 0x1c1b1a, 0x2f4e6a])); if (r() < 0.7) wandFleck(b, r() < 0.5 ? 'garbe1' : 'garbe2', xm + (r() - 0.5) * w * 0.5, ym + (r() - 0.5) * h * 0.4, z + 0.08, 1.5, 1.1, 0x14110f) }
        return true
      }
      b.box({ pz: laden && rich ? 'laden_dunkel' : 'innen_dunkel' }, [xm, ym, z], [w, h, 0.001])
      if (art === 'bretter') {
        const n = rich ? Math.max(3, Math.round(h / 0.42)) : 2
        for (let i = 0; i < n; i++) if (r() < 0.88) b.box({ all: 'bretter', nz: null }, [xm + (r() - 0.5) * 0.08, y0 + h * (i + 0.5) / n, 0.02 + i % 2 * 0.012], [w + 0.14 + r() * 0.12, rich ? Math.min(0.3, h / n * 0.8) : h / n * 0.7, 0.03], { rotZ: (r() - 0.5) * 0.13, color: r.pick([0x9a8264, 0x84705a, 0xad9676, 0x6f5e4a]) })
        return false
      }
      if (art === 'brand') { if (rich) { wandFleck(b, r() < 0.5 ? 'russ1' : 'russ2', xm, y1 + 0.72, 0.012, w * 2.1, 3.1, 0x0c0a09); wandFleck(b, 'staub', xm, y0 - 0.3, 0.012, w * 1.5, 1.2, 0x14110f) } return true }
      // kaputt: Scherben im Rahmen, manchmal weht der Vorhang heraus
      const g0 = laden ? 'glas_tag' : 'glas_dunkel', zz = z + 0.03, sp = (P) => flaeche(b, g0, P.map(([x, y]) => [x, y, zz]), { n: [0, 0, 1] })
      const ns = rich ? laden ? 9 : 4 : 2
      for (let i = 0; i < ns; i++) { const s = i % 4, u = r(), l = (0.18 + r() * 0.4) * Math.min(h, 1.5), d = 0.12 + r() * 0.3
        if (s === 0) { const x = x0 + u * (w - d); sp([[x, y0], [x + d, y0], [x + d * r(), y0 + l]]) } else if (s === 1) { const x = x0 + u * (w - d); sp([[x + d, y1], [x, y1], [x + d * r(), y1 - l]]) }
        else if (s === 2) { const y = y0 + u * (h - d); sp([[x0, y + d], [x0, y], [x0 + l * 0.7, y + d * r()]]) } else { const y = y0 + u * (h - d); sp([[x1, y], [x1, y + d], [x1 - l * 0.7, y + d * r()]]) } }
      if (rich && !laden && r() < 0.42) K.tuch(b, xm - w * 0.22 * (r() < 0.5 ? 1 : -1), y1 - 0.06, -dz * 0.4, w * 0.5, h * (0.8 + r() * 0.5), r.pick([0xb8ad98, 0x9a7f6a, 0x8a9290, 0xa88a80]), 0.3)
      if (rich && r() < 0.3) wandFleck(b, r() < 0.5 ? 'garbe1' : 'garbe2', xm, y1 + 0.35, 0.012, w * 1.3, 1.0, 0x2a2521)
      return false
    },
    // Tuch: hängt an der Oberkante, bauscht nach außen; weht im Shader (uv.y: 0 oben fest, 1 unten frei)
    tuch(b, x, y, z, w, h, color, bausch = 0.15) {
      // drei Bahnen mit verschieden langem, ausgefranstem Ende; nach unten dreckiger
      const n = 4, m = 3, f = new THREE.Color(color).multiplyScalar(0.75)
      for (let j = 0; j < m; j++) {
        const l = h * (0.72 + r() * 0.38), xa = x - w / 2 + w * j / m, xb = xa + w / m, e = (r() - 0.5) * h * 0.22, za = (r() - 0.5) * 0.08
        for (let i = 0; i < n; i++) { const a = i / n, c = (i + 1) / n, q = t => z + (bausch + za) * Math.sin(t * 2.4) * t, s = i === n - 1 ? e : 0
          flaeche(b, 'stoff_wind', [[xa, y - l * c - s, q(c)], [xb, y - l * c + s, q(c)], [xb, y - l * a, q(a)], [xa, y - l * a, q(a)]], { uvs: [[xa, c], [xb, c], [xb, a], [xa, a]], color: f.clone().multiplyScalar(1 - a * 0.45).getHex() }) }
      }
    },
    // Fassade schmücken: L breit, Ht hoch, holes = Öffnungen [x0,y0,x1,y1,art]
    wand(b, L, Ht, holes, { typ, fass, us, rows, front, eg }) {
      if (!rich) return
      const stein = fass.startsWith('ziegel') || typ.gesims ? 'putz_weiss' : 'beton', frei = (x0, y0, x1, y1) => x0 > -L / 2 + 0.05 && x1 < L / 2 - 0.05 && holes.every(o => o[2] < x0 || o[0] > x1 || o[3] < y0 || o[1] > y1)
      // Gewände + Verdachung um die Fenster, Lisenen an den Kanten, Bänder zwischen den Geschossen
      if (typ.gesims) for (const [x0, y0, x1, y1, art] of holes) if (art === 'fenster') {
        const xm = (x0 + x1) / 2, h = y1 - y0
        for (const s of [-1, 1]) b.box({ pz: stein, px: stein, nx: stein }, [s < 0 ? x0 - 0.075 : x1 + 0.075, y0 + h / 2, 0.025], [0.15, h + 0.06, 0.05])
        b.box({ all: stein, nz: null }, [xm, y1 + 0.09, 0.035], [x1 - x0 + 0.3, 0.18, 0.07]); b.box({ all: stein, nz: null }, [xm, y1 + 0.22, 0.09], [x1 - x0 + 0.46, 0.07, 0.18])
      }
      for (const s of [-1, 1]) b.box({ all: stein, nz: null, ny: null }, [s * (L / 2 - 0.16), Ht / 2, 0.04], [0.32, Ht, 0.08])
      if (typ.gesims) { if (!front) for (const [y] of rows) if (y > 2) b.box({ all: stein, nz: null }, [0, y - 0.95, 0.05], [L, 0.16, 0.1]) } else for (const [y] of rows) { b.box({ all: stein, nz: null }, [0, y - 0.55, 0.03], [L, 0.3, 0.06]) }
      b.box({ all: stein, nz: null }, [0, Ht - 0.12, 0.14], [L, 0.24, 0.28]); for (let x = -L / 2 + 0.35; x < L / 2; x += 0.7) if (typ.gesims) b.box({ all: stein, nz: null, py: null }, [x, Ht - 0.33, 0.09], [0.16, 0.2, 0.18])
      // Fallrohr
      const fx = (r() < 0.5 ? -1 : 1) * (L / 2 - 0.42), bis = r() < 0.25 ? 2.4 + r() * 2 : 0.1
      if (frei(fx - 0.06, bis, fx + 0.06, Ht)) { stange(b, 'zink', [fx, bis, 0.1], [fx, Ht - 0.3, 0.1], 0.055, 0.055, 6); for (let y = bis + 0.6; y < Ht - 1; y += 2.6) b.box('metall_schwarz', [fx, y, 0.07], [0.16, 0.04, 0.14]) }
      // Balkone: ganze Spalten über dem Erdgeschoss
      if (us.length && rows.length > 1 && r() < (typ.balkon ?? 0.62)) {
        const sp = us.filter((_, i) => (i + (L | 0)) % 2 === 0 && Math.abs(us[i]) < L / 2 - 1.3).slice(0, 3)
        for (const u of sp) for (const [y0] of rows) if (y0 > 3.4 && r() < 0.86) K.balkon(b, u, y0 - 0.72, Math.min(2.3, typ.abst * 0.82))
      }
      // Trichter in der Wand
      if (r() < 0.55 * k) for (let v = 0; v < 14; v++) { const x = (r() - 0.5) * (L - 3), y = 3.4 + r() * Math.max(1, Ht - 6), g = 0.7 + r() * 0.7; if (Ht > 6 && frei(x - g * 0.8, y - g * 0.7, x + g * 0.8, y + g * 0.7)) { K.trichter(b, x, y, g); break } }
      // Aushänge, Sprühfarbe, Klimageräte, Schüsseln, Kabel an der Wand
      if (eg || !front) for (let v = 0; v < 7; v++) { const x = (r() - 0.5) * (L - 1), y = 1.35 + r() * 0.5; if (!frei(x - 0.45, y - 0.55, x + 0.45, y + 0.55)) continue
        if (r() < 0.6) { const i = Math.floor(r() * 4), u = i % 2 / 2, o = 1 - (i >> 1) / 2, d = (r() - 0.5) * 0.12, B = [[-0.3, -0.4], [0.3, -0.4], [0.3, 0.4], [-0.3, 0.4]].map(([p, q]) => [x + p - q * d, y + q + p * d, 0.014]); flaeche(b, 'plakat', B, { n: [0, 0, 1], uvs: [[u, o - 0.5], [u + 0.5, o - 0.5], [u + 0.5, o], [u, o]] }) }
        else wandFleck(b, r.pick(['schmier', 'pfeil', 'kreuz', 'stern']), x, y, 0.013, 1.5, 1.3, r.pick([0x7a1f16, 0x1c1b1a, 0x2f4e6a, 0xcfc8b8])) }
      if (eg || !front) K.parolen(b, L, frei)
      for (let v = 0; v < 5; v++) { const x = (r() - 0.5) * (L - 1), y = 4.5 + r() * (Ht - 6); if (!frei(x - 0.45, y - 0.35, x + 0.45, y + 0.35)) continue
        if (r() < 0.5) { b.box({ all: 'kunststoff_weiss', nz: null }, [x, y, 0.2], [0.78, 0.52, 0.32]); b.box({ pz: 'kunststoff' }, [x - 0.12, y, 0.362], [0.42, 0.42, 0.002]) } else { stange(b, 'metall_schwarz', [x, y, 0], [x, y + 0.1, 0.35], 0.018, 0.018, 4); const g = new THREE.CylinderGeometry(0.34, 0.08, 0.1, 10); b.geo('kunststoff_weiss', g, lage(x, y + 0.14, 0.42, 0.5, 1.15), { uv: 'box' }); g.dispose() } }
      // Regenschlieren und großer Ruß unter der Traufe
      for (let v = 0; v < 2; v++) wandFleck(b, 'russ2', (r() - 0.5) * (L - 2), Ht - 1.9, 0.011, 2 + r() * 2, -3.4, 0x2a241f)
    },
    // Zeichen und Parolen der Bewohner, breit gemalt; dazwischen Bekanntmachungen des KORDON, übermalt. Eigener Zufall
    parolen(b, L, frei) {
      const q = K.q ||= seeded(seed * 367 + 3), FARBE = [0x7a1f16, 0xd3cbb6, 0x1c1b1a, 0x9a6a1c, 0x24476b], SATZ = [['bleiben', 3.2, 0.62], ['viertel', 3.4, 0.86], ['sperre', 3.2, 0.8], ['nein', 2.1, 0.72], ['strasse', 4.6, 0.94]]
      const male = (n, x, y, w, h, f, z = 0.016) => { const [u0, v0, u1, v1] = zeichen(n); flaeche(b, 'zeichen', [[x - w / 2, y - h / 2, z], [x + w / 2, y - h / 2, z], [x + w / 2, y + h / 2, z], [x - w / 2, y + h / 2, z]], { uvs: [[u0, v0], [u1, v0], [u1, v1], [u0, v1]], n: [0, 0, 1], color: f }) }
      for (let t = 0, da = 0; t < 9 && da < (rich ? 2 : 1); t++) {
        const a = q(), x = (q() - 0.5) * (L - 1), f = FARBE[Math.floor(q() * FARBE.length)]
        if (a < 0.4) { const g = 0.9 + q() * 0.7, y = 0.75 + g / 2 + q() * 0.4; if (frei(x - g / 2, y - g / 2, x + g / 2, y + g / 2)) { male('giebel', x, y, g, g, [0xd3cbb6, 0x1c1b1a, 0xb07a1c, 0x24476b][Math.floor(q() * 4)]); da++ } }
        else if (a < 0.78) { const [n, w, h] = SATZ[Math.floor(q() * SATZ.length)], y = 1.2 + q() * 0.5, k = 0.7 + q() * 0.4; if (frei(x - w * k / 2, y - h * k / 2, x + w * k / 2, y + h * k / 2)) { male(n, x, y, w * k, h * k, f); da++ } }
        else if (frei(x - 0.55, 1.0, x + 0.55, 2.2)) { b.box({ pz: 'papier' }, [x, 1.6, 0.012], [0.9, 1.15, 0.001], { color: 0xb9bdb8 }); male('ring', x, 1.86, 0.4, 0.4, 0x1f2b45, 0.014); male('kordon', x, 1.5, 0.74, 0.16, 0x1f2b45, 0.014); male('namen', x, 1.24, 0.7, 0.26, 0x2a2c30, 0.014); if (q() < 0.6) male('giebel', x + 0.05, 1.6, 1.0, 1.0, 0xb07a1c, 0.018); da++ }
      }
    },
    balkon(b, x, y, w) {
      const t = 1.05, kap = r() < 0.16
      b.box({ all: 'beton', nz: null }, [x, y, t / 2], [w, 0.15, t]); for (const s of [-1, 1]) b.box({ all: 'beton', nz: null }, [x + s * w * 0.36, y - 0.2, 0.22], [0.14, 0.26, 0.44])
      const z = t - 0.05, y0 = y + 0.075, voll = r() < 0.3
      if (kap) { // Geländer abgerissen: hängt herunter
        b.push(lage(x, y0, z, 0, 0.5, 0.35)); b.box('metall_schwarz', [0.2, -0.5, 0.1], [w * 0.8, 0.045, 0.045]); for (let i = 0; i < 7; i++) b.box({ px: 'metall_schwarz', nx: 'metall_schwarz', pz: 'metall_schwarz' }, [0.2 - w * 0.36 + i * w * 0.12, -0.05, 0.1], [0.022, 0.9, 0.022]); b.pop(); return
      }
      b.box('metall_schwarz', [x, y0 + 0.98, z], [w, 0.045, 0.05]); b.box({ all: 'metall_schwarz', ny: null }, [x, y0 + 0.08, z], [w, 0.03, 0.03])
      for (const s of [-1, 1]) { b.box('metall_schwarz', [x + s * (w / 2 - 0.02), y0 + 0.98, t / 2], [0.045, 0.045, t]); if (voll) b.box({ all: 'rollladen', nz: null }, [x + s * (w / 2 - 0.02), y0 + 0.52, t / 2], [0.02, 0.84, t]) }
      if (voll) b.box({ pz: 'rollladen', nz: 'rollladen' }, [x, y0 + 0.52, z], [w, 0.84, 0.02])
      else { const n = Math.round(w / 0.16); for (let i = 0; i <= n; i++) b.box({ px: 'metall_schwarz', nx: 'metall_schwarz', pz: 'metall_schwarz' }, [x - w / 2 + i * w / n, y0 + 0.5, z], [0.02, 0.94, 0.02]); for (const s of [-1, 1]) for (let i = 1; i < 6; i++) b.box({ px: 'metall_schwarz', nx: 'metall_schwarz' }, [x + s * (w / 2 - 0.02), y0 + 0.5, i * t / 6], [0.02, 0.94, 0.02]) }
      if (r() < 0.45) K.tuch(b, x + (r() - 0.5) * w * 0.5, y0 + 1.0, z + 0.04, 0.6 + r() * 0.6, 0.8 + r() * 0.7, r.pick([0xb7b0a0, 0x7d3a30, 0x4a5f73, 0x9a8a60, 0x68705c]), 0.06)
      if (r() < 0.3) b.box({ all: 'karton', ny: null }, [x + w * 0.22, y0 + 0.2, 0.4], [0.4, 0.4, 0.4], { rotY: r() })
    },
    // Granattrichter: Ziegelrand, dunkles Loch, vorstehende Steine, Ruß und Risse
    trichter(b, x, y, g) {
      const n = 13, form = (q, j) => Array.from({ length: n }, (_, i) => { const a = i / n * 6.283, w = g * q * (0.72 + ((Math.sin(i * 7.3 + x * 9) + 1) / 2) * 0.5 + (r() - 0.5) * j); return [x + Math.cos(a) * w, y + Math.sin(a) * w * 0.92, a] })
      wandFleck(b, 'brand1', x, y, 0.09, g * 4.4, g * 4.4, 0x171310); wandFleck(b, 'riss1', x, y, 0.092, g * 4, g * 4, 0x100e0c, r() * 6)
      const aus = form(1.0, 0.1), inn = form(0.66, 0.12)
      for (let i = 0; i < n; i++) { const a = aus[i], c = aus[(i + 1) % n], d = inn[(i + 1) % n], e = inn[i]; flaeche(b, 'ziegel_rot', [[a[0], a[1], 0.1], [c[0], c[1], 0.1], [d[0], d[1], 0.03], [e[0], e[1], 0.03]]) }
      flaeche(b, 'innen_dunkel', inn.map(p => [p[0], p[1], 0.032]), { n: [0, 0, 1] })
      for (let i = 0; i < 16; i++) { const p = inn[Math.floor(r() * n)], q = 0.95 + r() * 0.3; b.geo('schutt', KISTE, lage(x + (p[0] - x) * q, y + (p[1] - y) * q, 0.07, (r() - 0.5) * 0.7, 0, (r() - 0.5) * 0.9, 0.22, 0.075, 0.13), { uv: 'box', color: r.pick(ZIEGELF) }) }
      for (let i = 0; i < 4; i++) { const p = inn[Math.floor(r() * n)]; stange(b, 'metall_schwarz', [p[0], p[1], 0], [p[0] + (x - p[0]) * 0.6, p[1] + (y - p[1]) * 0.6, 0.18 + r() * 0.2], 0.012, 0.012, 3) }
    },
    // Oberkante einer Ruine statt Attika: zackige Mauerreste mit Fensterlöchern, Balken, Trümmer (Haus lokal, vorne = +z)
    ruine() { return r() < 0.3 * k },
    krone(b, w, d, Ht, fass) {
      const teil = 0.62, rand = (n, hoch) => { let h = hoch * r(), z = 0.4 + r(); return Array.from({ length: n }, (_, i) => { h += (r() - 0.5) * 1.1; if ((z -= teil) < 0) { h = r() ** 1.6 * hoch; z = 0.8 + r() * 2.6 } return Math.max(0.12, Math.min(hoch, h)) + (i === 0 || i === n - 1 ? hoch * 0.35 : 0) }) }
      const seite = (L, ox, oz, yaw, hoch) => b.at(ox, 0, oz, yaw, q => { const n = Math.floor(L / teil), t = L / n; rand(n, hoch).forEach((h, i) => { const x = -L / 2 + (i + 0.5) * t; q.box({ pz: fass, nz: 'ziegel_rot', px: 'ziegel_rot', nx: 'ziegel_rot', py: 'ziegel_rot' }, [x, Ht + h / 2, -0.17], [t, h, 0.34]); if (h > 0.5 && r() < 0.8) q.box({ all: 'ziegel_rot', nz: null }, [x + (r() - 0.5) * 0.3, Ht + h + 0.07, -0.17], [t * (0.3 + r() * 0.4), 0.15, 0.3]) }) })
      seite(w, 0, d / 2, 0, 3.1); seite(d - 0.7, w / 2, 0, Math.PI / 2, 2.6); seite(d - 0.7, -w / 2, 0, -Math.PI / 2, 2.6); seite(w, 0, -d / 2, Math.PI, 1.4)
      if (kulisse) return
      for (let i = 0; i < 7; i++) { const x = (r() - 0.5) * w * 0.9, a = r() * 0.9; b.box('holz_dunkel', [x, Ht + 0.7 + r() * 0.5, d / 2 - 1.4], [0.16, 0.2, 3.4], { rotX: -0.25 - a * 0.5, rotY: (r() - 0.5) * 0.7 }) }
      for (let i = 0; i < 6; i++) { const x = (r() - 0.5) * w * 0.9; stange(b, 'metall_schwarz', [x, Ht, d / 2 - 0.2], [x + (r() - 0.5) * 1.2, Ht + 1.5 + r() * 1.4, d / 2 - 0.2 + (r() - 0.3) * 0.8], 0.018, 0.018, 3) }
      for (let i = 0; i < 5; i++) wandFleck(b, r() < 0.5 ? 'russ1' : 'russ2', (r() - 0.5) * (w - 2), Ht - 1.1, d / 2 + 0.09, 2.4, -4.2, 0x100d0b)
    },
    // Schutt am Fuß einer Ruine (Gehweg, flach: ohne Kollision; h = Höhe des Gehwegs)
    fuss(b, w, z0, tiefe, cs) {
      // Schutthügel an der Wand, begehbar bleibt der halbe Gehweg
      if (rich || r() < 0.5) { const x = (r() - 0.5) * w * 0.5, rx = 1.6 + r() * Math.min(1.6, w * 0.14), h = 0.8 + r() * 0.5; b.at(x, 0, z0 + 0.35, 0, q => schutthaufen(q, r, rx, 1.15, h, rich ? 1.3 : 0.25)); const p = new THREE.Vector3(x, h * 0.4, z0 + 0.45).applyMatrix4(b.m); cs.box([p.x, p.y, p.z], [rx * 1.5, h * 0.8, 1.25], Math.atan2(b.m.elements[8], b.m.elements[0]), 'schutt') }
      for (let i = 0; i < (rich ? 80 : 20); i++) { const x = (r() - 0.5) * w * 0.94, z = z0 + r() ** 1.7 * tiefe; r() < 0.45 ? ziegel(b, r, x, 0, z) : brocken(b, r, x, 0, z, 0.05 + r() ** 2 * 0.17) } bodenFleck(b, 'staub', 0, 0.012, z0 + tiefe * 0.45, w, tiefe * 1.3, 0x9a9184); bodenFleck(b, 'staub', w * 0.2, 0.014, z0 + tiefe * 0.5, w * 0.6, tiefe * 1.6, 0x6e675d)
    },
    // freier Parkplatz am Bordstein (Mitte x/z, yaw = Fahrtrichtung, L = Länge): Deckung statt leerer Lücke
    platz(cs, x, z, yaw, L) {
      if (kulisse || r() > 0.85 * k) return
      const q = r(), art = q < 0.36 ? 'sand' : q < 0.64 ? 'schutt' : 'barrikade'
      const kasten = (w, h, d, ox = 0, oz = 0, tag = 'sandsack') => { const c = Math.cos(yaw), s = Math.sin(yaw); cs.box([x + ox * c + oz * s, h / 2, z - ox * s + oz * c], [w, h, d], yaw, tag); K.hindernisse.push({ x: x + ox * c + oz * s, z: z - ox * s + oz * c, yaw, w, l: d }) }
      W.at(x, 0, z, yaw, b => {
        if (art === 'sand') { sandsaecke(b, 2.0, 1.05, 1 + r.int(0, 5000), 0.5, !rich); kasten(2.0, 1.05, 0.5); b.at(-0.78, 0, -1.0, Math.PI / 2, q => sandsaecke(q, 1.4, 0.75, 1 + r.int(0, 5000), 0.5, !rich)); kasten(0.5, 0.75, 1.4, -0.78, -1.0) }
        else if (art === 'barrikade') { barrikade(b, r); kasten(2.5, 1.15, 0.62, 0, 0, 'barrikade') }
        else { const h = 0.95 + r() * 0.3, l = Math.min(1.9, L / 2 - 0.2); schutthaufen(b, r, 1.12, l, h, rich ? 1 : 0.25); kasten(1.7, h * 0.5, l * 1.5, 0, 0, 'schutt'); kasten(1.0, h * 0.9, l * 0.8, 0, 0, 'schutt') }
      })
    },
    // Wrack an der Stelle eines Autos
    wrack(kind, x, z, yaw, w, l, h, brennt) {
      if (kulisse) return
      W.at(x, 0, z, yaw, b => autoWrack(b, r, l, w, h, kind === 'kombi' ? 1 : kind === 'klein' ? 2 : 0))
      if (brennt) { const c = Math.cos(yaw), s = Math.sin(yaw), v = l * 0.32; K.brand(x + s * v, 0.72, z + c * v, 1); K.brand(x - s * 0.3 + c * 0.2, 0.62, z - c * 0.3, 0.7, false) }
    },
    brand(x, y, z, g = 1, rauch = true, streu = 0.6 * g) {
      for (let i = 0; i < 3; i++) K.feuer.push({ x: x + (r() - 0.5) * streu, y: y - 0.05, z: z + (r() - 0.5) * streu, w: (0.9 + r() * 0.5) * g, h: (1.15 + r() * 0.8) * g, s: r(), k: 1, licht: i === 0 && rauch })
      if (rauch) K.rauch.push({ x, y: y + 0.5, z, w: 5.5 * g, h: 17 * g, s: r(), k: 0.72 })
    },
    // Straßenstück von (x, z0) bis (x, z1) bzw. quer: Trichter, Papier, Schrott, Reifenspuren, Kabel
    strasse(c, a0, a1, laengs, S, GW, cs) {
      if (kulisse) return
      const at = (o, t) => laengs ? [c + o, t] : [t, c + o], len = a1 - a0, voll = rich ? 1 : 0.2, yaw0 = laengs ? 0 : Math.PI / 2
      for (let i = 0; i < 3; i++) { const [x, z] = at((r() - 0.5) * (S - 3), a0 + r() * len), g = 2.2 + r() * 2.6; bodenFleck(W, r() < 0.5 ? 'brand1' : 'brand2', x, 0.013, z, g, g, 0x100e0c, r() * 6); if (i === 0) { bodenFleck(W, 'riss1', x, 0.015, z, g * 1.3, g * 1.3, 0x0b0a09, r() * 6); for (let j = 0; j < 16 * voll; j++) { const w = r() * 6.28, q = g * (0.12 + r() * 0.4); brocken(W, r, x + Math.cos(w) * q, 0, z + Math.sin(w) * q, 0.04 + r() * 0.09, 0x4a4743) } } }
      for (let i = 0; i < 3; i++) { const [x, z] = at((r() - 0.5) * (S - 2), a0 + r() * len); bodenFleck(W, r.pick(['oel', 'riss2', 'reifen']), x, 0.012, z, 1.6 + r(), 3 + r() * 3, 0x15120f, yaw0 + (r() - 0.5) * 0.7) }
      for (let i = 0; i < 5; i++) { const [x, z] = at((r() < 0.5 ? -1 : 1) * (S / 2 - 0.5 - r() * 1.4), a0 + r() * len); bodenFleck(W, 'staub', x, 0.011, z, 3 + r() * 3, 3 + r() * 5, r.pick([0x9b9080, 0x7d7466, 0x5c554b]), r() * 6) }
      for (let i = 0; i < (rich ? 40 : 0); i++) { // Papier und Pappe, meist in der Gosse
        const s = r() < 0.5 ? -1 : 1, geh = r() < 0.35, o = geh ? s * (S / 2 + 0.3 + r() * (GW - 0.6)) : s * (S / 2 - 0.15 - r() ** 2 * 5), [x, z] = at(o, a0 + r() * len), y = (geh ? 0.15 : 0) + 0.016 + r() * 0.02, w = 0.07 + r() * 0.075, l = w * 1.4, a = r() * 6.28, q = [Math.cos(a), Math.sin(a)], kn = r() * 0.07
        flaeche(W, 'papier', [[-1, 1], [1, 1], [1, -1], [-1, -1]].map(([i, j], n) => [x + i * w * q[0] + j * l * q[1], y + (n % 2 ? kn : 0), z - i * w * q[1] + j * l * q[0]]), { n: [0, 1, 0], color: r.pick([0xaaa493, 0x968e7c, 0x856c4a, 0x6f7680, 0xa09a8c]) })
      }
      // Trümmerfelder: flach (unter 25 cm), mitten auf der Fahrbahn – darüber läuft man weg
      for (let i = 0; i < 6; i++) {
        const [x, z] = at((r() - 0.5) * (S - 2), a0 + 3 + r() * (len - 6)), R = 1.4 + r() * 1.8
        bodenFleck(W, 'staub', x, 0.014, z, R * 2.6, R * 2.6, 0x8d8578, r() * 6)
        for (let j = 0; j < (rich ? 34 : 5); j++) { const w = r() * 6.28, q = R * r() ** 0.8, px = x + Math.cos(w) * q, pz = z + Math.sin(w) * q; r() < 0.4 ? ziegel(W, r, px, 0, pz) : brocken(W, r, px, 0, pz, 0.05 + r() ** 2 * 0.17) }
        if (rich && r() < 0.6) W.geo('bretter', KISTE, lage(x, 0.08, z, r() * 6, 0.03, 0.04, 2.2, 0.06, 0.16), { uv: 'box', color: 0x6a5a48 })
      }
      for (let i = 0; i < (rich ? 70 : 8); i++) { const s = r() < 0.5 ? -1 : 1, [x, z] = at(s * (S / 2 - r() ** 1.6 * S * 0.45), a0 + r() * len); r() < 0.35 ? ziegel(W, r, x, 0, z) : brocken(W, r, x, 0, z, 0.03 + r() ** 2 * 0.12) }
      // Kabel quer über die Straße, manche abgerissen; Lichterkette mit Wimpeln an einem davon
      const H = S / 2 + GW
      for (let t = a0 + 4 + r() * 4, i = 0; t < a1 - 3; t += 7 + r() * 7, i++) {
        const y = 6.2 + r() * 3.4, y2 = y + (r() - 0.5) * 1.6, dz = (r() - 0.5) * 4, hang = 0.7 + r() * 0.9, ab = r() < 0.22, n = rich ? 10 : 6, P = []
        for (let j = 0; j <= n; j++) { const u = j / n, uu = ab ? u * 0.42 : u, o = -H + 2 * H * uu; const [x, z] = at(ab ? -H + u * 1.3 : o, t + dz * uu); P.push([x, ab ? y - Math.max(0, u - 0.05) * (y - 2.6 - r() * 0.02) : y + (y2 - y) * u - hang * 4 * u * (1 - u), z]) }
        for (let j = 0; j < n; j++) stange(W, 'metall_schwarz', P[j], P[j + 1], 0.017, 0.017, 3)
        if (!ab && rich && i % 3 === 1) for (let j = 1; j < n; j++) if (r() < 0.75) { const p = P[j]; W.at(p[0], p[1], p[2], laengs ? 0 : Math.PI / 2, b => K.tuch(b, 0, 0, 0, 0.45, 0.5 + r() * 0.5, r.pick([0xb9b1a0, 0x6d3b34, 0x4c5c6c, 0x8a7a52, 0x5a6350]), 0.04)) }
      }
      // Feuertonne an der Ecke: Lichtinsel, nachts die wichtigste
      if (r() < 0.62 * k) {
        const [x, z] = at((r() < 0.5 ? -1 : 1) * (S / 2 - 0.55), r() < 0.5 ? a0 + 0.9 : a1 - 0.9)
        fass(W, x, 0, z, 0x4a2f22); cs.box([x, 0.45, z], [0.58, 0.9, 0.58], 0, 'tonne'); K.hindernisse.push({ x, z, yaw: 0, w: 0.58, l: 0.58 })
        if (rich) W.box({ py: 'glut' }, [x, 0.84, z], [0.4, 0.001, 0.4]); K.brand(x, 0.82, z, 0.5, true, 0.16)
        for (let i = 0; i < 4; i++) W.box('bretter', [x + (r() - 0.5) * 0.9, 0.05, z + (r() - 0.5) * 0.9], [0.6, 0.05, 0.09], { rotY: r() * 6, color: 0x5c4c3a })
      }
    },
    /** ferne Rauchsäulen rund um das Viertel */
    horizont(b0) {
      const mx = (b0.x0 + b0.x1) / 2, mz = (b0.z0 + b0.z1) / 2, rx = (b0.x1 - b0.x0) / 2, rz = (b0.z1 - b0.z0) / 2
      for (const [w, d, g] of [[-1.72, 95, 1], [-1.36, 150, 1.25], [-0.5, 120, 1.1], [0.35, 130, 1], [1.45, 110, 1.15], [2.6, 125, 1.2]]) K.rauch.push({ x: mx + Math.cos(w) * (rx + d), y: 0, z: mz + Math.sin(w) * (rz + d), w: 46 * g, h: 118 * g, s: r(), k: 0.95 })
    },
  }
  return K
}
