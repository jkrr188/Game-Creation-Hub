import { spruce } from './moto/gear.js'
import * as T from 'three/webgpu'
import { applyStyle } from './styles.js'
import { course, drive } from './trail-math.js'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'

function vehicle(bike) {
  const parts = [],
    dark = 0x17202b,
    paint = bike ? 0xff5320 : 0xe32a19,
    white = 0xfbf5e8
  function add(geo, col, x, y, z, rz = 0) {
    geo.rotateZ(rz).translate(x, y, z)
    const color = new T.Color(col),
      rgb = []
    for (let j = 0; j < geo.attributes.position.count; j++) rgb.push(...color.toArray())
    geo.setAttribute('color', new T.Float32BufferAttribute(rgb, 3))
    parts.push(geo.index ? geo.toNonIndexed() : geo)
  }
  function box(w, h, l, col, x, y, z) {
    add(new T.BoxGeometry(w, h, l), col, x, y, z)
  }
  function bar(a, b, width, col) {
    const v = new T.Vector3(...a),
      d = new T.Vector3(...b).sub(v)
    const geo = new T.CylinderGeometry(width, width, d.length(), 8)
    v.addScaledVector(d, 0.5)
    geo.applyQuaternion(new T.Quaternion().setFromUnitVectors(new T.Vector3(0, 1, 0), d.normalize()))
    add(geo, col, ...v.toArray())
  }
  for (const z of [-1, 1])
    for (const x of bike ? [0] : [-0.86, 0.86]) {
      const pos = [x, 0.37, z * (bike ? 0.65 : 1.24)]
      add(new T.TorusGeometry(bike ? 0.33 : 0.25, bike ? 0.045 : 0.125, 9, 32).rotateY(Math.PI / 2), dark, ...pos)
      if (bike)
        for (let n = 0; n < 12; n++)
          bar(pos, [0, 0.37 + 0.33 * Math.sin(n * 0.524), pos[2] + 0.33 * Math.cos(n * 0.524)], 0.005, 0xaac0ca)
      else add(new T.CylinderGeometry(0.21, 0.21, 0.28, 14), 0xd6ac61, ...pos, Math.PI / 2)
    }
  if (bike) {
    const a = [0, 0.37, -0.65],
      b = [0, 0.37, 0],
      c = [0, 0.86, -0.2],
      d = [0, 1, 0.43]
    for (const [u, v] of [
      [a, b],
      [a, c],
      [b, c],
      [c, d],
      [b, d],
      [d, [0, 0.37, 0.65]],
    ])
      bar(u, v, 0.035, 0x33ccb8)
    bar([-0.4, 1.08, 0.42], [0.4, 1.08, 0.42], 0.022, dark)
    for (const s of [-1, 1]) {
      const knee = [s * 0.17, 0.73, 0.11 + s * 0.1],
        elbow = [s * 0.37, 1.15, 0.06]
      bar([s * 0.14, 0.4, s * 0.16], knee, 0.071, dark)
      bar(knee, [0, 1, -0.28], 0.105, dark)
      bar([0, 1.39, 0.06], elbow, 0.083, paint)
      bar(elbow, [s * 0.34, 1.08, 0.42], 0.06, dark)
    }
    bar([0, 1, -0.28], [0, 1.4, 0.05], 0.21, paint)
    box(0.27, 0.29, 0.12, dark, 0, 1.27, -0.28)
    add(new T.SphereGeometry(0.19, 16, 12), white, 0, 1.61, 0.14)
    box(0.39, 0.073, 0.3, dark, 0, 1.63, 0.18)
    box(0.33, 0.04, 0.32, paint, 0, 1.73, 0.27)
  } else {
    box(1.86, 0.59, 3.98, paint, 0, 0.68, 0)
    box(1.94, 0.17, 4.08, dark, 0, 0.41, 0)
    box(1.62, 0.52, 1.99, dark, 0, 1.2, -0.18)
    box(1.71, 0.09, 2.1, white, 0, 1.48, -0.18)
    box(2.04, 0.08, 0.42, dark, 0, 1.34, -1.81)
    box(0.52, 0.17, 0.04, white, 0, 0.68, -2)
    for (const s of [-1, 1]) {
      box(0.065, 0.48, 0.12, dark, s * 0.58, 1.1, -1.8)
      box(0.47, 0.16, 0.08, 0xff421f, s * 0.64, 0.8, -1.99)
      box(0.08, 0.51, 0.31, white, s * 0.81, 1.2, -0.22)
      box(0.2, 0.15, 0.25, dark, s * 0.98, 1.14, 0.73)
      for (const z of [-1.25, 1.25]) box(0.25, 0.18, 0.96, white, s * 0.9, 0.84, z)
      bar([s * 0.65, 1.43, -1.19], [-s * 0.65, 0.98, -1.19], 0.029, 0xa6b3be)
    }
  }
  const mesh = new T.Mesh(mergeGeometries(parts), new T.MeshStandardMaterial({ vertexColors: true, roughness: 0.65 }))
  mesh.castShadow = true
  return mesh
}
export function runTrail({ scene, camera, renderer, spec, hud, audio }) {
  const ctx = { scene, renderer, lights: [] },
    r = spec.route,
    c = course(spec),
    root = new T.Group(),
    body = vehicle(r.bike)
  const g = { paused: false, over: false, score: 0, fx: { timeScale: () => 1 } }
  const p = { s: 0, y: c.y(0), v: 0, vy: 0, side: 0, lane: 0, time: 0, gate: 100, points: 0, flight: 0 }
  let style = spec.style,
    quality = spec.quality,
    cam = 'chase',
    input = {}
  const refresh = () => applyStyle(ctx, style, quality)
  function landscape() {
    const rows = [],
      colors = [],
      indices = [],
      w = r.width
    const palette = [
      0x455b38, 0x718246, 0x817558, 0xd5ab76, 0xa8754d, 0xb98559, 0xa8754d, 0xd5ab76, 0x817558, 0x718246, 0x455b38,
    ]
    const trees = [],
      flags = [],
      posts = []
    for (let s = -30; s <= r.length + 60; s++) {
      const x = c.x(s),
        y = c.y(s),
        start = rows.length / 3
      const offsets = [-110, -13, -w - 0.6, -w, -w * 0.75, 0, w * 0.75, w, w + 0.6, 13, 110]
      offsets.forEach((v, j) => {
        const h =
          Math.abs(v) > 10 ? (Math.abs(v) - 9) * (0.35 + 0.24 * Math.sin(s * 0.062 + v) + 0.09 * Math.sin(s * 0.17)) : 0
        rows.push(x + v, y + h, s)
        colors.push(...new T.Color(palette[j]).multiplyScalar(0.92 + 0.08 * Math.sin(772 * s + j)).toArray())
        if (j && start) {
          let a = start + j
          indices.push(a - 12, a - 1, a, a - 12, a, a - 11)
        }
      })
      for (const sign of [-1, 1]) {
        if (s % 3 === 0) {
          const n = Math.sin(s * 748 + sign * 7),
            v = sign * (w + 5 + n * 2.7)
          trees.push([x + v, y + 2, s, 5 + n * 2])
        }
        if (s % 12 === 0) posts.push([x + sign * (w + 0.36), y + 0.45, s])
        if (s > 0 && s % 100 === 0 && s <= r.length)
          flags.push([x + Math.sin(s) * w * 0.4 + sign * w * 0.62, y + 1.25, s])
      }
    }
    const geo = new T.BufferGeometry()
    geo.setAttribute('position', new T.Float32BufferAttribute(rows, 3))
    geo.setAttribute('color', new T.Float32BufferAttribute(colors, 3))
    geo.setIndex(indices)
    geo.computeVertexNormals()
    const ground = new T.Mesh(geo, new T.MeshStandardMaterial({ vertexColors: true }))
    ground.receiveShadow = true
    root.add(ground)
    function batch(items, shape, col) {
      const m = new T.InstancedMesh(shape, new T.MeshStandardMaterial({ color: col }), items.length)
      items.forEach(([x, y, z, h = 1], i) =>
        m.setMatrixAt(i, new T.Matrix4().makeScale(Math.sqrt(h), h, Math.sqrt(h)).setPosition(x, y, z)),
      )
      root.add(m)
    }
    for (let j = 0; j < trees.length; j += 96) {
      const chunk = trees.slice(j, j + 96)
      batch(chunk, spruce().scale(0.48, 0.16, 0.48).translate(0, -0.4, 0), 0x255039)
      batch(chunk, new T.CylinderGeometry(0.05, 0.085, 1, 6), 0x543a2b)
    }
    batch(flags, new T.BoxGeometry(0.24, 2.5, 0.18), 0xff4900)
    batch(posts, new T.BoxGeometry(0.14, 0.9, 0.13), 0xfdf4de)
  }
  function render() {
    const { s, lane, y, side, v } = p,
      x = c.x(s) + lane,
      h = c.heading(s)
    body.position.set(x, y, s)
    body.rotation.set(
      -Math.atan(p.air ? p.vy / Math.max(7, v) : c.slope(s)),
      h + side * 0.041,
      r.bike ? side * -0.062 : side * 0.009,
      'YXZ',
    )
    const d = r.bike ? 4.7 : 8
    camera.position.set(x - Math.sin(h) * d, y + (cam === 'topdown' ? 15 : d * 0.47), s - Math.cos(h) * d)
    camera.lookAt(c.x(s + 6) + lane * 0.65, c.y(s + 6) + 1.1 + Math.max(0, y - c.y(s)) * 0.6, s + 6)
    ctx.sun.position.copy(body.position).add(ctx.sunOff)
    ctx.sun.target.position.copy(body.position)
    const turn = c.heading(s + 30) - c.heading(s + 9)
    hud.update({
      ammo: [],
      score: g.score,
      speed: v * 3.6,
      cam,
      info:
        Math.floor(s) +
        ' / ' +
        r.length +
        ' m · ' +
        p.time.toFixed(1) +
        ' s · ' +
        (p.air ? 'AIR' : Math.abs(turn) < 0.16 ? 'Gerade' : turn > 0 ? 'Links' : 'Rechts'),
    })
  }
  return {
    g,
    init(saved) {
      if (saved?.ride) Object.assign(p, saved.ride)
      scene.add(root)
      root.add(body)
      landscape()
      refresh()
      render()
    },
    setInput(i) {
      input = i
      if (i.camNext) cam = cam === 'chase' ? 'topdown' : 'chase'
    },
    step(dt) {
      if (g.paused || g.over) return
      const note = drive(p, input, r, c, dt)
      if (!r.bike) audio.engine(p.v, input.throttle || 0)
      if (note) audio.play(note.startsWith('Tor ·') ? 'pickup' : 'beep')
      if (note) hud.toast(note, 950)
      g.score = Math.floor(p.points)
      if (p.s >= r.length) {
        g.over = true
        let best = p.time
        try {
          const id = 'trail:' + spec.slug + JSON.stringify([spec.world.seed, r])
          best = Math.min(Number(localStorage.getItem(id)) || Infinity, p.time)
          localStorage.setItem(id, best)
        } catch {}
        hud.gameOver(g.score, 0, {
          title: 'Ziel erreicht',
          text: p.time.toFixed(2) + ' s · Bestzeit ' + best.toFixed(2) + ' s · ' + g.score + ' Punkte',
        })
      }
    },
    render,
    state: () => ({ ride: { ...p }, player: { p: body.position.toArray() } }),
    player: () => body,
    get cameras() {
      return spec.camera
    },
    get camera() {
      return cam
    },
    get style() {
      return style
    },
    get quality() {
      return quality
    },
    setCamera(v) {
      cam = v
    },
    setStyle(v) {
      style = v
      refresh()
    },
    setQuality(v) {
      quality = v
      refresh()
    },
    dispose() {
      scene.remove(root, ...ctx.lights)
      for (const l of ctx.lights) l.dispose?.()
      root.traverse((o) => {
        o.geometry?.dispose()
        o.material?.dispose()
        o.dispose?.()
      })
    },
  }
}
