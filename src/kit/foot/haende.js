// Arme der Ego-Ansicht: zwei Handschuhe mit beweglichen Fingern und zwei Ärmel mit Falten.
// Hand = Skinned Mesh mit 25 Gelenken (hand-daten.js), Haltungen = Beugewinkel je Finger, dazwischen wird weich geblendet.
// Ärmel = Skinned Mesh mit zwei Gliedern (Unterarm, Oberarm). Die Schulter liegt immer hinter der Kamera: der Ellbogen
// folgt der Hand (Zwei-Glieder-Rechnung), ein abgeschnittenes Ende kommt nie ins Bild.
import * as THREE from 'three/webgpu'
import { fmesh } from './mats.js'
import { Parts, fase, haut, ring, roundBox, dreh, knopf, grobGebaut } from './parts.js'
import { wickel, stoffband } from './waffenteile.js'
import { ECKEN, DREIECKE, MASS, GELENKE, DATEN } from './hand-daten.js'

const GRAD = Math.PI / 180
const V = (x = 0, y = 0, z = 0) => new THREE.Vector3(x, y, z)

// ---------- Haltungen ----------
// Finger: [Grundglied, Mittelglied, Endglied, Spreizung] in Grad (Zeige-, Mittel-, Ring-, kleiner Finger)
// Daumen: [Beugen, Anlegen, Drehen, Mittelglied, Endglied]
export const HALTUNGEN = {
  offen: { f: [[14, 16, 10, 4], [12, 18, 10, 0], [16, 20, 12, -3], [20, 22, 14, -8]], d: [0, 0, 0, 8, 6] },
  griff: { f: [[58, 74, 44, 2], [64, 76, 46, 0], [68, 76, 46, 0], [70, 74, 44, 0]], d: [6, 26, 18, 30, 34] },
  pistole: { f: [[34, 46, 24, 2], [66, 78, 42, 0], [70, 78, 42, 0], [72, 76, 42, 0]], d: [2, 22, 8, 22, 18] },
  abzug: { f: [[40, 62, 34, 2], [66, 78, 42, 0], [70, 78, 42, 0], [72, 76, 42, 0]], d: [2, 22, 8, 22, 18] },
  lang: { f: [[8, 12, 8, 2], [66, 78, 42, 0], [70, 78, 42, 0], [72, 76, 42, 0]], d: [2, 22, 8, 22, 18] },
  schaft: { f: [[38, 52, 30, 5], [40, 54, 32, 1], [42, 54, 32, -2], [44, 54, 32, -6]], d: [-6, 4, 0, 10, 14] },
  magazin: { f: [[48, 56, 26, 3], [50, 58, 28, 0], [54, 58, 28, -2], [56, 58, 28, -5]], d: [4, 20, 14, 22, 22] },
  haken: { f: [[52, 66, 30, 2], [52, 66, 30, 0], [60, 80, 40, 0], [66, 80, 40, 0]], d: [2, 20, 10, 20, 20] },
  stuetz: { f: [[52, 58, 30, 0], [54, 60, 32, 0], [56, 60, 32, 0], [58, 60, 32, 0]], d: [0, 14, 4, 12, 8] },
  kugel: { f: [[44, 48, 26, 7], [44, 50, 28, 1], [46, 50, 28, -4], [50, 50, 28, -9]], d: [2, 26, 16, 24, 20] },
  patrone: { f: [[44, 52, 22, 0], [50, 58, 28, 0], [62, 74, 40, 0], [66, 76, 42, 0]], d: [4, 30, 20, 26, 18] },
  lenker: { f: [[8, 40, 26, 2], [64, 76, 46, 0], [68, 76, 46, 0], [70, 74, 44, 0]], d: [6, 26, 18, 30, 34] }, // Motorrad: Faust um den Griff, Zeigefinger am Hebel
}

const Q = new THREE.Quaternion(), E = new THREE.Euler()
const ruhe = GELENKE.map(g => ({ e: g[0], p: V(g[1], g[2], g[3]), q: new THREE.Quaternion(g[4], g[5], g[6], g[7]) }))
// Haltung → Drehung je Gelenk (linke Hand)
const gelenkCache = new Map()
function gelenke(name) {
  if (gelenkCache.has(name)) return gelenkCache.get(name)
  const h = HALTUNGEN[name] || HALTUNGEN.griff, out = ruhe.map(r => r.q.clone())
  const dreh = (i, x, y = 0, z = 0) => out[i].multiply(Q.setFromEuler(E.set(-x * GRAD, y * GRAD, z * GRAD, 'YXZ')))
  h.f.forEach(([a, b, c, s], k) => { const i = 5 + k * 5; dreh(i + 1, a, -s); dreh(i + 2, b); dreh(i + 3, c) })
  const [x, y, z, m, e] = h.d
  dreh(1, x, y, z); dreh(2, m); dreh(3, e)
  gelenkCache.set(name, out); return out
}

