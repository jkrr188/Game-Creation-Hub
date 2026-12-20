// Keep the original buffers for collision, skinning, morph targets and high quality.
// Only replace the index of a compatible visual copy. Cache by source geometry.
const reduced = new WeakMap()
export async function simplifyVisuals(model, quality) {
  const ratio = quality === 'low' ? 0.42 : quality === 'medium' ? 0.72 : 1
  if (ratio === 1) return
  const meshes = []
  model.traverse((o) => {
    const g = o.geometry,
      p = g?.attributes?.position
    if (
      !o.isMesh ||
      o.isSkinnedMesh ||
      o.isInstancedMesh ||
      !g.index ||
      g.index.count < 24000 ||
      g.groups.length > 1 ||
      g.drawRange.start !== 0 ||
      g.drawRange.count !== Infinity ||
      Object.keys(g.morphAttributes).length ||
      p?.itemSize !== 3 ||
      p.isInterleavedBufferAttribute ||
      !(p.array instanceof Float32Array)
    )
      return
    meshes.push(o)
  })
  if (!meshes.length) return
  const { MeshoptSimplifier: opt } = await import('three/addons/libs/meshopt_simplifier.module.js')
  if (!opt.supported) return
  await opt.ready
  for (const mesh of meshes) {
    const g = mesh.geometry
    if (!reduced.has(g)) reduced.set(g, new Map())
    const cache = reduced.get(g)
    if (!cache.has(quality)) {
      const source = g.index.array
      const [indices] = opt.simplify(
        source instanceof Uint32Array ? source : new Uint32Array(source),
        g.attributes.position.array,
        3,
        Math.floor((source.length * ratio) / 3) * 3,
        0.008,
        ['LockBorder'],
      )
      if (indices.length && indices.length < source.length) {
        const copy = g.clone()
        copy.setIndex(new g.index.constructor(new source.constructor(indices), 1))
        if (copy.groups.length) copy.groups[0].count = indices.length
        cache.set(quality, copy)
      } else cache.set(quality, g)
    }
    mesh.geometry = cache.get(quality)
  }
}
