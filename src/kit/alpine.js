import * as T from 'three/webgpu'

// A shared clump is cheaper than individual grass meshes. Vertex colours darken
// the roots and vary blade tips without requiring alpha testing or overdraw.
export function tussock() {
  const pos = [],
    rgb = []
  for (let i = 0; i < 18; i++) {
    const a = i * 2.39996,
      x = Math.cos(a),
      z = Math.sin(a),
      d = 0.05 + (0.22 * (i % 7)) / 7,
      h = 0.15 + (0.26 * (i % 5)) / 5
    pos.push(
      x * d - z * 0.04,
      -0.04,
      z * d + x * 0.04,
      x * d + z * 0.04,
      -0.04,
      z * d - x * 0.04,
      x * d * 1.35,
      h * 0.61,
      z * d * 1.35,
      x * d * 1.35,
      h * 0.61,
      z * d * 1.35,
      x * d + z * 0.04,
      -0.04,
      z * d - x * 0.04,
      x * (d + 0.15),
      h,
      z * (d + 0.15),
    )
    for (const t of [0.22, 0.24, 0.74, 0.74, 0.25, 1]) rgb.push(t * (0.72 + 0.05 * (i % 6)), t, t * 0.69)
  }
  const g = new T.BufferGeometry()
  g.setAttribute('position', new T.Float32BufferAttribute(pos, 3))
  g.setAttribute('color', new T.Float32BufferAttribute(rgb, 3))
  g.computeVertexNormals()
  return g
}
export function vergeMaterial() {
  return new T.MeshStandardMaterial({ color: 0x9ea361, vertexColors: true, side: T.DoubleSide, roughness: 0.94 })
}
export function groundDetail(material, path, strength = 0.5) {
  const loader = new T.TextureLoader()
  for (const [key, file] of [
    ['normalMap', 'normal'],
    ['roughnessMap', 'rough'],
  ]) {
    const tex = loader.load('./assets/library/' + path + '/' + file + '.jpg', undefined, undefined, () => {
      if (material[key] === tex) {
        material[key] = null
        material.needsUpdate = true
      }
      tex.dispose()
    })
    tex.wrapS = tex.wrapT = T.RepeatWrapping
    tex.anisotropy = 4
    material[key] = tex
  }
  material.normalScale.setScalar(strength)
  material.needsUpdate = true
}
export function detailRange(q) {
  return { low: 0, medium: 40, high: 75, ultra: 115, kino: 165 }[q] ?? 75
}