// ---------- Handschuh ----------
const FARBE = { ruecken: 0x3c3f3b, leder: 0x272320, finger: 0x33352f, platte: 0x17181a, naht: 0x6b5a3c, band: 0x1f2122, stahl: 0x8d9196, tape: 0xa29b87 }
let handGeo = null
function handGeometrie() {
  if (handGeo) return handGeo
  const roh = Uint8Array.from(atob(DATEN), c => c.charCodeAt(0)), D = new DataView(roh.buffer); let o = 0
  const pos = new Float32Array(ECKEN * 3), uv = new Float32Array(ECKEN * 2), si = new Uint16Array(ECKEN * 4), sw = new Float32Array(ECKEN * 4), idx = new Uint16Array(DREIECKE * 3)
  for (let i = 0; i < pos.length; i++, o += 2) pos[i] = D.getInt16(o, true) / 32767 * MASS
  for (let i = 0; i < uv.length; i++, o += 2) uv[i] = D.getUint16(o, true) / 65535
  for (let i = 0; i < si.length; i++) si[i] = roh[o++]
  for (let i = 0; i < sw.length; i++) sw[i] = roh[o++] / 255
  for (let i = 0; i < idx.length; i++, o += 2) idx[i] = D.getUint16(o, true)
  // Normalen über Nahtstellen hinweg mitteln (gleicher Ort = gleiche Normale)
  const N = new Float32Array(pos.length), a = V(), b = V(), c = V(), summe = new Map(), key = i => pos[i * 3].toFixed(5) + pos[i * 3 + 1].toFixed(5) + pos[i * 3 + 2].toFixed(5)
  for (let i = 0; i < idx.length; i += 3) {
    a.fromArray(pos, idx[i] * 3); b.fromArray(pos, idx[i + 1] * 3).sub(a); c.fromArray(pos, idx[i + 2] * 3).sub(a); b.cross(c)
    for (let k = 0; k < 3; k++) { const q = key(idx[i + k]); if (!summe.has(q)) summe.set(q, V()); summe.get(q).add(b) }
  }
  const col = new Float32Array(pos.length), vw = new Float32Array(ECKEN * 2), f = new THREE.Color(), g = new THREE.Color()
  for (let i = 0; i < ECKEN; i++) {
    a.copy(summe.get(key(i))).normalize(); a.toArray(N, i * 3)
    // Handschuh trägt auf: Handfläche und Finger 1,6 mm, Handgelenk etwas mehr
    const z = pos[i * 3 + 2], dick = 0.0016 + Math.max(0, z + 0.02) * 0.09
    for (let k = 0; k < 3; k++) pos[i * 3 + k] += N[i * 3 + k] * dick
    let bj = 0; for (let k = 1; k < 4; k++) if (sw[i * 4 + k] > sw[i * 4 + bj]) bj = k
    const j = si[i * 4 + bj], spitze = j > 4 ? (j - 5) % 5 >= 3 : j >= 3, innen = a.y < -0.15
    f.setHex(innen || spitze ? FARBE.leder : j > 4 && (j - 5) % 5 >= 1 ? FARBE.finger : FARBE.ruecken)
    // Beugefalten an den Gelenken und Zwischenräume der Finger dunkler
    const zw = Math.abs(a.x) > 0.75 && j > 4 ? 0.72 : 1
    f.multiplyScalar(zw); f.toArray(col, i * 3); vw[i * 2] = 0; vw[i * 2 + 1] = zw < 1 ? 0.8 : 1
  }
  // Teile auf dem Handschuh: Knöchelschutz, Fingerpolster, Bund mit Klettband
  const M = ruhe.map(r => new THREE.Matrix4().compose(r.p, r.q, V(1, 1, 1))); for (let i = 1; i < M.length; i++) M[i].premultiply(M[ruhe[i].e])
  const p = new Parts({ vw: true }), am = []
  const teil = (geo, farbe, bone, m) => { geo.applyMatrix4(m); p.add(geo, 'x', [], [], { color: farbe, bone }); am.push(1) }
  const an = (j, x, y, z, rx = 0, ry = 0, rz = 0) => M[j].clone().multiply(new THREE.Matrix4().compose(V(x, y, z), new THREE.Quaternion().setFromEuler(new THREE.Euler(rx, ry, rz)), V(1, 1, 1)))
  const kuppe = (w, l, h) => haut([[-0.5, 0.35, 0], [-0.42, 0.8, 0.5], [-0.15, 1, 0.95], [0.2, 0.98, 1], [0.44, 0.78, 0.55], [0.5, 0.4, 0]].map(([z, b, t]) => ring(V(0, t * h * 0.5, z * l), V(1, 0, 0), V(0, 1, 0), w * b, Math.max(0.001, t * h), 3.2, 14)), { wear: 0.35 })
  const kn = [6, 11, 16, 21]
  kn.forEach((j, i) => { const m = ruhe[j].e, k = i === 3 ? 0.86 : 1; teil(kuppe(0.0185 * k, 0.029, 0.0085), FARBE.platte, m, an(j, 0, 0.0095, 0.006, 0.06)) })
  for (const j of [6, 11, 16, 21]) { const k = j === 21 ? 0.82 : 1; teil(kuppe(0.0135 * k, 0.021 * k, 0.0045), FARBE.platte, j, an(j, 0, 0.0088 * k, -0.023 * k, 0.03)); teil(kuppe(0.0118 * k, 0.0125 * k, 0.0038), FARBE.platte, j + 1, an(j + 1, 0, 0.0078 * k, -0.0125 * k)) }
  teil(kuppe(0.015, 0.02, 0.005), FARBE.platte, 2, an(2, 0, 0.0095, -0.014))
  // Getragen: Zeigefinger und Ringfinger mit Klebeband umwickelt
  for (const [j, z, r] of [[6, -0.02, 0.0108], [17, -0.01, 0.0098]]) teil(haut([[-0.0062, 0.93], [-0.0058, 1.02], [-0.001, 1.06], [0.0005, 1.01], [0.0058, 1.05], [0.0062, 0.93]].map(([t, k]) => ring(V(0, 0, t), V(1, 0, 0.1), V(0, 1, 0), r * 2 * k, r * 2 * k, 2.1, 16)), { zu: false, wear: 0.25 }), FARBE.tape, j, an(j, 0, 0, z))
  // Bund: Stulpe, die in den Ärmel läuft, mit Klettriemen
  const b0 = V(0, -0.005, 0), R = V(1, 0, 0), H = V(0, 1, 0)
  const bund = [[-0.012, 0.064, 0.047], [-0.004, 0.069, 0.052], [0.004, 0.066, 0.05], [0.016, 0.067, 0.051], [0.03, 0.07, 0.054], [0.052, 0.071, 0.056]].map(([z, w, h]) => ring(V(b0.x + 0.001, b0.y, z), R, H, w, h, 2.3, 26))
  teil(haut(bund), FARBE.ruecken, 0, new THREE.Matrix4())
  teil(haut([[0.004, 0.071, 0.055], [0.0055, 0.0735, 0.0575], [0.021, 0.0735, 0.0575], [0.0225, 0.071, 0.055]].map(([z, w, h]) => ring(V(0.001, -0.005, z), R, H, w, h, 2.3, 26)), { wear: 0.2 }), FARBE.band, 0, new THREE.Matrix4())
  const extra = p.merged().base[0][0], ne = extra.attributes.position.count, n = ECKEN + ne
  const G = new THREE.BufferGeometry(), zus = (A, B, k, T = Float32Array) => { const x = new T(n * k); x.set(A); x.set(B, ECKEN * k); return x }
  G.setAttribute('position', new THREE.BufferAttribute(zus(pos, extra.attributes.position.array, 3), 3))
  G.setAttribute('normal', new THREE.BufferAttribute(zus(N, extra.attributes.normal.array, 3), 3))
  G.setAttribute('uv', new THREE.BufferAttribute(zus(uv, extra.attributes.uv.array, 2), 2))
  G.setAttribute('color', new THREE.BufferAttribute(zus(col, extra.attributes.color.array, 3), 3))
  G.setAttribute('vw', new THREE.BufferAttribute(zus(vw, extra.attributes.vw.array, 2), 2))
  G.setAttribute('skinIndex', new THREE.Uint16BufferAttribute(zus(si, extra.attributes.skinIndex.array, 4, Uint16Array), 4))
  G.setAttribute('skinWeight', new THREE.BufferAttribute(zus(sw, extra.attributes.skinWeight.array, 4), 4))
  const I = new Uint32Array(idx.length + ne); I.set(idx); for (let i = 0; i < ne; i++) I[idx.length + i] = ECKEN + i
  G.setIndex(new THREE.BufferAttribute(I, 1)); extra.dispose()
  handGeo = { links: G, rechts: spiegeln(G) }; return handGeo
}
function spiegeln(G) {
  const g = G.clone()
  for (const k of ['position', 'normal']) { const a = g.attributes[k].array; for (let i = 0; i < a.length; i += 3) a[i] *= -1 }
  const I = g.index.array; for (let i = 0; i < I.length; i += 3) { const t = I[i + 1]; I[i + 1] = I[i + 2]; I[i + 2] = t }
  return g
}

