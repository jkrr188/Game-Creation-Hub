// Bau-Kit: Sammel-Geometrie. Viele Kästen/Formen je Material-Schlüssel landen in EINEM Mesh
// (= ein Draw-Call je Material). UVs in Metern (Textur-Kachelgröße steckt im Material), daher laufen
// Fassaden und Böden über Stoßkanten hinweg. Dazu: Kollisions-Beschreibungen für Rapier ohne Rapier-Import.
import * as THREE from 'three/webgpu'

const _m = new THREE.Matrix4(), _v = new THREE.Vector3(), _n = new THREE.Vector3(), _q = new THREE.Quaternion(), _e = new THREE.Euler()
// Kasten-Seiten: Normale, U-Achse, V-Achse (lokal)
const FACES = {
  px: [[1, 0, 0], [0, 0, -1], [0, 1, 0]], nx: [[-1, 0, 0], [0, 0, 1], [0, 1, 0]],
  py: [[0, 1, 0], [1, 0, 0], [0, 0, -1]], ny: [[0, -1, 0], [1, 0, 0], [0, 0, 1]],
  pz: [[0, 0, 1], [1, 0, 0], [0, 1, 0]], nz: [[0, 0, -1], [-1, 0, 0], [0, 1, 0]],
}
const FACE_KEYS = Object.keys(FACES)

