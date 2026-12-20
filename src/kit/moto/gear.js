import * as T from 'three/webgpu'
import { ImprovedNoise } from 'three/addons/math/ImprovedNoise.js'

// Cross-sections in local Y, half width, half depth and fore/aft offset.
export function shell(rows, facets = 16) {
  const coords = [],
    uv = [],
    indices = []
  for (const [j, [y, w, d, z = 0]] of rows.entries()) {
    for (let i = 0; i <= facets; i++) {
      const a = (i * 2 * Math.PI) / facets
      coords.push(w * Math.sin(a), y, z + d * Math.cos(a))
      uv.push(i / facets, j / (rows.length - 1))
      const k = coords.length / 3 - 1
      if (i && j) indices.push(k - facets - 2, k - facets - 1, k, k - facets - 2, k, k - 1)
    }
  }
  const g = new T.BufferGeometry()
  g.setAttribute('position', new T.Float32BufferAttribute(coords, 3))
  g.setAttribute('uv', new T.Float32BufferAttribute(uv, 2))
  g.setIndex(indices)
  g.computeVertexNormals()
  return g
}

// Shared, irregular crowns. Vary silhouettes without spawning a mesh per branch.
const noise = new ImprovedNoise()
export function canopy(r, seed) {
  const g = new T.IcosahedronGeometry(r, 2),
    p = g.attributes.position
  for (let i = 0; i < p.count; i++) {
    const x = p.getX(i),
      y = p.getY(i),
      z = p.getZ(i)
    const f = 1 + 0.44 * noise.noise(x * 2 + seed, y * 2, z * 2) + 0.18 * noise.noise(x * 5, y * 5, z * 5)
    p.setXYZ(i, x * f, y * f, z * f)
  }
  g.computeVertexNormals()
  return g
}
export function spruce() {
  const pts = []
  for (let j = 0; j < 10; j++) {
    const y = 1.6 + j * 0.49,
      r = 1.65 - j * 0.14
    for (let i = 0; i < 11; i++) {
      const a = (i * 2 * Math.PI) / 11 + j * 1.72
      const len = r * (0.89 + 0.27 * Math.sin(i * 17 + j * 31))
      const point = (v, k, h) => pts.push(Math.sin(v) * k, h, Math.cos(v) * k)
      const tip = y - 0.46 + 0.22 * Math.cos(i * 13 + j * 3)
      // Split branch tips break up the repeating triangular silhouette.
      if(j<8 && (i+j)%2===0){
        const side=(i%2?1:-1)*.18
        point(a, r*.53,y+.22)
        point(a-.12,r*.8,tip+.17)
        point(a+side,len*1.11,tip-.13)
      }
      point(a, 0, y + 0.87)
      point(a - 0.48, r * 0.6, y - 0.08)
      point(a, len, tip)
      point(a, 0, y + 0.87)
      point(a, len, tip)
      point(a + 0.48, r * 0.6, y - 0.08)
    }
  }
  const g = new T.BufferGeometry()
  g.setAttribute('position', new T.Float32BufferAttribute(pts, 3))
  g.computeVertexNormals()
  return g
}