// Handschuh in einer Haltung eingefroren, ohne Gelenke (z. B. Motorrad-Fahrer): linke Hand im Handgelenk-System, x spiegeln = rechts.
// farbe({ haut, gelenk, oben, teil }) → Hex je Ecke: haut = Handschuh selbst (oben = −1 Handfläche … 1 Handrücken), sonst
// aufgesetztes Teil (teil = Name aus FARBE). Die Verdeckung steckt schon in den Eckenfarben.
export function handStarr(haltung, farbe) {
  const G = handGeometrie().links, A = G.attributes, n = A.position.count, eins = V(1, 1, 1)
  const kette = qs => { const M = ruhe.map((r, i) => new THREE.Matrix4().compose(r.p, qs[i], eins)); for (let i = 1; i < M.length; i++) M[i].premultiply(M[ruhe[i].e]); return M }
  const R = kette(ruhe.map(r => r.q)), B = kette(gelenke(haltung)).map((m, i) => m.multiply(R[i].invert()))
  const namen = Object.keys(FARBE), töne = namen.map(k => new THREE.Color(FARBE[k])), f = new THREE.Color(), p = V(), q = V(), s = V(), t = V()
  const pos = new Float32Array(n * 3), nor = new Float32Array(n * 3), col = new Float32Array(n * 3)
  for (let i = 0; i < n; i++) {
    p.fromBufferAttribute(A.position, i); q.fromBufferAttribute(A.normal, i); s.set(0, 0, 0); t.set(0, 0, 0)
    let summe = 0, best = 0, gelenk = 0
    for (let k = 0; k < 4; k++) {
      const w = A.skinWeight.array[i * 4 + k], j = A.skinIndex.array[i * 4 + k]; if (!w) continue
      summe += w; if (w > best) { best = w; gelenk = j }
      s.addScaledVector(eins.copy(p).applyMatrix4(B[j]), w); t.addScaledVector(eins.copy(q).transformDirection(B[j]), w)
    }
    s.divideScalar(summe || 1).toArray(pos, i * 3); t.normalize().toArray(nor, i * 3)
    let teil = null
    if (i >= ECKEN) { f.fromBufferAttribute(A.color, i); let d = 9; töne.forEach((c, k) => { const e = Math.abs(c.r - f.r) + Math.abs(c.g - f.g) + Math.abs(c.b - f.b); if (e < d) { d = e; teil = namen[k] } }) }
    f.setHex(farbe({ haut: i < ECKEN, gelenk, oben: q.y, teil })).multiplyScalar(0.45 + 0.55 * A.vw.array[i * 2 + 1]).toArray(col, i * 3)
  }
  const g = new THREE.BufferGeometry()
  g.setAttribute('position', new THREE.BufferAttribute(pos, 3)); g.setAttribute('normal', new THREE.BufferAttribute(nor, 3)); g.setAttribute('color', new THREE.BufferAttribute(col, 3))
  g.setIndex(new THREE.BufferAttribute(G.index.array.slice(), 1)); return g
}