/** Sammelt Geometrie je Material-Schlüssel. seg = Marke für auswahl.js oder null. m = aktuelle Welt-Matrix (Stapel per at()/push()). */
export class Batch {
  // teil = andere Batch: beide füllen dieselben Töpfe (ein Draw-Call je Material), behalten aber eigene Matrix, Farbe und Marke
  constructor(teil = null) { this.buckets = teil ? teil.buckets : new Map(); this.seg = teil ? teil.seg : null; this.m = new THREE.Matrix4(); this.stack = []; this.tris = 0; this.remap = null; this.tint = null; this._tc = new THREE.Color() }
  // remap { schlüssel: ersatz } + tint (Farbe): zusammengefasste Wiederholteile, z. B. Autos je eigener Lackfarbe (Vertex-Farbe)
  tinted(key) { return this.tint != null && this.remap?.[key] ? this._tc.set(this.tint) : null }
  bucket(key) {
    if (this.remap?.[key]) key = this.remap[key]
    let b = this.buckets.get(key)
    if (!b) this.buckets.set(key, (b = { pos: [], nor: [], uv: [], col: [], idx: [], vc: false, ruf: [], marke: [] }))
    b.ruf.push(b.idx.length); b.marke.push(this.seg) // jeder Aufruf = ein Teil; seg = Marke für die Auswahl nach Abstand (auswahl.js)
    return b
  }
  push(mat) { this.stack.push(this.m.clone()); this.m.multiply(mat); return this }
  pop() { this.m.copy(this.stack.pop()); return this }
  /** Lokales Koordinatensystem: Ursprung (x,y,z), Drehung yaw (rad) um Y; fn(b) zeichnet darin. */
  at(x, y, z, yaw, fn) {
    _m.makeRotationY(yaw || 0).setPosition(x, y, z)
    this.push(_m.clone()); try { fn(this) } finally { this.pop() }
    return this
  }
  /**
   * Kasten. mats: Schlüssel oder { px,nx,py,ny,pz,nz, all } (null = Seite weglassen).
   * c = Mitte [x,y,z], s = Größe [b,h,t], o: { rotY, rotX, rotZ, color: 0xRRGGBB (Vertex-Farbe) }.
   */
  box(mats, c, s, o = {}) {
    const hx = s[0] / 2, hy = s[1] / 2, hz = s[2] / 2
    const local = new THREE.Matrix4()
    if (o.rotX || o.rotY || o.rotZ) local.makeRotationFromEuler(_e.set(o.rotX || 0, o.rotY || 0, o.rotZ || 0, 'YXZ'))
    local.setPosition(c[0], c[1], c[2])
    const M = new THREE.Matrix4().multiplyMatrices(this.m, local)
    const N = new THREE.Matrix3().setFromMatrix4(M)
    const col = o.color != null ? new THREE.Color(o.color) : null
    for (const f of FACE_KEYS) {
      const key = typeof mats === 'string' ? mats : (mats[f] !== undefined ? mats[f] : mats.all)
      if (!key) continue
      const fc = col || this.tinted(key)
      const [nn, uu, vv] = FACES[f], b = this.bucket(key), base = b.pos.length / 3
      // Halbachsen entlang u, v, n
      const ext = a => Math.abs(a[0]) * hx + Math.abs(a[1]) * hy + Math.abs(a[2]) * hz
      const eu = ext(uu), ev = ext(vv), en = ext(nn)
      // UV in Metern: Mittelpunkt + lokale Lage, damit Nachbar-Kästen nahtlos weiterlaufen
      const cu = c[0] * uu[0] + c[1] * uu[1] + c[2] * uu[2], cv = c[0] * vv[0] + c[1] * vv[1] + c[2] * vv[2]
      _n.set(nn[0], nn[1], nn[2]).applyMatrix3(N).normalize()
      for (const [su, sv] of [[-1, -1], [1, -1], [1, 1], [-1, 1]]) {
        _v.set(nn[0] * en + uu[0] * eu * su + vv[0] * ev * sv, nn[1] * en + uu[1] * eu * su + vv[1] * ev * sv, nn[2] * en + uu[2] * eu * su + vv[2] * ev * sv).applyMatrix4(M)
        b.pos.push(_v.x, _v.y, _v.z); b.nor.push(_n.x, _n.y, _n.z)
        b.uv.push(cu + eu * su + (o.uo || 0), cv + ev * sv)
        if (fc) { b.col.push(fc.r, fc.g, fc.b); b.vc = true } else b.col.push(1, 1, 1)
      }
      b.idx.push(base, base + 1, base + 2, base, base + 2, base + 3)
      this.tris += 2
    }
    return this
  }
  /** Beliebige Geometrie anhängen (lokale Matrix mat). UV: Kasten-Projektion in Metern (o.uv = 'box') oder eigene × o.uvScale. */
  geo(key, geometry, mat, o = {}) {
    const g = geometry.index ? geometry : geometry
    const pa = g.attributes.position, na = g.attributes.normal, ua = g.attributes.uv
    const M = new THREE.Matrix4().multiplyMatrices(this.m, mat || new THREE.Matrix4())
    const N = new THREE.Matrix3().getNormalMatrix(M)
    const L = new THREE.Matrix4().copy(mat || new THREE.Matrix4())
    const col = o.color != null ? new THREE.Color(o.color) : this.tinted(key)
    const b = this.bucket(key), base = b.pos.length / 3
    const lp = new THREE.Vector3()
    for (let i = 0; i < pa.count; i++) {
      _v.fromBufferAttribute(pa, i); lp.copy(_v).applyMatrix4(L); _v.applyMatrix4(M)
      b.pos.push(_v.x, _v.y, _v.z)
      if (na) _n.fromBufferAttribute(na, i).applyMatrix3(N).normalize(); else _n.set(0, 1, 0)
      b.nor.push(_n.x, _n.y, _n.z)
      if (o.uv === 'box' || !ua) {
        const ax = Math.abs(_n.x), ay = Math.abs(_n.y), az = Math.abs(_n.z)
        if (ay >= ax && ay >= az) b.uv.push(lp.x, lp.z); else if (ax >= az) b.uv.push(lp.z, lp.y); else b.uv.push(lp.x, lp.y)
      } else b.uv.push(ua.getX(i) * (o.uvScale?.[0] ?? 1), ua.getY(i) * (o.uvScale?.[1] ?? 1))
      if (col) { b.col.push(col.r, col.g, col.b); b.vc = true } else b.col.push(1, 1, 1)
    }
    if (g.index) { for (let i = 0; i < g.index.count; i++) b.idx.push(base + g.index.getX(i)); this.tris += g.index.count / 3 }
    else { for (let i = 0; i < pa.count; i++) b.idx.push(base + i); this.tris += pa.count / 3 }
    return this
  }
  /** Ebenes Vieleck (konvex, Punkte gegen den Uhrzeigersinn von der Normalen aus gesehen), UV planar in Metern. */
  poly(key, pts, o = {}) {
    if (o.n) { // gewünschte Normale (lokal): Reihenfolge notfalls umdrehen
      const [a, c, d] = pts, ux = c[0] - a[0], uy = c[1] - a[1], uz = c[2] - a[2], vx = d[0] - a[0], vy = d[1] - a[1], vz = d[2] - a[2]
      const nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx
      if (nx * o.n[0] + ny * o.n[1] + nz * o.n[2] < 0) pts = [...pts].reverse()
    }
    const b = this.bucket(key), base = b.pos.length / 3
    const p = pts.map(q => new THREE.Vector3(...q).applyMatrix4(this.m))
    const n = new THREE.Vector3().subVectors(p[1], p[0]).cross(new THREE.Vector3().subVectors(p[2], p[0])).normalize()
    const ln = new THREE.Vector3().subVectors(new THREE.Vector3(...pts[1]), new THREE.Vector3(...pts[0])).cross(new THREE.Vector3().subVectors(new THREE.Vector3(...pts[2]), new THREE.Vector3(...pts[0]))).normalize()
    const ax = Math.abs(ln.x), ay = Math.abs(ln.y), az = Math.abs(ln.z)
    pts.forEach((q, i) => {
      b.pos.push(p[i].x, p[i].y, p[i].z); b.nor.push(n.x, n.y, n.z)
      if (ay >= ax && ay >= az) b.uv.push(q[0], q[2]); else if (ax >= az) b.uv.push(q[2], q[1]); else b.uv.push(q[0], q[1])
      b.col.push(1, 1, 1)
    })
    for (let i = 1; i < pts.length - 1; i++) { b.idx.push(base, base + i, base + i + 1); if (o.both) b.idx.push(base, base + i + 1, base + i) }
    this.tris += pts.length - 2
    return this
  }
  get empty() { return this.buckets.size === 0 }
  /** Fertige BufferGeometries je Schlüssel: [[key, geometry, vertexColors]] */
  geometries() {
    const out = []
    for (const [key, b] of this.buckets) {
      if (!b.idx.length) continue
      const g = new THREE.BufferGeometry()
      g.setAttribute('position', new THREE.Float32BufferAttribute(b.pos, 3))
      g.setAttribute('normal', new THREE.Float32BufferAttribute(b.nor, 3))
      g.setAttribute('uv', new THREE.Float32BufferAttribute(b.uv, 2))
      if (b.vc) g.setAttribute('color', new THREE.Float32BufferAttribute(b.col, 3))
      g.setIndex(b.pos.length / 3 > 65535 ? new THREE.Uint32BufferAttribute(b.idx, 1) : new THREE.Uint16BufferAttribute(b.idx, 1))
      g.computeBoundingSphere(); g.computeBoundingBox()
      out.push([key, g, b.vc])
    }
    return out
  }
}

