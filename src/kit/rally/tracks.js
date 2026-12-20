import * as T from 'three/webgpu'

// A fixed ring of paired rear tyre prints. Place them on the bank, independent of body roll.
export function skidMarks(stage) {
  const count = 240,
    marks = new T.InstancedMesh(
      new T.PlaneGeometry(0.21, 1).rotateX(-Math.PI / 2),
      new T.MeshBasicMaterial({
        color: 0x231e19,
        transparent: true,
        opacity: 0.43,
        depthWrite: false,
        polygonOffset: true,
        polygonOffsetFactor: -1,
      }),
      count,
    )
  marks.count = 0
  marks.frustumCulled = false
  const stamp = new T.Object3D()
  let last = null,
    cursor = 0
  function update(p, input) {
    const slipping = p.slip > 0.115 || input.brake || input.fire || Math.abs(p.lane) > stage.width
    if (!slipping || p.v < 4) {
      last = null
      return
    }
    const x = p.x - Math.sin(p.h) * 1.28,
      z = p.z - Math.cos(p.h) * 1.28
    const distance = last ? Math.hypot(last.x - x, last.z - z) : 0
    if (last && distance < 0.28) return
    if (last && distance < 2) {
      for (const sign of [-1, 1]) {
        const X = (x + last.x) * 0.5 + Math.cos(p.h) * sign * 0.92,
          Z = (z + last.z) * 0.5 - Math.sin(p.h) * sign * 0.92
        const { s, lane } = stage.project(X, Z, p.s),
          road = stage.at(s, lane)
        stamp.position.set(X, road.y + 0.018, Z)
        stamp.rotation.set(-road.slope, Math.atan2(x - last.x, z - last.z), road.bank, 'YXZ')
        stamp.scale.z = distance + 0.04
        stamp.updateMatrix()
        marks.setMatrixAt(cursor, stamp.matrix)
        cursor = (cursor + 1) % count
        marks.count = Math.min(count, marks.count + 1)
      }
      marks.instanceMatrix.needsUpdate = true
    }
    last = { x, z }
  }
  return { marks, update }
}