// Grobe Hand für Retro und Low-Poly: je Fingerglied ein Klotz, Handfläche ein Kasten – hängt an denselben Gelenken, alle Haltungen gelten
let handGrob = null
function handGeometrieGrob() {
  if (handGrob) return handGrob
  const g = grobGebaut(true, () => {
    const p = new Parts({ vw: true }), M = ruhe.map(r => new THREE.Matrix4().compose(r.p, r.q, V(1, 1, 1))); for (let i = 1; i < M.length; i++) M[i].premultiply(M[ruhe[i].e])
    const teil = (geo, farbe, bone, m) => { geo.applyMatrix4(m); p.add(geo, 'x', [], [], { color: farbe, bone }) }
    const glied = (j, w, h, w2, h2, farbe) => { // Klotz vom Gelenk j bis zum nächsten, etwas überlappend
      const l = ruhe[j + 1].p, len = l.length(), m = M[j].clone().multiply(new THREE.Matrix4().makeRotationFromQuaternion(new THREE.Quaternion().setFromUnitVectors(V(0, 0, -1), l.clone().normalize())))
      const geo = new THREE.CylinderGeometry(0.72, 0.72, 1, 4, 1).rotateY(Math.PI / 4).rotateX(Math.PI / 2), a = geo.attributes.position
      for (let i = 0; i < a.count; i++) { const v = a.getZ(i) < 0; a.setXYZ(i, a.getX(i) * (v ? w2 : w), a.getY(i) * (v ? h2 : h), v ? -len - 0.003 : 0.004) }
      teil(geo, farbe, j, m)
    }
    for (let k = 0; k < 4; k++) { const i = 5 + k * 5, d = k === 3 ? 0.86 : 1; glied(i + 1, 0.021 * d, 0.021 * d, 0.0195 * d, 0.019 * d, FARBE.finger); glied(i + 2, 0.0195 * d, 0.019 * d, 0.018 * d, 0.017 * d, k === 0 ? FARBE.tape : FARBE.finger); glied(i + 3, 0.018 * d, 0.017 * d, 0.014 * d, 0.012 * d, FARBE.leder); teil(new THREE.BoxGeometry(0.019 * d, 0.007, 0.024), FARBE.platte, 5 + k * 5, M[i + 1].clone().multiply(new THREE.Matrix4().makeTranslation(0, 0.0125, 0.006))) }
    glied(1, 0.03, 0.028, 0.024, 0.024, FARBE.ruecken); glied(2, 0.024, 0.023, 0.021, 0.02, FARBE.finger); glied(3, 0.021, 0.02, 0.015, 0.013, FARBE.leder)
    const kn = V().setFromMatrixPosition(M[6]).add(V().setFromMatrixPosition(M[21])).multiplyScalar(0.5)
    teil(haut([[0.012, 0.056, 0.042, 0], [-0.03, 0.074, 0.036, 0.35], [kn.z + 0.004, 0.084, 0.027, 1]].map(([z, w, h, t]) => ring(V(kn.x * t, kn.y * t - 0.003, z), V(1, 0, 0), V(0, 1, 0), w, h, 4, 8))), FARBE.ruecken, 0, new THREE.Matrix4())
    teil(haut([[-0.008, 0.068, 0.052], [0.05, 0.072, 0.058]].map(([z, w, h]) => ring(V(0, -0.005, z), V(1, 0, 0), V(0, 1, 0), w, h, 2.4, 8))), FARBE.band, 0, new THREE.Matrix4())
    return p.merged().base[0][0]
  })
  const n = g.attributes.position.count; g.setIndex(new THREE.BufferAttribute(Uint32Array.from({ length: n }, (_, i) => i), 1))
  handGrob = { links: g, rechts: spiegeln(g) }; return handGrob
}

