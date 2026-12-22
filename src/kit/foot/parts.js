// Baukasten für prozedurale Modelle: Teile sammeln, je (Gruppe, Material) zu EINEM Mesh verschmelzen (wenige Draw-Calls).
import * as THREE from 'three/webgpu'
import { mergeGeometries, toCreasedNormals } from 'three/addons/utils/BufferGeometryUtils.js'
import { boxGeo } from './mats.js'
import { teileFein, verdeckung } from './verdeckung.js'

// Grobe Bauweise (Stil Retro): dieselben Bauteile mit wenigen Ecken – Quader ohne Fasen, Sechseck-Rohre, harte Kanten.
let grob = false
export function grobGebaut(an, f) { const alt = grob; grob = an; try { return f() } finally { grob = alt } }
export const istGrob = () => grob
// gleichmäßig ausdünnen: höchstens n Einträge, erster und letzter bleiben
const duenner = (l, n) => l.length <= n ? l : Array.from({ length: n }, (_, i) => l[Math.round(i * (l.length - 1) / (n - 1))])
const E = new THREE.Euler(), Q = new THREE.Quaternion(), M = new THREE.Matrix4(), S = new THREE.Vector3(1, 1, 1), P = new THREE.Vector3()

// Abgerundeter Block: Profil (w × h) mit Radius r, entlang Z der Länge len, Mitte im Ursprung
export function roundBox(w, h, len, r = Math.min(w, h) * 0.25, seg = 3) {
  if (grob) return new THREE.BoxGeometry(w, h, len)
  const s = new THREE.Shape(), x = w / 2 - r, y = h / 2 - r
  s.moveTo(-x, -h / 2); s.lineTo(x, -h / 2); s.absarc(x, -y, r, -Math.PI / 2, 0); s.lineTo(w / 2, y); s.absarc(x, y, r, 0, Math.PI / 2)
  s.lineTo(-x, h / 2); s.absarc(-x, y, r, Math.PI / 2, Math.PI); s.lineTo(-w / 2, -y); s.absarc(-x, -y, r, Math.PI, Math.PI * 1.5)
  const b = Math.min(0.004, r * 0.5)
  const g = new THREE.ExtrudeGeometry(s, { depth: len - b * 2, bevelEnabled: true, bevelSize: b, bevelThickness: b, bevelSegments: 1, curveSegments: seg })
  g.translate(0, 0, -(len - b * 2) / 2); return g
}

// Seitenprofil [[z, y], …] (vorne = −z), Dicke t entlang X
export function profile(pts, t, bevel = 0.004) {
  const s = new THREE.Shape(pts.map(([z, y]) => new THREE.Vector2(-z, y)))
  const g = new THREE.ExtrudeGeometry(s, { depth: Math.max(0.001, t - bevel * 2), bevelEnabled: bevel > 0, bevelSize: bevel, bevelThickness: bevel, bevelSegments: 1, curveSegments: 6 })
  g.rotateY(Math.PI / 2); g.translate(-(t - bevel * 2) / 2, 0, 0)
  return g
}
// Zylinder entlang Z (UV in Metern)
export function cylZ(r1, r2, len, seg = 12, open = false) {
  if (grob) seg = 6
  const g = new THREE.CylinderGeometry(r1, r2, len, seg, 1, open); g.rotateX(-Math.PI / 2)
  const uv = g.attributes.uv; for (let i = 0; i < uv.count; i++) uv.setXY(i, uv.getX(i) * Math.PI * 2 * Math.max(r1, r2), uv.getY(i) * len)
  return g
}
export function cylY(r1, r2, len, seg = 12) { if (grob) seg = 6; const g = new THREE.CylinderGeometry(r1, r2, len, seg); return g }

