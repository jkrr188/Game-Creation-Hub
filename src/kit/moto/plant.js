import * as T from 'three/webgpu'
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'

// One vertex-coloured mesh per rigid assembly. Local +Z points forward.
const paint = 0xe9910b,
  edge = 0xffbd32,
  frame = 0x23282b,
  iron = 0x48494a,
  rubber = 0x171719,
  chrome = 0xb9c2c2,
  glass = 0x25465a
const V = (...v) => new T.Vector3(...v)
export function machine(root, type) {
  const truck = type === 4,
    dig = type === 2
  const batches = new Map(),
    wheels = []
  function group(parent, x = 0, y = 0, z = 0) {
    const g = new T.Group()
    g.position.set(x, y, z)
    parent.add(g)
    return g
  }
  const assembly = group(root),
    body = group(assembly),
    deck = group(body)
  function part(parent, geo, x, y, z, c, rx = 0, ry = 0, rz = 0) {
    if (geo.index) {
      const old = geo
      geo = old.toNonIndexed()
      old.dispose()
    }
    geo.rotateX(rx)
    geo.rotateY(ry)
    geo.rotateZ(rz)
    geo.translate(x, y, z)
    const pos = geo.attributes.position,
      arr = new Float32Array(pos.count * 3),
      color = new T.Color(c)
    for (let i = 0; i < pos.count; i++) {
      const shade = 0.78 + 0.22 * Math.max(-1, Math.min(1, pos.getY(i) * 0.78)) + 0.06 * Math.sin(pos.getZ(i) * 21)
      color
        .clone()
        .multiplyScalar(shade)
        .toArray(arr, 3 * i)
    }
    geo.setAttribute('color', new T.BufferAttribute(arr, 3))
    if (!batches.has(parent)) batches.set(parent, [])
    batches.get(parent).push(geo)
  }
  function box(g, x, y, z, w, h, d, c = paint, round = 0, rx = 0, ry = 0, rz = 0) {
    part(g, round ? new RoundedBoxGeometry(w, h, d, 1, round) : new T.BoxGeometry(w, h, d), x, y, z, c, rx, ry, rz)
  }
  function cyl(g, x, y, z, r, len, c, vertical = false, n = 16) {
    part(g, new T.CylinderGeometry(r, r, len, n), x, y, z, c, 0, 0, vertical ? 0 : Math.PI / 2)
  }
  function beam(g, a, b, w, c) {
    const start = V(...a),
      end = V(...b),
      dir = end.clone().sub(start),
      mid = start.lerp(end, 0.5)
    const geo = new T.CylinderGeometry(w, w, dir.length(), 8)
    geo.applyQuaternion(new T.Quaternion().setFromUnitVectors(V(0, 1, 0), dir.normalize()))
    part(g, geo, mid.x, mid.y, mid.z, c)
  }
  function hydraulic(g, a, b) {
    beam(g, a, b, 0.065, chrome)
    beam(
      g,
      a,
      a.map((v, i) => v + (b[i] - v) * 0.6),
      0.105,
      frame,
    )
  }
  function plate(g, x, w, profile, c) {
    const path = new T.Shape(profile.map(([z, y]) => new T.Vector2(-z, y)))
    const geo = new T.ExtrudeGeometry(path, { depth: w, bevelEnabled: false })
    part(g, geo, x - w / 2, 0, 0, c, 0, Math.PI / 2)
  }
  function cab(x, y, z, w) {
    const g = group(deck, x, y, z)
    for (const s of [-1, 1]) {
      box(g, s * w * 0.42, 1.88, 0.18, 0.04, 0.055, 1.22, iron)
      box(g, s * w * 0.34, 1.66, -0.76, 0.18, 0.073, 0.055, 0xe94821)
      box(g, s * (w / 2 + 0.033), 0.34, 0, 0.03, 0.095, 1.25, frame)
      for (let j = 0; j < 5; j++)
        box(g, s * (w / 2 + 0.051), 0.34, -0.32 + j * 0.145, 0.01, 0.093, 0.063, edge, 0, -0.35)
    }
    box(g, 0, 0.86, 0, w, 1.72, 1.48, frame, 0.09)
    box(g, 0, 1.78, 0, w + 0.18, 0.16, 1.72, edge, 0.06)
    box(g, 0, 1.02, 0, w + 0.035, 1.14, 1.5, glass, 0.04)
    for (const s of [-1, 1]) {
      for (const j of [-0.69, 0.23, 0.69]) box(g, (s * w) / 2, 1.02, j, 0.074, 1.25, 0.066, frame)
      box(g, (s * w) / 2, 1.03, 0, 0.055, 0.049, 1.46, iron)
      box(g, s * (w / 2 + 0.065), 0.74, -0.45, 0.04, 0.055, 0.22, chrome)
      beam(g, [(s * w) / 2, 1.57, 0.48], [s * (w / 2 + 0.28), 1.54, 0.69], 0.026, frame)
      box(g, s * (w / 2 + 0.28), 1.42, 0.69, 0.14, 0.3, 0.06, frame, 0.025)
      box(g, s * w * 0.33, 1.78, 0.86, 0.22, 0.11, 0.08, 0xfff6dc)
    }
    beam(g, [-0.3, 0.48, 0.77], [0.18, 1.19, 0.77], 0.019, frame)
    cyl(g, 0.22, 1.93, -0.42, 0.085, 0.17, 0xff5900, true)
  }
  box(body, 0, 0.84, 0, 2.1, 0.52, truck ? 5.5 : 3.65, frame, 0.1)
  for (const s of [-1, 1]) {
    if (truck) {
      for (const z of [-2, -0.54, 1.95]) {
        const wheel = group(body, 1.19 * s, 0.69, z)
        wheels.push(wheel)
        cyl(wheel, 0, 0, 0, 0.66, 0.55, rubber, false, 28)
        cyl(wheel, s * 0.26, 0, 0, 0.447, 0.1, iron)
        cyl(wheel, s * 0.3, 0, 0, 0.355, 0.11, paint)
        cyl(wheel, s * 0.37, 0, 0, 0.165, 0.11, frame)
        for (let j = 0; j < 20; j++) {
          const a = (j * Math.PI) / 10
          box(wheel, 0, 0.65 * Math.cos(a), 0.65 * Math.sin(a), 0.58, 0.089, 0.13, frame, 0, a, j % 2 ? 0.18 : -0.18)
          if (j % 2) cyl(wheel, 0.37 * s, 0.25 * Math.cos(a), 0.25 * Math.sin(a), 0.026, 0.05, chrome, false, 6)
        }
      }
    } else {
      const x = 1.05 * s
      box(body, x, 0.55, 0, 0.64, 0.91, 3.04, rubber, 0.085)
      for (const z of [-1.52, 1.52]) {
        cyl(body, x, 0.54, z, 0.49, 0.63, frame)
        cyl(body, x + s * 0.3, 0.54, z, 0.36, 0.1, iron)
        cyl(body, x + s * 0.34, 0.54, z, 0.21, 0.11, paint)
        for (let i = 0; i < 8; i++)
          cyl(
            body,
            x + s * 0.36,
            0.54 + 0.29 * Math.sin((i * Math.PI) / 4),
            z + 0.29 * Math.cos((i * Math.PI) / 4),
            0.038,
            0.05,
            rubber,
            false,
            6,
          )
      }
      for (let i = -2; i <= 2; i++) cyl(body, x + s * 0.26, 0.39, i * 0.45, 0.195, 0.16, iron)
    }
  }
  const tool = group(deck),
    bucket = group(tool)
  // One moving instance buffer for both belts, including the curved returns.
  let tread = null
  if (!truck) {
    const chain = new T.InstancedMesh(
      new T.BoxGeometry(0.76, 0.11, 0.15),
      new T.MeshStandardMaterial({ color: 0x493f36, metalness: 0.48, roughness: 0.72 }),
      104,
    )
    body.add(chain)
    chain.castShadow = true
    const jig = new T.Object3D(),
      phase = [0, 0],
      arc = Math.PI * 0.49,
      loop = 6.08 + 2 * arc
    tread = (travel, turn) => {
      for (let side = 0; side < 2; side++) {
        const s = side ? 1 : -1
        phase[side] = (phase[side] + travel - s * turn * 1.05 + loop) % loop
        for (let j = 0; j < 52; j++) {
          const t = (phase[side] + (loop * j) / 52) % loop
          let a = 0,
            z,
            y
          if (t < 3.04) {
            z = t - 1.52
            y = 1.03
          } else if (t < 3.04 + arc) {
            a = (t - 3.04) / 0.49
            z = 1.52 + 0.49 * Math.sin(a)
            y = 0.54 + 0.49 * Math.cos(a)
          } else if (t < 6.08 + arc) {
            z = 4.56 + arc - t
            y = 0.05
          } else {
            a = Math.PI + (t - 6.08 - arc) / 0.49
            z = -1.52 + 0.49 * Math.sin(a)
            y = 0.54 + 0.49 * Math.cos(a)
          }
          jig.position.set(s * 1.05, y, z)
          jig.rotation.x = a
          jig.updateMatrix()
          chain.setMatrixAt(side * 52 + j, jig.matrix)
        }
      }
      chain.instanceMatrix.needsUpdate = true
    }
    tread(0, 0)
  }
  const stick = group(tool, 0, 3.06, 2.93),
    forearm = group(stick, 0, -3.06, -2.93)
  let load
  if (dig) {
    cyl(body, 0, 1.15, 0, 0.92, 0.28, iron, true)
    box(deck, 0, 1.42, -0.22, 2.76, 0.36, 3.95, frame, 0.14)
    box(deck, 0, 1.95, -1.34, 2.72, 1.03, 1.8, paint, 0.22)
    box(deck, 0, 2, -2.208, 2.36, 0.44, 0.12, frame, 0.06)
    cab(0.74, 1.49, 0.62, 1.08)
    box(deck, -0.85, 1.86, 0.19, 0.86, 0.75, 1.54, paint, 0.08)
    cyl(deck, -0.72, 2.48, -1.16, 0.145, 0.09, frame, true)
    for (let i = 0; i < 9; i++) box(deck, 0, 2.474, -1.84 + i * 0.12, 0.91, 0.023, 0.058, iron)
    for (const s of [-1, 1]) {
      box(deck, s * 0.97, 1.99, -2.277, 0.31, 0.14, 0.026, 0xb51914)
      box(deck, s * 0.98, 2.014, -2.294, 0.245, 0.031, 0.012, 0xff7844)
      box(deck, s * 0.94, 1.53, -2.206, 0.62, 0.084, 0.032, 0xf5dfbd)
      box(tool, s * 0.213, 2.97, 2.19, 0.022, 0.205, 1.11, frame, 0, -0.315)
      for (let j = 0; j < 3; j++)
        box(tool, s * 0.23, 2.87 + j * 0.036, 1.88 + j * 0.113, 0.017, 0.19, 0.052, edge, 0, -0.62)
      const curve = new T.CatmullRomCurve3([
        V(s * 0.24, 0.25, 0.27),
        V(s * 0.244, 1.65, 0.91),
        V(s * 0.242, 2.65, 1.39),
        V(s * 0.233, 3.08, 2.74),
        V(s * 0.24, 3.54, 2.99),
      ])
      part(tool, new T.TubeGeometry(curve, 22, 0.031, 6, false), 0, 0, 0, rubber)
      for (const [y, z] of [
        [2.44, 1.28],
        [3.06, 2.93],
      ])
        cyl(tool, s * 0.404, y, z, 0.077, 0.045, chrome, false, 6)
    }
    tool.position.set(-0.19, 1.57, 0.56)
    plate(
      tool,
      0,
      0.42,
      [
        [-0.38, 0],
        [0.22, -0.23],
        [1.44, 2.07],
        [3, 2.82],
        [3.08, 3.29],
        [1.16, 2.78],
      ],
      paint,
    )
    plate(
      forearm,
      0,
      0.32,
      [
        [2.71, 3.77],
        [3.09, 3.85],
        [4.12, -0.55],
        [3.72, -0.74],
        [2.76, 2.63],
      ],
      edge,
    )
    for (const s of [-1, 1]) {
      hydraulic(tool, [s * 0.34, 0.02, 0.67], [s * 0.34, 2.44, 1.28])
      beam(tool, [s * 0.14, 2.88, 1.18], [s * 0.14, 3.36, 2.77], 0.038, frame)
    }
    hydraulic(tool, [0, 3, 1.18], [0, 3.74, 2.93])
    hydraulic(forearm, [0, 2.65, 3.29], [0, -0.61, 4.27])
    for (const [z, y] of [
      [0, 0],
      [1.28, 2.44],
      [2.93, 3.06],
      [3.9, -0.6],
    ])
      cyl(tool, 0, y, z, 0.135, 0.78, iron)
    forearm.add(bucket)
    bucket.position.set(0, -0.6, 3.9)
    const profile = [
      [-0.94, -0.87],
      [0.31, -0.82],
      [0.55, -0.39],
      [0.45, 0.14],
      [-0.12, 0.15],
    ]
    for (const s of [-1, 1]) plate(bucket, s * 0.65, 0.095, profile, iron)
    box(bucket, 0, -0.8, -0.25, 1.34, 0.14, 1.31, iron)
    box(bucket, 0, -0.32, 0.37, 1.3, 1, 0.15, frame, 0, 0.11)
    for (let j = -2; j <= 2; j++) box(bucket, j * 0.28, -0.85, -0.99, 0.13, 0.12, 0.43, chrome)
    load = group(bucket, 0, -0.73, -0.17)
  } else if (truck) {
    cab(0, 1.4, 1.6, 1.75)
    box(deck, 0, 1.6, 2.51, 2.56, 0.95, 0.98, paint, 0.14)
    box(deck, 0, 0.91, 2.99, 2.86, 0.31, 0.25, iron, 0.05)
    tool.position.set(0, 1.38, -2.86)
    box(tool, 0, 0, 1.84, 2.99, 0.17, 3.88, iron)
    box(tool, 0, 0.78, 3.69, 2.96, 1.66, 0.15)
    for (const s of [-1, 1]) {
      plate(
        tool,
        s * 1.41,
        0.14,
        [
          [-0.2, 0],
          [-0.43, 0.88],
          [0.12, 1.39],
          [3.84, 1.39],
          [3.6, 0],
        ],
        paint,
      )
      box(tool, s * 1.44, 1.39, 1.96, 0.21, 0.14, 3.88, edge)
      for (let i = 0; i < 6; i++) box(tool, s * 1.5, 0.71, 0.12 + i * 0.65, 0.12, 1.33, 0.115, edge, 0, 0.18)
    }
    load = group(tool, 0, 0.05, 1.81)
  } else {
    cab(0, 1.51, -0.67, 1.64)
    box(deck, 0, 1.58, -1.59, 2.53, 0.84, 0.83, paint, 0.1)
    box(deck, 0, 1.76, 1, 1.78, 1.22, 1.99, paint, 0.11)
    box(deck, 0, 1.75, 2, 1.42, 0.96, 0.08, frame)
    for (let j = -6; j <= 6; j++) box(deck, j * 0.1, 1.75, 2.05, 0.038, 0.84, 0.055, iron)
    for (const s of [-1, 1]) {
      hydraulic(tool, [s * 0.88, 1.97, 1.47], [s * 1.48, 0.76, 2.77])
      box(tool, s * 1.46, 0.56, 1.55, 0.21, 0.24, 2.58, iron)
      plate(
        tool,
        s * 1.92,
        0.1,
        [
          [2.64, 0.1],
          [3.25, 0.1],
          [2.98, 0.66],
          [3.13, 1.5],
          [2.73, 1.5],
        ],
        paint,
      )
    }
    for (let j = 0; j < 8; j++)
      box(tool, 0, 0.2 + j * 0.18, 2.87 + 0.02 * (j - 4) ** 2, 3.82, 0.21, 0.13, edge, 0, (j - 4) * 0.19)
    box(tool, 0, 0.105, 3.19, 3.98, 0.18, 0.23, chrome)
  }
  if (load) {
    const heap = new T.SphereGeometry(1, 22, 12)
    const pos = heap.attributes.position
    for (let j = 0; j < pos.count; j++) {
      const x = pos.getX(j),
        z = pos.getZ(j)
      pos.setY(j, pos.getY(j) * (0.56 + 0.06 * Math.sin(x * 15) * Math.cos(z * 11)) + 0.13 * Math.cos(z * 3))
    }
    heap.computeVertexNormals()
    part(load, heap, 0, 0.59, 0, 0x633f27)
    load.scale.set(truck ? 1.38 : 0.61, truck ? 1.25 : 0.01, truck ? 1.81 : 0.55)
  }
  for (const s of [-1, 1]) {
    const z = truck ? 2.45 : -1.45
    for (let j = 0; j < 9; j++)
      box(deck, s * (truck ? 1.27 : dig ? 1.36 : 1.26), 1.93, z + (j - 4) * 0.073, 0.04, 0.36, 0.038, frame)
    box(deck, s * 1.05, 1.59, truck ? 3 : -2.06, 0.32, 0.14, 0.075, truck ? 0xfff7ce : 0xf32e12)
    for (let i = 0; i < 3; i++) box(deck, s * 1.17, 1.23 + i * 0.18, truck ? 0.72 : 0.06, 0.62, 0.055, 0.31, iron)
  }
  cyl(deck, -0.89, 2.42, truck ? 0.78 : -1.39, 0.082, 1.51, iron, true)
  cyl(deck, -0.89, 3.17, truck ? 0.78 : -1.39, 0.115, 0.14, frame, true)
  const proxy = group(assembly)
  box(proxy, 0, 0.6, 0, 2.7, 1.1, truck ? 5.5 : 3.8, frame)
  box(proxy, 0, 1.55, 0, 2.6, 1.1, truck ? 5 : 3.6)
  box(proxy, 0, 2.42, truck ? 1.6 : -0.6, 1.64, 1.38, 1.7, glass)
  if (dig) {
    box(proxy, 0, 3.2, 1.7, 0.45, 0.5, 4, paint, 0, -0.8)
    box(proxy, 0, 2.6, 3.7, 0.4, 0.4, 4, paint, 0, 1.27)
  }
  if (truck) box(proxy, 0, 2, -1, 2.9, 1.4, 3.8)
  if (!truck && !dig) box(proxy, 0, 0.75, 2.7, 3.9, 1.4, 0.4)
  const shade = new T.PlaneGeometry(4.3, truck ? 7.2 : 5.7, 12, 16)
  const alphas = []
  for (let i = 0; i < shade.attributes.position.count; i++) {
    const uv = shade.attributes.uv
    const r = Math.hypot((uv.getX(i) - 0.5) * 2, (uv.getY(i) - 0.5) * 2)
    alphas.push(0.04, 0.023, 0.013, 0.68 * T.MathUtils.smoothstep(1 - r, 0, 0.52))
  }
  shade.setAttribute('color', new T.Float32BufferAttribute(alphas, 4))
  const contact = new T.Mesh(
    shade,
    new T.MeshBasicMaterial({ transparent: true, vertexColors: true, depthWrite: false }),
  )
  contact.rotation.x = -Math.PI / 2
  contact.position.y = 0.12
  assembly.add(contact)
  // Shared micro-scratches and earth flecks. Vertex tint supplies the panel colours.
  let state = 71
  const rand = () => (state = (Math.imul(state, 1664525) + 1013904223) >>> 0) / 4294967296
  const data = new Uint8Array(256 * 256 * 4)
  for (let i = 0; i < 65536; i++) {
    const dirt = rand() < 0.035 ? rand() * 0.45 : 0
    const v = 235 + rand() * 20
    data.set([v - 105 * dirt, v - 154 * dirt, v - 210 * dirt, 255], i * 4)
  }
  for (let k = 0; k < 220; k++) {
    const x = (rand() * 235) | 0,
      y = (rand() * 255) | 0
    for (let j = 0; j < rand() * 18; j++) data.set([140, 134, 123, 255], 4 * (256 * y + x + j))
  }
  const wear = new T.DataTexture(data, 256, 256)
  wear.wrapS = wear.wrapT = T.RepeatWrapping
  wear.generateMipmaps = true
  wear.minFilter = T.LinearMipmapLinearFilter
  wear.magFilter = T.LinearFilter
  wear.needsUpdate = true
  for (const [g, list] of batches) {
    const geo = mergeGeometries(list, false)
    for (const item of list) item.dispose()
    const m = new T.Mesh(
      geo,
      new T.MeshStandardMaterial({ map: wear, vertexColors: true, metalness: 0.28, roughness: 0.52 }),
    )
    m.userData.mxPlant = true
    m.castShadow = m.receiveShadow = true
    g.add(m)
  }
  return { wear, stick, tread, body: assembly, detail: body, proxy, deck, tool, wheels, bucketMesh: bucket, load }
}