// ---------- Ärmel ----------
const L1 = 0.29, L2 = 0.34 // Unterarm, Oberarm (Meter)
const aermelDick = z => z < 0.02 ? 0.0405 : 0.0405 + Math.min(1, (z - 0.02) / 0.14) * 0.0135 + Math.max(0, z - 0.2) * 0.03
const aermelGeos = []
function aermelGeometrie(grob = false) {
  if (aermelGeos[+grob]) return aermelGeos[+grob]
  // Achse entlang +z: 0 = Handgelenk, L1 = Ellbogen, L1 + L2 = Schulter
  const NZ = grob ? 9 : 84, NU = grob ? 7 : 36, pos = [], uv = [], idx = [], vw = [], si = [], sw = [], Z = L1 + L2
  let s = 77; const rnd = () => (s = (s * 16807) % 2147483647) / 2147483647
  // Falten: schräge Wülste, am Bund gestaucht, in der Armbeuge dicht, dazwischen lang und flach
  const F = []
  for (let i = 0; i < 46; i++) { const u = i / 46, z = i < 9 ? 0.012 + i * 0.0095 : i < 26 ? 0.1 + rnd() * 0.12 : L1 - 0.075 + rnd() * 0.17; F.push({ z, br: i < 9 ? 0.0042 : 0.005 + rnd() * 0.006, h: (i < 9 ? 0.0032 : i < 26 ? 0.0026 : 0.0042) * (0.6 + rnd() * 0.7), w: rnd() * 6.28, weite: 0.9 + rnd() * 1.6, neig: (rnd() - 0.5) * (i < 9 ? 0.012 : 0.05), u }) }
  for (let k = 0; k <= NZ; k++) {
    const t = k / NZ, z = t * t * 0.35 * Z + t * 0.65 * Z
    const r0 = aermelDick(z)
    for (let u = 0; u <= NU; u++) {
      const a = u / NU * Math.PI * 2; let h = 0
      for (const f of F) {
        let da = Math.abs(a - f.w); da = Math.min(da, Math.PI * 2 - da); if (da > f.weite) continue
        const d = (z - f.z - Math.sin(a - f.w) * f.neig * 2) / f.br; if (Math.abs(d) > 2.6) continue
        h += f.h * Math.exp(-d * d) * (1 - (da / f.weite) ** 2)
      }
      // Bund: umgenähter Rand mit Rille
      const rand = z < 0.004 ? -0.004 * (1 - z / 0.004) : z > 0.021 && z < 0.027 ? -0.0022 : 0
      const r = r0 + Math.min(0.009, h) + rand + Math.sin(a * 2 + z * 22) * 0.0012
      pos.push(Math.cos(a) * r * 1.06, Math.sin(a) * r * 0.94, z); uv.push(u / NU * 0.3, z)
      vw.push(0, grob ? 0.72 + (k % 2) * 0.28 : Math.min(1, 0.55 + h * 150 + (rand < 0 ? -0.25 : 0)))
      const e = Math.min(1, Math.max(0, (z - (L1 - 0.055)) / 0.11)), w = e * e * (3 - 2 * e)
      si.push(0, 1, 0, 0); sw.push(1 - w, w, 0, 0)
      if (k < NZ && u < NU) { const i = k * (NU + 1) + u, j = i + NU + 1; idx.push(i, i + 1, j, i + 1, j + 1, j) }
    }
  }
  let g = new THREE.BufferGeometry()
  g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); g.setAttribute('vw', new THREE.Float32BufferAttribute(vw, 2))
  g.setAttribute('skinIndex', new THREE.Uint16BufferAttribute(si, 4)); g.setAttribute('skinWeight', new THREE.Float32BufferAttribute(sw, 4)); g.setIndex(idx); g.computeVertexNormals()
  if (grob) { g = g.toNonIndexed(); g.computeVertexNormals(); return (aermelGeos[1] = g) } // harte Flächen
  const n = g.attributes.normal, v = V(); for (let k = 0; k <= NZ; k++) { const i = k * (NU + 1), j = i + NU; v.fromBufferAttribute(n, i).add(V().fromBufferAttribute(n, j)).normalize(); n.setXYZ(i, v.x, v.y, v.z); n.setXYZ(j, v.x, v.y, v.z) }
  return (aermelGeos[0] = g)
}