// ---------- Kollision (Beschreibungen, Rapier-frei) ----------
/** Sammelt Kollisionskästen in Welt-Koordinaten. Platzierung: Lage (x,y,z) + Drehung yaw um Y. */
export class Colliders {
  constructor(x = 0, y = 0, z = 0, yaw = 0) { this.list = []; this.place(x, y, z, yaw) }
  place(x, y, z, yaw) { this.x = x; this.y = y; this.z = z; this.yaw = yaw; this.c = Math.cos(yaw); this.s = Math.sin(yaw); return this }
  /** lokal → Welt */
  pt(lx, ly, lz) { return [this.x + lx * this.c + lz * this.s, this.y + ly, this.z - lx * this.s + lz * this.c] }
  /** Kasten (lokale Mitte, volle Größe, Drehung um Y lokal). tag: 'wand'|'boden'|'treppe'|'glas'|'moebel'|… */
  box(c, s, rotY = 0, tag = 'wand') {
    if (s[0] <= 0.001 || s[1] <= 0.001 || s[2] <= 0.001) return null
    const d = { type: 'box', center: this.pt(c[0], c[1], c[2]), halfExtents: [s[0] / 2, s[1] / 2, s[2] / 2], rotationY: this.yaw + rotY, tag }
    this.list.push(d); return d
  }
  /** Schräger Kasten (Rampe/Treppe): Drehung lokal als Euler (YXZ). quat = Welt-Drehung [x,y,z,w]. */
  tilted(c, s, rotX, rotY = 0, tag = 'treppe') {
    _q.setFromEuler(_e.set(rotX, this.yaw + rotY, 0, 'YXZ'))
    const d = { type: 'box', center: this.pt(c[0], c[1], c[2]), halfExtents: [s[0] / 2, s[1] / 2, s[2] / 2], rotationY: this.yaw + rotY, quat: [_q.x, _q.y, _q.z, _q.w], tag }
    this.list.push(d); return d
  }
}

/** Drehung eines Kollisionskastens als Quaternion {x,y,z,w} (rotationY oder quat). */
export function colliderQuat(d) {
  if (d.quat) return { x: d.quat[0], y: d.quat[1], z: d.quat[2], w: d.quat[3] }
  const a = (d.rotationY || 0) / 2
  return { x: 0, y: Math.sin(a), z: 0, w: Math.cos(a) }
}

// ---------- Zufall mit Seed ----------
export function seeded(seed = 1) {
  let s = (Math.abs(Math.floor(seed * 2654435761)) % 2147483647) || 1
  const r = () => (s = (s * 16807) % 2147483647) / 2147483647
  r.range = (a, b) => a + r() * (b - a)
  r.int = (a, b) => Math.floor(a + r() * (b - a + 1))
  r.pick = arr => arr[Math.floor(r() * arr.length) % arr.length]
  r.chance = p => r() < p
  return r
}
