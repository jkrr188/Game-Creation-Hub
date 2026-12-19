import * as T from 'three/webgpu'

// A small fixed pool, separate from the conserved mass in the height field.
export function dirtStream(root, Terrain) {
  const count = 96,
    states = Array.from({ length: count }, () => ({ age: 1 }))
  const mesh = new T.InstancedMesh(
    new T.IcosahedronGeometry(1, 0),
    new T.MeshStandardMaterial({ roughness: 0.96 }),
    count,
  )
  const jig = new T.Object3D()
  let cursor = 0
  mesh.frustumCulled = false
  mesh.visible = false
  root.add(mesh)
  for (let i = 0; i < count; i++) mesh.setColorAt(i, new T.Color(0x754421).multiplyScalar(0.45 + Math.random() * 0.7))
  return {
    emit(x, y, z, angle, width, volume) {
      const n = Math.min(9, Math.ceil(volume * 16))
      for (let i = 0; i < n; i++) {
        const p = states[cursor++ % count],
          r = (Math.random() - 0.5) * width
        Object.assign(p, {
          x: x + r * Math.cos(angle),
          y: y + Math.random() * 0.26,
          z: z - r * Math.sin(angle),
          vx: Math.sin(angle) * 1.6 + r,
          vz: Math.cos(angle) * 1.6,
          vy: -0.6,
          age: 0,
          size: 0.055 + Math.random() * 0.095,
        })
      }
    },
    step(dt) {
      let shown = 0
      for (const p of states) {
        if (p.age >= 1) continue
        p.age += dt
        p.x += p.vx * dt
        p.z += p.vz * dt
        p.vy -= 9.81 * dt
        p.y += p.vy * dt
        if (p.y < Terrain.height(p.x, p.z)) {
          p.age = 1
          continue
        }
        jig.position.set(p.x, p.y, p.z)
        jig.rotation.set(p.age * 9, p.x, p.z)
        jig.scale.setScalar(p.size)
        jig.updateMatrix()
        mesh.setMatrixAt(shown++, jig.matrix)
      }
      mesh.count = shown
      mesh.visible = shown > 0
      if (shown) mesh.instanceMatrix.needsUpdate = true
    },
    dispose() {
      mesh.dispose()
    },
  }
}