// Was der Kämpfer am Unterarm trägt (Achse wie der Ärmel: 0 = Handgelenk): links Uhr, Klebeband über einem Riss, Armbinde aus
// Stoff und ein aufgenähter Flicken mit dem Zeichen; rechts Klebeband und ein olivgrüner Wickel. Je Material ein Mesh.
function anbauten(links) {
  const p = new Parts({ vw: true }), w = z => (aermelDick(z) + 0.0062) * 2.12, h = z => (aermelDick(z) + 0.0062) * 1.88
  if (links) {
    wickel(p, 'klebeband', 0.083, 0.112, 0, w(0.1), h(0.1), { lagen: 3, e: 2, auf: 0.0012, schief: 0.16 })
    stoffband(p, 0.158, 0, w(0.165), h(0.165), { l: 0.042, seite: -1, e: 2, enden: 0.9 })
    // Flicken: gewölbtes Stoffstück oben auf dem Arm, mit sichtbaren Stichen
    const r = aermelDick(0.215) + 0.0075, stueck = (br, z0, z1, auf, innen) => { const g = new THREE.CylinderGeometry(1, 1, z1 - z0, 10, 3, true, -br / 2, br).rotateX(Math.PI / 2), a = g.attributes.position; for (let i = 0; i < a.count; i++) { const x = a.getX(i), y = a.getY(i); a.setXYZ(i, x * (r + auf) * 1.06, -y * (r + auf) * 0.94, a.getZ(i) + (z0 + z1) / 2) } if (!innen) g.index.array.reverse(); g.computeVertexNormals(); return g }
    p.add(stueck(1.15, 0.194, 0.25, 0), 'stoffoliv'); p.add(stueck(1.15, 0.194, 0.25, -0.0006, true), 'stoffoliv'); p.add(stueck(0.62, 0.206, 0.239, 0.0006), 'zeichen')
  } else {
    wickel(p, 'klebeband', 0.05, 0.078, 0, w(0.064), h(0.064), { lagen: 3, e: 2, auf: 0.0012, schief: 0.16 })
    stoffband(p, 0.13, 0, w(0.135), h(0.135), { l: 0.034, seite: 1, key: 'stoffoliv', e: 2, enden: 0.8 })
  }
  if (links) for (const g of uhr().list) p.list.push({ ...g, g: g.g.applyMatrix4(new THREE.Matrix4().makeRotationZ(-0.25).setPosition(0, 0, 0.052)) })
  return p
}
// Armbanduhr (linker Arm, außen auf dem Ärmelbund)
function uhr() {
  const p = new Parts({ vw: true })
  const R = V(1, 0, 0), H = V(0, 1, 0)
  p.add(haut([[-0.011, 0.093, 0.084], [-0.01, 0.0955, 0.0865], [0.01, 0.0955, 0.0865], [0.011, 0.093, 0.084]].map(([z, w, h]) => ring(V(0, 0, z), R, H, w, h, 2, 30)), { zu: false }), 'gummi')
  p.add(knopf([[-0.0045, 0.0165], [-0.0055, 0.0185], [0.004, 0.0195], [0.0065, 0.0185], [0.0075, 0.0165], [0.0065, 0.015]], 24), 'schwarz', [0, 0.0465, 0], [Math.PI / 2, 0, 0])
  p.add(new THREE.CylinderGeometry(0.0152, 0.0152, 0.001, 24), 'lens', [0, 0.0532, 0])
  for (const [a, l] of [[0.6, 0.0095], [-1.1, 0.012]]) p.box(0.0014, 0.0006, l, 'sight', [Math.sin(a) * l / 2, 0.054, -Math.cos(a) * l / 2], [0, -a, 0])
  for (const s of [-1, 1]) p.add(new THREE.CylinderGeometry(0.0018, 0.0018, 0.004, 8), 'blank', [0.0205, 0.0465, s * 0.007], [0, 0, Math.PI / 2])
  return p
}

