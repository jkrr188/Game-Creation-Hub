import * as T from 'three/webgpu'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'

// Camera and cabin share a chassis reference, so the horizon stays level over bumps.
export function cabin() {
  const root = new T.Group()
  const rubber = new T.MeshStandardMaterial({ color: 0x101419, roughness: 0.8 })
  const steel = new T.MeshStandardMaterial({ color: 0x484e57, metalness: 0.65 })
  const yellow = new T.MeshBasicMaterial({ color: 0xffc834 })
  function mesh(geo, material, x, y, z, parent = root) {
    const m = new T.Mesh(geo, material)
    m.position.set(x, y, z)
    parent.add(m)
    return m
  }
  const box = (x, y, z) => new T.BoxGeometry(x, y, z)
  mesh(box(1.86, 0.24, 0.68), rubber, 0, 0.922, 0.74)
  mesh(box(1.82, 0.05, 0.79), new T.MeshStandardMaterial({ color: 0x1644b1 }), 0, 0.93, 1.45).rotation.x = 0.12
  mesh(box(1.84, 0.12, 0.17), rubber, 0, 1.632, 0.36)
  mesh(box(0.44, 0.07, 0.29), rubber, 0.33, 1.06, 0.83)
  const rods = []
  for (const d of [-1, 1]) {
    const v = new T.Vector3(d * 0.8, 0.92, 1.1),
      a = new T.Vector3(d * 0.67, 1.61, 0.3),
      mid = a.clone().lerp(v, 0.5),
      line = v.sub(a)
    rods.push(
      new T.CylinderGeometry(0.062, 0.075, line.length(), 10)
        .applyQuaternion(new T.Quaternion().setFromUnitVectors(new T.Vector3(0, 1, 0), line.normalize()))
        .translate(mid.x, mid.y, mid.z),
    )
  }
  mesh(mergeGeometries(rods), rubber, 0, 0, 0)
  const wheel = new T.Group()
  wheel.position.set(0.26, 0.957, 0.257)
  root.add(wheel)
  mesh(new T.TorusGeometry(0.181, 0.021, 10, 40), rubber, 0, 0, 0, wheel)
  mesh(box(0.024, 0.043, 0.046), yellow, 0, 0.181, 0, wheel)
  mesh(box(0.35, 0.035, 0.02), steel, 0, 0, 0, wheel)
  mesh(box(0.043, 0.17, 0.018), steel, 0, -0.08, 0, wheel)
  mesh(new T.CylinderGeometry(0.045, 0.045, 0.04, 10).rotateX(Math.PI / 2), rubber, 0, 0, 0, wheel)
  const canvas = document.createElement('canvas')
  canvas.width = 512
  canvas.height = 192
  const ctx = canvas.getContext('2d'),
    map = new T.CanvasTexture(canvas)
  map.colorSpace = T.SRGBColorSpace
  mesh(box(0.36, 0.148, 0.13), rubber, 0.26, 1.125, 0.604)
  mesh(new T.PlaneGeometry(0.325, 0.123), new T.MeshBasicMaterial({ map }), 0.26, 1.125, 0.535).rotation.y = Math.PI
  let last = ''
  return {
    root,
    update(p) {
      wheel.rotation.z = clampTurn(-p.steer * 8)
      const gear = p.v < -0.2 ? 'R' : p.gear,
        km = Math.round(Math.abs(p.v) * 3.6),
        rpm = Math.floor(p.rpm / 500)
      const code = [gear, km, rpm].join('/')
      if (code === last) return
      last = code
      ctx.fillStyle = '#10171e'
      ctx.fillRect(0, 0, 512, 192)
      for (let i = 0; i < 15; i++) {
        ctx.fillStyle = i >= rpm ? '#344450' : i < 10 ? '#6cfa99' : i < 13 ? '#f8e477' : '#ff5337'
        ctx.fillRect(20 + i * 32, 12, 24, 16)
      }
      ctx.fillStyle = '#ffcf2c'
      ctx.font = 'bold 144px sans-serif'
      ctx.fillText(gear, 15, 160)
      ctx.fillStyle = '#fff'
      ctx.font = 'bold 107px monospace'
      ctx.fillText(km, 160, 148)
      ctx.font = 'bold 36px sans-serif'
      ctx.fillText('km/h', 386, 146)
      map.needsUpdate = true
    },
  }
}
const clampTurn = (x) => Math.min(3.4, Math.max(-3.4, x))
