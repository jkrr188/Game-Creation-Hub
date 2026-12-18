// Baukasten für prozedurale Modelle: Teile sammeln, je (Gruppe, Material) zu EINEM Mesh verschmelzen (wenige Draw-Calls).
import * as THREE from 'three/webgpu'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'
import { boxGeo } from './mats.js'

const E = new THREE.Euler(), Q = new THREE.Quaternion(), M = new THREE.Matrix4(), S = new THREE.Vector3(1, 1, 1), P = new THREE.Vector3()

// Abgerundeter Block: Profil (w × h) mit Radius r, entlang Z der Länge len, Mitte im Ursprung
export function roundBox(w, h, len, r = Math.min(w, h) * 0.25, seg = 3) {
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
  const g = new THREE.CylinderGeometry(r1, r2, len, seg, 1, open); g.rotateX(-Math.PI / 2)
  const uv = g.attributes.uv; for (let i = 0; i < uv.count; i++) uv.setXY(i, uv.getX(i) * Math.PI * 2 * Math.max(r1, r2), uv.getY(i) * len)
  return g
}
export function cylY(r1, r2, len, seg = 12) { const g = new THREE.CylinderGeometry(r1, r2, len, seg); return g }

export class Parts {
  constructor() { this.list = [] }
  // geo an Position (x,y,z), Drehung (rx,ry,rz), Skalierung; key = Material, group = Teilgruppe (z. B. 'mag')
  add(geo, key, [x = 0, y = 0, z = 0] = [], [rx = 0, ry = 0, rz = 0] = [], { group = 'base', scale, color, bone } = {}) {
    E.set(rx, ry, rz); Q.setFromEuler(E); P.set(x, y, z)
    if (scale) S.set(...(Array.isArray(scale) ? scale : [scale, scale, scale])); else S.set(1, 1, 1)
    M.compose(P, Q, S)
    const g = (geo.index ? geo.toNonIndexed() : geo.clone()).applyMatrix4(M); g.clearGroups()
    if (!g.attributes.uv) g.setAttribute('uv', new THREE.BufferAttribute(new Float32Array(g.attributes.position.count * 2), 2))
    for (const k of Object.keys(g.attributes)) if (!['position', 'normal', 'uv'].includes(k)) g.deleteAttribute(k)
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
    const out = {}
    for (const [k, gs] of by) {
      const [group, key] = k.split('|')
      const g = gs.length === 1 ? gs[0] : mergeGeometries(gs, false)
      for (const x of gs) if (x !== g) x.dispose()
      g.computeBoundingSphere(); g.computeBoundingBox()
      ;(out[group] ||= []).push([g, key])
    }
    return out
  }
}