// ---------- Arm = Ärmel + Hand ----------
const w0 = V(), e0 = V(), s0 = V(), d0 = V(), pol = V(), x0 = V(), y0 = V(), z0 = V(), m0 = new THREE.Matrix4(), q0 = new THREE.Quaternion(), q1 = new THREE.Quaternion()
export function createArm(links, style) {
  const root = new THREE.Group(); root.name = links ? 'arm-links' : 'arm-rechts'
  const bones = ruhe.map(r => { const b = new THREE.Bone(); b.position.copy(r.p); b.quaternion.copy(r.q); if (!links) { b.position.x *= -1; b.quaternion.y *= -1; b.quaternion.z *= -1 } return b })
  ruhe.forEach((r, i) => { if (r.e >= 0) bones[r.e].add(bones[i]) })
  const skin = (g, key, bs) => { const m = fmesh(g, key, style), k = new THREE.SkinnedMesh(g, m.material); k.userData.footMat = key; k.add(bs[0]); k.updateMatrixWorld(true); k.bind(new THREE.Skeleton(bs)); k.frustumCulled = false; k.castShadow = k.receiveShadow = false; return k }
  const seite = links ? 'links' : 'rechts', hand = skin(handGeometrie()[seite], 'hand#vm', bones), handRoot = new THREE.Group(); handRoot.add(hand); root.add(handRoot)
  const b0 = new THREE.Bone(), b1 = new THREE.Bone(); b1.position.z = L1; b0.add(b1)
  const aermel = skin(aermelGeometrie(), 'aermel#vm', [b0, b1]); root.add(aermel)
  // Bauart: fein oder grob (Retro, Low-Poly). Beide teilen Gelenke und Materialien, getauscht wird nur die Geometrie.
  const teile = [null, null]; let art = null
  function bauart(grob, stil) {
    if (art === grob) return
    art = grob; hand.geometry = (grob ? handGeometrieGrob() : handGeometrie())[seite]; aermel.geometry = aermelGeometrie(grob)
    if (!teile[+grob]) {
      const u = teile[+grob] = new THREE.Group(); u.name = 'anbauten'
      for (const [g, key] of grobGebaut(grob, () => anbauten(links).merged()).base) { const m = fmesh(g, key + '#vm', stil); m.frustumCulled = false; m.castShadow = m.receiveShadow = false; u.add(m) }
      b0.add(u)
    }
    teile.forEach((u, i) => { if (u) u.visible = i === +grob })
  }
  bauart(style === 'retro' || style === 'lowpoly', style)
  const ist = bones.map(b => b.quaternion.clone()); let ziel = null, name = ''
  // Haltung (weich): je Bild Richtung Ziel drehen. zug 0…1 blendet am Zeigefinger zur Haltung 'abzug'
  function haltung(neu, dt, zug = 0) {
    if (neu !== name) { name = neu; ziel = gelenke(neu) }
    const k = dt > 0.2 ? 1 : 1 - Math.exp(-dt * 16), A = zug > 0 ? gelenke('abzug') : null
    for (let i = 1; i < bones.length; i++) {
      q0.copy(ziel[i]); if (A && i > 5 && i < 10) q0.slerp(A[i], zug)
      if (!links) { q0.y *= -1; q0.z *= -1 }
      ist[i].slerp(q0, A && i > 5 && i < 10 ? 1 : k); bones[i].quaternion.copy(ist[i])
    }
  }
  // Handgelenk (Ort + Drehung im System der Kamera) → Ärmel. schulter = Ort hinter der Kamera
  function stelle(ort, dreh, schulter) {
    handRoot.position.copy(ort); handRoot.quaternion.copy(dreh)
    // Unterarm setzt 2 cm hinter dem Handgelenk an, in der Stulpe
    w0.set(0, -0.004, 0.018).applyQuaternion(dreh).add(ort); s0.copy(schulter); d0.subVectors(s0, w0)
    let l = d0.length(); const max = (L1 + L2) * 0.985
    if (l > max) { s0.copy(w0).addScaledVector(d0, max / l); d0.subVectors(s0, w0); l = max }
    if (l < 0.1) l = 0.1
    const a = (L1 * L1 - L2 * L2 + l * l) / (2 * l), h = Math.sqrt(Math.max(0, L1 * L1 - a * a))
    d0.divideScalar(l); pol.set(links ? -0.75 : 0.75, -1, 0.15); pol.addScaledVector(d0, -pol.dot(d0)).normalize()
    e0.copy(w0).addScaledVector(d0, a).addScaledVector(pol, h)
    // Unterarm-Achse +z → Ellbogen, oben = Handrücken (der Ärmel dreht mit der Hand)
    z0.subVectors(e0, w0).normalize(); y0.set(0, 1, 0).applyQuaternion(dreh); x0.crossVectors(y0, z0).normalize(); y0.crossVectors(z0, x0)
    q0.setFromRotationMatrix(m0.makeBasis(x0, y0, z0)); aermel.position.copy(w0); aermel.quaternion.copy(q0)
    z0.subVectors(s0, e0).normalize(); z0.applyQuaternion(q1.copy(q0).invert()); b1.quaternion.setFromUnitVectors(d0.set(0, 0, 1), z0)
  }
  function entsorgen() { hand.skeleton.dispose(); aermel.skeleton.dispose(); for (const u of teile) for (const m of u?.children || []) m.geometry.dispose() }
  return { root, hand: handRoot, mesh: hand, aermel, bauart, haltung, stelle, entsorgen, bones }
}

// Lage einer Hand, die einen Stab greift: m = Mitte des Griffs, finger = Richtung der gestreckten Finger, flaeche = wohin die
// Handfläche zeigt, abstand = [entlang der Finger, Tiefe] vom Handgelenk zur Stabmitte. Ergebnis { ort, dreh } im selben System.
export function greife(links, m, finger, flaeche, abstand = [0.083, 0.03], quer = 0) {
  const z = V(...finger).normalize().negate(), y = V(...flaeche).normalize().negate()
  y.addScaledVector(z, -y.dot(z)).normalize(); const x = V().crossVectors(y, z)
  const dreh = new THREE.Quaternion().setFromRotationMatrix(new THREE.Matrix4().makeBasis(x, y, z))
  const ort = V(links ? quer : -quer, -abstand[1], -abstand[0]).applyQuaternion(dreh).negate().add(V(...m))
  return { ort, dreh }
}
