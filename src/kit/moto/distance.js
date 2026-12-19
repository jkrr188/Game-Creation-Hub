// Alternate index ranges share positions, normals and material. Keep the outside
// edge at 1 m so adjacent tiles can change detail independently without holes.
export function terrainRange(geo, w, h) {
  const dense = geo.index.array,
    indices = Array.from(dense)
  const stride = w + 1,
    at = (x, z) => z * stride + x
  for (let z = 0; z < h; z += 4)
    for (let x = 0; x < w; x += 4) {
      const r = Math.min(w, x + 4),
        b = Math.min(h, z + 4)
      if (r - x < 2 || b - z < 2) {
        for (let j = z; j < b; j++)
          for (let i = x; i < r; i++) {
            const a = at(i, j)
            indices.push(a, a + stride, a + 1, a + 1, a + stride, a + stride + 1)
          }
      } else if (!x || !z || r === w || b === h) {
        const center = at((x + r) >> 1, (z + b) >> 1)
        const edge = (a, b, step) => {
          for (let i = a; i !== b; i += step) indices.push(center, i, i + step)
        }
        edge(at(x, z), at(x, b), x === 0 ? stride : (b - z) * stride)
        edge(at(x, b), at(r, b), b === h ? 1 : r - x)
        edge(at(r, b), at(r, z), r === w ? -stride : (z - b) * stride)
        edge(at(r, z), at(x, z), z === 0 ? -1 : x - r)
      } else indices.push(at(x, z), at(x, b), at(r, z), at(r, z), at(x, b), at(r, b))
    }
  geo.setIndex(indices)
  geo.setDrawRange(0, dense.length)
  geo.computeBoundingBox()
  const { min, max } = geo.boundingBox
  let far = false
  return (x, z, radius) => {
    const dx = Math.max(0, min.x - x, x - max.x),
      dz = Math.max(0, min.z - z, z - max.z)
    const next = dx * dx + dz * dz > (radius + (far ? 0 : 20)) ** 2
    if (next === far) return
    far = next
    geo.setDrawRange(far ? dense.length : 0, far ? indices.length - dense.length : dense.length)
  }
}
