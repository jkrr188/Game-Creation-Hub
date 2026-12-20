import * as T from 'three/webgpu'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'

// One vertex-painted shell, with separate hubs, tail lights and glass.
export function rallyCar() {
  const root = new T.Group(),
    shell = new T.Group(),
    wheels = [],
    parts = []
  root.add(shell)
  const black = 0x13181f,
    trim = 0x333840,
    paint = 0x1742ac,
    white = 0xf8f2de,
    red = 0xe23418,
    gold = 0xf6ae39
  const mesh = (parent, geo, mat, x = 0, y = 0, z = 0) => {
    const o = new T.Mesh(geo, mat)
    o.position.set(x, y, z)
    parent.add(o)
    return o
  }
  function add(geo, col, x = 0, y = 0, z = 0) {
    const g = geo.index ? geo.toNonIndexed() : geo
    g.deleteAttribute('uv')
    g.translate(x, y, z)
    g.computeVertexNormals()
    const colors = new Float32Array(g.attributes.position.count * 3),
      c = new T.Color(col)
    for (let j = 0; j < colors.length; j += 3) c.toArray(colors, j)
    g.setAttribute('color', new T.BufferAttribute(colors, 3))
    parts.push(g)
  }
  function box(w, h, l, col, x, y, z, rx = 0, rz = 0) {
    add(new T.BoxGeometry(w, h, l).rotateX(rx).rotateZ(rz), col, x, y, z)
  }
  function pipe(a, b, r, color) {
    const v = new T.Vector3(...a),
      d = new T.Vector3(...b).sub(v)
    const geo = new T.CylinderGeometry(r, r, d.length(), 8)
    geo.applyQuaternion(new T.Quaternion().setFromUnitVectors(new T.Vector3(0, 1, 0), d.normalize()))
    add(geo, color, ...v.addScaledVector(d, 0.5).toArray())
  }
  function quad(a, b, c, d, col) {
    const g = new T.BufferGeometry()
    g.setAttribute('position', new T.Float32BufferAttribute([...a, ...b, ...c, ...a, ...c, ...d], 3))
    add(g, col)
  }
  // Cross sections follow the three-door hatch, flared shoulders and raked rear.
  function loft(rows, col) {
    const rings = rows.map(([z, w, b, t, cap]) => [
      [-w * 0.94, b, z],
      [-w, t - 0.09, z],
      [-cap, t, z],
      [cap, t, z],
      [w, t - 0.09, z],
      [w * 0.94, b, z],
    ])
    for (let j = 1; j < rings.length; j++)
      for (let k = 0; k < 6; k++) {
        const next = (k + 1) % 6
        quad(rings[j - 1][k], rings[j][k], rings[j][next], rings[j - 1][next], col)
      }
    for (const ring of [rings[0], rings.at(-1)])
      for (let k = 1; k < 5; k++) quad(ring[0], ring[k], ring[k + 1], ring[0], col)
  }
  loft(
    [
      [-2, 0.79, 0.34, 0.82, 0.72],
      [-1.88, 0.92, 0.28, 0.97, 0.78],
      [-1.35, 0.96, 0.29, 1.01, 0.8],
      [0.9, 0.94, 0.27, 0.96, 0.78],
      [1.83, 0.91, 0.32, 0.82, 0.76],
      [2.05, 0.82, 0.35, 0.74, 0.72],
    ],
    paint,
  )
  loft(
    [
      [-1.85, 0.86, 0.92, 0.98, 0.79],
      [-1.27, 0.766, 0.96, 1.51, 0.685],
      [0.34, 0.73, 0.92, 1.53, 0.66],
      [1.15, 0.84, 0.9, 0.95, 0.77],
    ],
    0x172734,
  )
  loft(
    [
      [-1.34, 0.72, 1.45, 1.53, 0.65],
      [-0.85, 0.746, 1.48, 1.59, 0.66],
      [0.31, 0.73, 1.47, 1.56, 0.64],
      [0.44, 0.69, 1.44, 1.51, 0.64],
    ],
    white,
  )
  box(0.48, 0.1, 0.4, paint, 0, 1.62, -0.13)
  box(0.38, 0.063, 0.02, black, 0, 1.63, 0.074)
  box(1.86, 0.075, 0.36, black, 0, 1.55, -1.92, -0.13)
  box(1.79, 0.035, 0.3, paint, 0, 1.58, -1.92, -0.13)
  box(1.71, 0.14, 0.12, black, 0, 0.32, -1.99)
  box(1.84, 0.086, 0.2, black, 0, 0.29, 2.01)
  box(1.61, 0.14, 0.035, black, 0, 0.801, -2.015)
  box(1.37, 0.22, 0.07, black, 0, 0.54, 2.055)
  for (const dir of [-1, 1]) {
    const at = (x, y, z) => [x * dir, y, z]
    pipe(at(0.74, 0.96, -1.8), at(0.693, 1.5, -1.29), 0.076, paint)
    pipe(at(0.7, 1.48, 0.35), at(0.81, 0.94, 1.13), 0.055, white)
    pipe(at(0.865, 0.93, -0.62), at(0.724, 1.51, -0.62), 0.068, trim)
    pipe(at(0.67, 1.48, -1.32), at(-0.68, 0.97, -1.82), 0.026, 0x8999a0)
    box(0.067, 0.37, 0.15, black, ...at(0.62, 1.39, -1.65), -0.84)
    box(0.045, 0.22, 0.42, paint, ...at(0.92, 1.56, -1.92))
    box(0.037, 0.045, 0.36, gold, ...at(0.949, 1.56, -1.92))
    box(0.2, 0.104, 0.18, red, ...at(1.01, 1.06, 0.63))
    pipe(at(0.82, 0.99, 0.73), at(1, 1.05, 0.65), 0.032, black)
    box(0.09, 0.13, 2.09, black, ...at(0.94, 0.31, 0))
    box(0.05, 0.074, 2.05, gold, ...at(0.964, 0.41, 0))
    quad(at(0.967, 0.44, -0.92), at(0.967, 0.84, -0.25), at(0.967, 0.88, 0.64), at(0.967, 0.44, 0.08), white)
    box(0.4, 0.089, 0.065, white, ...at(0.62, 0.69, 2.04))
    box(0.09, 0.062, 0.28, black, ...at(0.36, 0.943, 1.3), 0.15)
    box(0.15, 0.06, 0.18, trim, ...at(0.39, 0.285, -1.99))
    for (let i = 0; i < 4; i++) box(0.026, 0.11, 0.21, trim, ...at(0.09 + i * 0.102, 0.235, -1.99))
    for (const z of [-1.28, 1.21]) {
      const arch = new T.TorusGeometry(0.426, 0.058, 6, 24, Math.PI).rotateY(Math.PI / 2)
      add(arch, black, ...at(0.987, 0.387, z))
      box(0.29, 0.31, 0.04, black, ...at(0.92, 0.304, z - 0.403))
      box(0.291, 0.045, 0.042, red, ...at(0.92, 0.15, z - 0.403))
      const hub = new T.Group(),
        rim = new T.Group()
      root.add(hub)
      hub.position.set(...at(0.94, 0.38, z))
      hub.add(rim)
      wheels.push({ hub, rim, dir, front: z > 0 })
      const side = dir * 0.149
      mesh(
        rim,
        new T.CylinderGeometry(0.379, 0.379, 0.29, 28).rotateZ(Math.PI / 2),
        new T.MeshStandardMaterial({ color: 0x151617 }),
      )
      const metal = new T.MeshStandardMaterial({ color: 0xe9b860, metalness: 0.48, roughness: 0.36 })
      mesh(rim, new T.TorusGeometry(0.236, 0.027, 6, 24).rotateY(Math.PI / 2), metal, side)
      const spokes = []
      for (let a = 0; a < 10; a++)
        spokes.push(new T.BoxGeometry(0.02, 0.23, 0.036).translate(side, 0.115, 0).rotateX((a * Math.PI) / 5))
      mesh(rim, mergeGeometries(spokes), metal)
    }
  }
  const skin = mesh(
    shell,
    mergeGeometries(parts),
    new T.MeshStandardMaterial({ vertexColors: true, side: T.DoubleSide, roughness: 0.42, metalness: 0.22 }),
  )
  skin.castShadow = true
  const lights = new T.MeshBasicMaterial({ color: 0xe6190e })
  for (const d of [-1, 1]) {
    mesh(shell, new T.BoxGeometry(0.445, 0.076, 0.065), lights, 0.61 * d, 0.824, -2.052)
    mesh(shell, new T.BoxGeometry(0.075, 0.149, 0.052), lights, 0.799 * d, 0.789, -2.048)
  }
  function decal(text, x, y, z, w, h, bg, fg, angle = 0) {
    const c = document.createElement('canvas')
    c.width = 512
    c.height = 128
    const ctx = c.getContext('2d')
    ctx.fillStyle = bg
    ctx.fillRect(0, 0, 512, 128)
    ctx.fillStyle = fg
    ctx.font = 'italic 1000 91px sans-serif'
    ctx.textAlign = 'center'
    ctx.textBaseline = 'middle'
    ctx.fillText(text, 256, 69, 485)
    const map = new T.CanvasTexture(c)
    map.colorSpace = T.SRGBColorSpace
    map.anisotropy = 4
    const m = mesh(shell, new T.PlaneGeometry(w, h), new T.MeshBasicMaterial({ map, transparent: true }), x, y, z)
    m.rotation.set(angle, Math.PI, 0, 'YXZ')
  }
  decal('SA • 017', 0, 0.553, -2.011, 0.54, 0.128, '#ffe07d', '#121725')
  decal('17    /    VUK SPORT', 0, 1.335, -1.52, 1.22, 0.164, '#141a22', '#fff6ce', -0.752)
  for (const dir of [-1, 1]) {
    box(0.45, 0.034, 0.018, gold, 0.526 * dir, 0.713, -2.015)
    box(0.43, 0.025, 0.02, white, 0.526 * dir, 0.657, -2.01)
    box(0.132, 0.093, 0.047, black, 0.66 * dir, 0.422, -2.01)
    box(0.048, 0.038, 0.057, red, 0.66 * dir, 0.422, -2.026)
    box(0.039, 0.48, 0.053, trim, 0.84 * dir, 0.66, -1.92, 0.1)
  }
  box(1.43, 0.04, 0.05, black, 0, 0.389, -2.01)
  box(0.084, 0.058, 0.06, red, 0.36, 0.33, -2.06)
  decal('R A L L Y', 0, 0.836, -2.04, 0.55, 0.084, '#111522', '#eef3ff')
  const shadowCanvas = document.createElement('canvas')
  shadowCanvas.width = shadowCanvas.height = 128
  const brush = shadowCanvas.getContext('2d'),
    fade = brush.createRadialGradient(64, 64, 5, 64, 64, 64)
  fade.addColorStop(0, '#000e')
  fade.addColorStop(0.63, '#0009')
  fade.addColorStop(1, '#0000')
  brush.fillStyle = fade
  brush.fillRect(0, 0, 128, 128)
  mesh(
    root,
    new T.PlaneGeometry(3.55, 6).rotateX(-Math.PI / 2),
    new T.MeshBasicMaterial({ map: new T.CanvasTexture(shadowCanvas), transparent: true, depthWrite: false }),
    0,
    0.043,
    0,
  )
  const lit = shell.children.filter((o) => o !== skin)
  return {
    root,
    // Ego-Sicht: Karosserie unsichtbar, wirft aber weiter ihren Schatten auf die Straße
    ghost(on) {
      if (skin.material.colorWrite === !on) return
      skin.material.needsUpdate = true
      skin.material.colorWrite = !on
      skin.material.depthWrite = !on
      for (const o of lit) o.visible = !on
    },
    update(p, i) {
      shell.rotation.z = p.roll
      shell.rotation.x = p.pitch
      lights.color.set(i.throttle < 0 || i.fire || i.brake ? 0xff6544 : 0xac1008)
      for (const { hub, rim, dir, front } of wheels) {
        hub.rotation.y = front ? p.steer : 0
        hub.position.y =
          0.38 + Math.sin(p.travel * 2.7 + dir + (front ? 1 : 0)) * 0.012 * Math.min(1, Math.abs(p.v) / 12)
        rim.rotation.x = !front && (i.fire || i.brake) ? 0 : p.travel / 0.379
      }
    },
  }
}