// ---------- Bausteine mit Kanten-Abnutzung (Ego-Waffen) ----------
// Attribut 'wear' = 1 auf Fasen und Rundungen: dort schimmert im Material das blanke Metall durch (mats.js, Schlüssel '…#vm').
export function kanten(g, achse) {
  g = g.index ? g.toNonIndexed() : g
  const n = g.attributes.normal, w = new Float32Array(n.count), get = achse === 'x' ? 'getX' : achse === 'y' ? 'getY' : 'getZ'
  for (let i = 0; i < w.length; i++) { const a = Math.abs(n[get](i)); w[i] = a > 0.15 && a < 0.97 ? 1 : 0 }
  g.setAttribute('wear', new THREE.BufferAttribute(w, 1)); return g
}
const KNICK = 0.62 // rad: darunter weich schattiert, darüber bleibt die Kante hart
const weich = g => { g.clearGroups(); if (grob) { g = g.index ? g.toNonIndexed() : g; g.computeVertexNormals(); return g } return toCreasedNormals(g, KNICK) }
// Quader mit Fase c an allen Kanten
export function fase(w, h, d, c = 0.0015) {
  if (grob) return new THREE.BoxGeometry(w, h, d)
  c = Math.min(c, w * 0.45, h * 0.45, d * 0.45)
  const x = w / 2, y = h / 2, z = d / 2, pos = [], wear = [], uv = []
  const V = (sx, sy, sz, ax) => [sx * (ax === 0 ? x : x - c), sy * (ax === 1 ? y : y - c), sz * (ax === 2 ? z : z - c)]
  const a = new THREE.Vector3(), b = new THREE.Vector3(), e = new THREE.Vector3()
  const tri = (p, q, r, k) => {
    a.fromArray(q).sub(e.fromArray(p)); b.fromArray(r).sub(e); a.cross(b)
    if (a.dot(e.set(p[0] + q[0] + r[0], p[1] + q[1] + r[1], p[2] + q[2] + r[2])) < 0) [q, r] = [r, q]
    const m = Math.abs(a.x) > Math.abs(a.y) && Math.abs(a.x) > Math.abs(a.z) ? 0 : Math.abs(a.y) > Math.abs(a.z) ? 1 : 2
    for (const v of [p, q, r]) { pos.push(...v); wear.push(k); uv.push(m === 0 ? v[2] : v[0], m === 1 ? v[2] : v[1]) }
  }
  const quad = (p, q, r, s, k) => { tri(p, q, r, k); tri(p, r, s, k) }
  for (const s of [-1, 1]) {
    quad(V(s, -1, -1, 0), V(s, 1, -1, 0), V(s, 1, 1, 0), V(s, -1, 1, 0), 0)
    quad(V(-1, s, -1, 1), V(1, s, -1, 1), V(1, s, 1, 1), V(-1, s, 1, 1), 0)
    quad(V(-1, -1, s, 2), V(1, -1, s, 2), V(1, 1, s, 2), V(-1, 1, s, 2), 0)
    for (const t of [-1, 1]) {
      quad(V(s, t, -1, 0), V(s, t, 1, 0), V(s, t, 1, 1), V(s, t, -1, 1), 1)
      quad(V(s, -1, t, 0), V(s, 1, t, 0), V(s, 1, t, 2), V(s, -1, t, 2), 1)
      quad(V(-1, s, t, 1), V(1, s, t, 1), V(1, s, t, 2), V(-1, s, t, 2), 1)
      for (const u of [-1, 1]) tri(V(s, t, u, 0), V(s, t, u, 1), V(s, t, u, 2), 1)
    }
  }
  const g = new THREE.BufferGeometry()
  g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); g.setAttribute('wear', new THREE.Float32BufferAttribute(wear, 1))
  g.computeVertexNormals(); return g
}
// Seitenansicht [[z, y], …] mit Dicke t entlang X, Löcher = weitere Umrisse, Fase b
export function platte(pts, t, { b = 0.0016, loecher = [], seg = 1 } = {}) {
  if (grob) { b = 0; if (loecher.length > 1) loecher = [] } // Lochreihen wären im Retro-Bild nur Pixelmatsch, ein großes Loch bleibt
  const P = l => l.map(([z, y]) => new THREE.Vector2(-z, y)), s = new THREE.Shape(P(pts))
  for (const l of loecher) s.holes.push(new THREE.Path(P(l)))
  const g = new THREE.ExtrudeGeometry(s, { depth: Math.max(1e-4, t - b * 2), bevelEnabled: b > 0, bevelSize: b, bevelOffset: -b, bevelThickness: b, bevelSegments: seg, curveSegments: 6 })
  g.rotateY(Math.PI / 2); g.translate(-(t - b * 2) / 2, 0, 0)
  return weich(kanten(g, 'x'))
}
// Querschnitt [[x, y], …], Länge l entlang Z, Mitte im Ursprung
export function strang(pts, l, { b = 0.0012, loecher = [] } = {}) {
  if (grob) { b = 0; if (loecher.length > 1) loecher = [] } // Lochreihen wären im Retro-Bild nur Pixelmatsch, ein großes Loch bleibt
  const P = q => q.map(([x, y]) => new THREE.Vector2(x, y)), s = new THREE.Shape(P(pts))
  for (const q of loecher) s.holes.push(new THREE.Path(P(q)))
  const g = new THREE.ExtrudeGeometry(s, { depth: Math.max(1e-4, l - b * 2), bevelEnabled: b > 0, bevelSize: b, bevelOffset: -b, bevelThickness: b, bevelSegments: 1, curveSegments: 6 })
  g.translate(0, 0, -(l - b * 2) / 2)
  return weich(kanten(g, 'z'))
}
// Weicher Ring (Superellipse): e = 2 Ellipse, größer = kantiger. Liegt in der Ebene aus rechts/hoch um die Mitte m.
export function ring(m, rechts, hoch, w, h, e = 2.6, n = 20) {
  const out = []
  for (let i = 0; i < n; i++) {
    const a = (i + 0.5) / n * Math.PI * 2, c = Math.cos(a), s = Math.sin(a)
    out.push(new THREE.Vector3().copy(m).addScaledVector(rechts, Math.sign(c) * Math.abs(c) ** (2 / e) * w / 2).addScaledVector(hoch, Math.sign(s) * Math.abs(s) ** (2 / e) * h / 2))
  }
  return out
}
// Haut über eine Folge von Ringen (gleiche Punktzahl), Enden geschlossen
export function haut(ringe, { zu = true, wear = 0 } = {}) {
  if (grob) ringe = duenner(ringe, 5).map(r => r.length <= 8 ? r : Array.from({ length: 8 }, (_, i) => r[Math.floor((i + 0.5) * r.length / 8)]))
  const n = ringe[0].length, pos = [], uv = []
  const T = (a, b, c, ua, ub, uc) => { for (const v of [a, b, c]) pos.push(v.x, v.y, v.z); uv.push(...ua, ...ub, ...uc) }
  let l = 0
  for (let k = 0; k + 1 < ringe.length; k++) {
    const A = ringe[k], B = ringe[k + 1], dl = A[0].distanceTo(B[0]); let u = 0
    for (let i = 0; i < n; i++) {
      const j = (i + 1) % n, du = A[i].distanceTo(A[j])
      T(A[i], A[j], B[j], [u, l], [u + du, l], [u + du, l + dl]); T(A[i], B[j], B[i], [u, l], [u + du, l + dl], [u, l + dl]); u += du
    }
    l += dl
  }
  if (zu) for (const [r, um] of [[ringe[0], 1], [ringe[ringe.length - 1], 0]]) {
    const m = r.reduce((a, b) => a.add(b), new THREE.Vector3()).divideScalar(n), z = [0, 0]
    for (let i = 0; i < n; i++) { const j = (i + 1) % n; if (um) T(m, r[j], r[i], z, z, z); else T(m, r[i], r[j], z, z, z) }
  }
  // Umlaufsinn nach außen: Vorzeichen des Volumens
  let v = 0
  for (let i = 0; i < pos.length; i += 9) v += pos[i] * (pos[i + 4] * pos[i + 8] - pos[i + 5] * pos[i + 7]) - pos[i + 1] * (pos[i + 3] * pos[i + 8] - pos[i + 5] * pos[i + 6]) + pos[i + 2] * (pos[i + 3] * pos[i + 7] - pos[i + 4] * pos[i + 6])
  if (v < 0) for (let i = 0; i < pos.length; i += 9) for (let k = 0; k < 3; k++) [pos[i + 3 + k], pos[i + 6 + k]] = [pos[i + 6 + k], pos[i + 3 + k]]
  if (v < 0) for (let i = 0; i < uv.length; i += 6) for (let k = 0; k < 2; k++) [uv[i + 2 + k], uv[i + 4 + k]] = [uv[i + 4 + k], uv[i + 2 + k]]
  const g = new THREE.BufferGeometry()
  g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2))
  g.setAttribute('wear', new THREE.BufferAttribute(new Float32Array(pos.length / 3).fill(wear), 1)); g.computeVertexNormals()
  return weich(g)
}
// Drehkörper entlang Z (vorne = −z): [[z, r], …]. Die Außenseite zeigt immer nach außen, egal ob das Profil von hinten nach
// vorn oder umgekehrt aufgeschrieben ist – vorher war ein Rohr „falsch herum“ von außen durchsichtig (Schaftrohr der Gewehre).
// innen = Hohlform, in die man hineinschaut (Düse).
export function dreh(pts, seg = 20, innen = false) {
  let a = 0
  for (let i = 0; i + 1 < pts.length; i++) a += (pts[i][1] ** 2 + pts[i + 1][1] ** 2) * (pts[i + 1][0] - pts[i][0])
  if (a > 0 !== innen) pts = [...pts].reverse()
  if (grob) seg = 6
  const g = new THREE.LatheGeometry(pts.map(([z, r]) => new THREE.Vector2(Math.max(r, 1e-5), -z)), seg); g.rotateX(-Math.PI / 2)
  const uv = g.attributes.uv, L = Math.abs(pts[0][0] - pts[pts.length - 1][0]); for (let i = 0; i < uv.count; i++) uv.setXY(i, uv.getX(i) * 0.08, uv.getY(i) * L)
  const f = weich(g.toNonIndexed()); f.computeVertexNormals(); return weich(f)
}
// Drehkörper mit geschlossenen Enden (Knöpfe, Bolzen, Drehräder)
export const knopf = (pts, seg) => dreh([[pts[0][0], 0.0002], ...pts, [pts[pts.length - 1][0], 0.0002]], seg)

