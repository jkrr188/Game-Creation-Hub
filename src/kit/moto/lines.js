import * as T from 'three/webgpu'

// A bounded, single draw-call trail. The same contact samples drive soil compression.
export function tyreLines(root, terrain, capacity) {
  const geo = new T.BufferGeometry(),
    vertices = new Float32Array(capacity * 12),
    indices = [],
    uv = []
  for (let i = 0; i < capacity; i++) {
    const j = i * 4
    indices.push(j, j + 1, j + 2, j + 2, j + 1, j + 3)
    uv.push(0, 0, 1, 0, 0, 1, 1, 1)
  }
  const pos = new T.BufferAttribute(vertices, 3).setUsage(T.DynamicDrawUsage)
  geo.setAttribute('position', pos)
  geo.setAttribute('uv', new T.Float32BufferAttribute(uv, 2))
  geo.setIndex(indices)
  geo.setDrawRange(0, 0)
  const canvas = document.createElement('canvas')
  canvas.width = 64
  canvas.height = 128
  const c = canvas.getContext('2d')
  const grad = c.createLinearGradient(0, 0, 64, 0)
  for (const [x, a] of [
    [0, 0],
    [0.22, 0.5],
    [0.5, 0.75],
    [0.78, 0.5],
    [1, 0],
  ])
    grad.addColorStop(x, 'rgba(255,255,255,' + a + ')')
  c.fillStyle = grad
  c.fillRect(0, 0, 64, 128)
  c.fillStyle = '#fff'
  for (let j = 0; j < 6; j++) for (let k = 0; k < 3; k++) c.fillRect(9 + 16 * k, 21 * j + (k === 1 ? 9 : 0), 13, 10)
  const map = new T.CanvasTexture(canvas)
  const mat = new T.MeshBasicMaterial({
    map,
    color: 0x24150c,
    opacity: 0.57,
    transparent: true,
    side: T.DoubleSide,
    depthWrite: false,
    polygonOffset: true,
    polygonOffsetFactor: -1,
    polygonOffsetUnits: -2,
  })
  mat.forceSinglePass = true
  const strip = new T.Mesh(geo, mat)
  strip.frustumCulled = false
  root.add(strip)
  let index = 0,
    count = 0,
    prev = null
  function edge(x, z) {
    return [x, terrain.height(x, z) + (terrain.lat[terrain.cell(x, z)] < terrain.W + 0.45 ? 0.098 : 0.018), z]
  }
  return {
    clear() {
      index = count = 0
      prev = null
      geo.setDrawRange(0, 0)
    },
    dispose() {
      map.dispose()
    },
    step(b, wet, workshop) {
      if (!b.ground || b.crash || b.speed < 1.6) {
        prev = null
        return
      }
      const u = Math.cos(b.yaw),
        v = Math.sin(b.yaw),
        x = b.x - 0.7 * v,
        z = b.z - 0.7 * u
      const d = prev ? Math.hypot(x - prev.x, z - prev.z) : Infinity
      if (d < 0.58) return
      const slip = Math.min(1, Math.abs(b.steer) * 0.6 + b.brk * 0.7 + wet * 0.38 + b.gas * 0.16)
      const w = 0.132 + 0.058 * slip
      const a = edge(x - w * u, z + w * v),
        e = edge(x + w * u, z - w * v)
      if (d < 2.5) {
        const j = index * 4
        pos.setXYZ(j, ...prev.a)
        pos.setXYZ(j + 1, ...prev.e)
        pos.setXYZ(j + 2, ...a)
        pos.setXYZ(j + 3, ...e)
        pos.addUpdateRange(j * 3, 12)
        pos.needsUpdate = true
        index = (index + 1) % capacity
        count = Math.min(capacity, count + 1)
        geo.setDrawRange(0, count * 6)
        workshop?.compact(x, z, slip, d)
      }
      prev = { a, e, x, z }
    },
  }
}

export function compress(terrain, depth, x, z, load, distance) {
  const i = terrain.cell(x, z)
  const amount = Math.max(0, Math.min(0.075 - depth[i], terrain.H[i] + 5, (0.004 + 0.011 * load) * distance))
  if (!amount) return false
  depth[i] += amount
  terrain.H[i] -= amount
  return true
}

// Slope-aligned contact shade for parked and moving earthmovers.
export function footprint(root, terrain, vehicles) {
  const mesh = new T.InstancedMesh(
    new T.PlaneGeometry(1, 1).rotateX(-Math.PI / 2),
    new T.MeshBasicMaterial({
      transparent: true,
      opacity: 0.46,
      depthWrite: false,
      color: 0x160f0c,
      polygonOffset: true,
      polygonOffsetFactor: -2,
      polygonOffsetUnits: -2,
    }),
    vehicles.length,
  )
  const canvas = document.createElement('canvas')
  canvas.width = canvas.height = 64
  const c = canvas.getContext('2d'),
    g = c.createRadialGradient(32, 32, 1, 32, 32, 32)
  g.addColorStop(0, 'white')
  g.addColorStop(0.58, '#ffffffcd')
  g.addColorStop(1, '#ffffff00')
  c.fillStyle = g
  c.fillRect(0, 0, 64, 64)
  mesh.material.map = new T.CanvasTexture(canvas)
  mesh.frustumCulled = false
  root.add(mesh)
  const m = new T.Matrix4(),
    v = new T.Vector3(),
    s = new T.Vector3()
  return {
    update() {
      vehicles.forEach((a, i) => {
        v.set(a.x, terrain.height(a.x, a.z) + 0.094, a.z)
        mesh.setMatrixAt(i, m.compose(v, a.body.quaternion, s.set(4.7, 1, i === 2 ? 8.3 : 6.4)))
      })
      mesh.instanceMatrix.needsUpdate = true
    },
    dispose() {
      mesh.material.map.dispose()
      mesh.dispose()
    },
  }
}