export class Parts {
  // vw = true: jede Ecke bekommt das Attribut vw = (Abnutzung, Verdeckung) für die Ego-Waffen
  constructor({ vw = false } = {}) { this.list = []; this.vw = vw; this.grob = grob }
  // geo an Position (x,y,z), Drehung (rx,ry,rz), Skalierung; key = Material, group = Teilgruppe (z. B. 'mag')
  add(geo, key, [x = 0, y = 0, z = 0] = [], [rx = 0, ry = 0, rz = 0] = [], { group = 'base', scale, color, bone } = {}) {
    E.set(rx, ry, rz); Q.setFromEuler(E); P.set(x, y, z)
    if (scale) S.set(...(Array.isArray(scale) ? scale : [scale, scale, scale])); else S.set(1, 1, 1)
    M.compose(P, Q, S)
    const g = (geo.index ? geo.toNonIndexed() : geo.clone()).applyMatrix4(M); g.clearGroups()
    if (!g.attributes.uv) g.setAttribute('uv', new THREE.BufferAttribute(new Float32Array(g.attributes.position.count * 2), 2))
    if (this.vw && !g.attributes.wear) g.setAttribute('wear', new THREE.BufferAttribute(new Float32Array(g.attributes.position.count), 1))
    for (const k of Object.keys(g.attributes)) if (!['position', 'normal', 'uv'].includes(k) && !(this.vw && k === 'wear')) g.deleteAttribute(k)
    if (color != null || bone != null) {
      const n = g.attributes.position.count, c = new THREE.Color(color ?? 0xffffff)
      const col = new Float32Array(n * 3), si = new Uint16Array(n * 4), sw = new Float32Array(n * 4)
      for (let i = 0; i < n; i++) { col.set([c.r, c.g, c.b], i * 3); si[i * 4] = bone || 0; sw[i * 4] = 1 }
      g.setAttribute('color', new THREE.BufferAttribute(col, 3))
      if (bone != null) { g.setAttribute('skinIndex', new THREE.Uint16BufferAttribute(si, 4)); g.setAttribute('skinWeight', new THREE.BufferAttribute(sw, 4)) }
    }
    geo.dispose?.()
    this.list.push({ g, key, group })
    return this
  }
  box(w, h, d, key, pos, rot, o) { return this.add(boxGeo(w, h, d), key, pos, rot, o) }
  // Teile je (Gruppe, Material) verschmelzen → { group: [geometry, key][] }
  merged() {
    const by = new Map()
    for (const p of this.list) { const k = p.group + '|' + p.key; if (!by.has(k)) by.set(k, []); by.get(k).push(p.g) }
    const out = {}, fertig = []
    for (const [k, gs] of by) {
      const [group, key] = k.split('|')
      let g = gs.length === 1 ? gs[0] : mergeGeometries(gs, false)
      for (const x of gs) if (x !== g) x.dispose()
      if (this.vw) { g = teileFein(g, this.grob ? 0.09 : 0.034); fertig.push(g) }
      g.computeBoundingSphere(); g.computeBoundingBox()
      ;(out[group] ||= []).push([g, key])
    }
    if (this.vw) verdeckung(fertig)
    return out
  }
}
