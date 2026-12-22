import { detailRange, groundDetail, tussock, vergeMaterial } from './alpine.js'
import { spruce } from './moto/gear.js'
import * as T from 'three/webgpu'
import { applyStyle } from './styles.js'
import { course, drive } from './trail-math.js'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'
import { ergebnis, fehlerListe } from './ergebnis.js'
import { kurz, rekordeFuer } from './rekorde.js'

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
    // Contoured back protector, harness, knee cups, gloves and fork stanchions.
    add(new T.SphereGeometry(1, 14, 10).scale(0.162, 0.224, 0.082).rotateX(0.63), dark, 0, 1.26, -0.285)
    for (let i = 0; i < 5; i++) box(0.19 - 0.012 * i, 0.025, 0.038, 0x596777, 0, 1.17 + i * 0.043, -0.402 + i * 0.03)
    for (const s of [-1, 1]) {
      bar([0.13 * s, 1.12, -0.32], [0.175 * s, 1.42, -0.082], 0.023, 0xb64520)
      add(new T.SphereGeometry(0.089, 10, 8), 0x384554, s * 0.17, 0.73, 0.11 + s * 0.1)
      box(0.117, 0.09, 0.24, 0x303743, s * 0.14, 0.4, s * 0.16)
      box(0.127, 0.025, 0.247, 0xbebdbc, s * 0.14, 0.35, s * 0.16)
      add(new T.SphereGeometry(0.069, 10, 8), dark, s * 0.34, 1.08, 0.42)
      bar([0.069 * s, 0.37, 0.65], [0.069 * s, 0.74, 0.52], 0.029, dark)
      bar([0.069 * s, 0.74, 0.52], [0.069 * s, 1, 0.43], 0.021, 0xb28b42)
    }
    add(new T.SphereGeometry(0.19, 16, 12), white, 0, 1.61, 0.14)
    box(0.39, 0.073, 0.3, dark, 0, 1.63, 0.18)
    for (const s of [-1, 1]) {
      bar([0.087 * s, 1.68, -0.021], [0.075 * s, 1.79, 0.138], 0.018, dark)
    }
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
  const g = { paused: false, over: false, score: 0, ergebnis: null, fx: { timeScale: () => 1 } }
  const p = { s: 0, y: c.y(0), v: 0, vy: 0, side: 0, lane: 0, time: 0, gate: 100, points: 0, flight: 0 }
  let style = spec.style,
    quality = spec.quality,
    cam = 'chase',
    input = {},
    reset = false
  const refresh = () => applyStyle(ctx, style, quality)
  const fehler = fehlerListe({ zeit: () => p.time })
  const edges = [],
    surfaces = []
  let detailed = false
  function landscape() {
    const rows = [],
      colors = [],
      indices = [],
      banks = [],
      uv = [],
      grass = [],
      w = r.width
    const palette = [
      0x99ac80, 0xa7b081, 0xb7aa86, 0xe7d2aa, 0xd9b48c, 0xffdaa8, 0xd9b48c, 0xe7d2aa, 0xb7aa86, 0xa7b081, 0x99ac80,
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
          Math.abs(v) > 50
            ? 17 + 5 * Math.sin(s * 0.018 + v)
            : Math.abs(v) > 10
              ? (Math.abs(v) - 9) * (0.35 + 0.24 * Math.sin(s * 0.062 + v) + 0.09 * Math.sin(s * 0.17))
              : 0
        rows.push(x + v, y + h, s)
        uv.push(v / 3.6, s / 3.6)
        colors.push(...new T.Color(palette[j]).multiplyScalar(0.92 + 0.08 * Math.sin(772 * s + j)).toArray())
        if (j && start) {
          let a = start + j
          ;(j >= 4 && j <= 7 ? indices : banks).push(a - 12, a - 1, a, a - 12, a, a - 11)
        }
      })
      for (const sign of [-1, 1]) {
        for (let i = 0; i < 4; i++) {
          const d = s + i * 0.25,
            offset = sign * (w + 0.26 + 1.2 * (1 + Math.sin(7 * d + sign)))
          grass.push([c.x(d) + offset, c.y(d), d, 0.55 + 0.6 * (1 + Math.sin(3.13 * d + sign))])
        }
        if (s % 3 === 0) {
          const n = Math.sin(s * 748 + sign * 7),
            v = sign * (w + 5 + n * 2.7)
          trees.push([x + v, y + 2, s, 5 + n * 2])
          const b = 13 * sign,
            rise = 4 * (0.35 + 0.24 * Math.sin(s * 0.062 + b) + 0.09 * Math.sin(s * 0.17))
          trees.push([x + b, y + 2 + rise, s, 7 - n * 2])
        }
        if (s % 12 === 0) posts.push([x + sign * (w + 0.36), y + 0.45, s])
        if (s > 0 && s % 100 === 0 && s <= r.length)
          flags.push([x + Math.sin(s) * w * 0.4 + sign * w * 0.62, y + 1.25, s])
      }
    }
    const geo = new T.BufferGeometry()
    geo.setAttribute('position', new T.Float32BufferAttribute(rows, 3))
    geo.setAttribute('color', new T.Float32BufferAttribute(colors, 3))
    geo.setAttribute('uv', new T.Float32BufferAttribute(uv, 2))
    geo.addGroup(0, indices.length, 0)
    geo.addGroup(indices.length, banks.length, 1)
    geo.setIndex(indices.concat(banks))
    geo.computeVertexNormals()
    for (const id of ['erde_trocken', 'waldboden']) {
      const map = new T.TextureLoader().load('./assets/library/gelaende/' + id + '/color.jpg')
      map.wrapS = map.wrapT = T.RepeatWrapping
      map.colorSpace = T.SRGBColorSpace
      map.anisotropy = 4
      surfaces.push(
        new T.MeshStandardMaterial({
          map,
          emissiveMap: map,
          emissive: id === 'erde_trocken' ? 0xbb9271 : 0x545e40,
          vertexColors: true,
          color: new T.Color().setScalar(2.15),
          roughness: 0.96,
        }),
      )
    }
    const ground = new T.Mesh(geo, surfaces)
    const shape = tussock(),
      mat = vergeMaterial(),
      dummy = new T.Object3D()
    for (let i = 0; i < grass.length; i += 512) {
      const list = grass.slice(i, i + 512),
        mesh = new T.InstancedMesh(shape, mat, list.length)
      list.forEach(([x, y, z, k], j) => {
        dummy.position.set(x, y, z)
        dummy.scale.setScalar(k)
        dummy.rotation.y = z
        dummy.updateMatrix()
        mesh.setMatrixAt(j, dummy.matrix)
      })
      mesh.receiveShadow = true
      root.add(mesh)
      edges.push({ mesh, s: list[Math.floor(list.length / 2)][2] })
    }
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
    const reach = detailRange(quality)
    if (!detailed && reach >= 75) {
      groundDetail(surfaces[0], 'gelaende/erde_trocken')
      groundDetail(surfaces[1], 'gelaende/waldboden')
      detailed = true
    }
    for (const e of edges) e.mesh.visible = reach > 0 && Math.abs(s - e.s) < reach + 32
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
  function schritt(dt) {
    const note = drive(p, { ...input, flip: reset }, r, c, dt, spec.fahrt) // spec.fahrt live: Antritt, Absprung, Bremse
    reset = false
    if (!r.bike) audio.engine(p.v, input.throttle || 0)
    if (note) audio.play(note.startsWith('Tor ·') ? 'pickup' : 'beep')
    if (note) hud.toast(note, 950)
    g.score = Math.floor(p.points)
    if (p.s >= r.length) ende()
  }
  // Bestzeit je Strecke (Seed + Streckenwerte) im Kit-Spielstand unter rekorde.zeit:<kurz>; die alte Zeit unter
  // 'trail:<slug>[seed, route]' wird beim ersten Lesen übernommen (der alte Schlüssel bleibt stehen)
  const rek = rekordeFuer(hud, spec.slug)
  function zeitKey() {
    const id = JSON.stringify([spec.world.seed, r])
    rek.uebernehmeAlt([{ schluessel: 'trail:' + spec.slug + id, nach: ['rekorde', 'zeit:' + kurz(id)], lese: t => (Number(t) > 0 ? Number(t) : undefined) }])
    return 'zeit:' + kurz(id)
  }
  // Ziel: Bestzeit merken, Ergebnis setzen, Endkarte
  function ende() {
    g.over = true
    const rz = rek.rekord(zeitKey(), p.time, { besser: 'kleiner' }),
      best = rz.best ?? p.time
    g.ergebnis = ergebnis(true, 'ziel', [
      { name: 'Zeit', wert: p.time.toFixed(2) + ' s' },
      { name: 'Bestzeit', wert: best.toFixed(2) + ' s' },
      { name: 'Punkte', wert: g.score },
    ])
    g.ergebnis.rekord = rz.neu && rz.alt !== null // Rekord = eine frühere Zeit unterboten, nicht die erste Fahrt
    hud.gameOver(g.score, 0, {
      title: 'Ziel erreicht',
      text: p.time.toFixed(2) + ' s · Bestzeit ' + best.toFixed(2) + ' s · ' + g.score + ' Punkte',
      ergebnis: g.ergebnis,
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
      // R gilt genau einen Physikschritt – egal, wie viele Schritte auf ein Bild fallen (0 bei 144 Hz, mehrere unter 60 FPS)
      if (!g.paused && !g.over) reset ||= !!i.flip
      if (i.camNext) cam = cam === 'chase' ? 'topdown' : 'chase'
    },
    // Ein Fehler im Schritt landet in errors() – die Fahrt läuft im nächsten Schritt weiter
    step(dt) {
      if (g.paused || g.over) return
      fehler.fang('step', () => schritt(dt))
    },
    errors: () => fehler.liste,
    // Für den Probespiel-Fahrer (src/kit/fahrer/trail.js): Streckenwerte und Kurs (x, y, slope, heading je Meter s), nur lesen
    strecke: { route: r, kurs: c },
    // Für den Startschirm: [{ name, wert }]
    bestwerte() {
      const b = rek.bestwert(zeitKey())
      return [{ name: 'Bestzeit', wert: b === null ? null : b.toFixed(2) + ' s' }]
    },
    bestzeit: () => rek.bestwert(zeitKey()), // Sekunden oder null (Kampagne: src/kit/lauf-kampagne.js)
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
      for (const m of surfaces) {
        m.map.dispose()
        m.normalMap?.dispose()
        m.roughnessMap?.dispose()
        m.dispose()
      }
      root.traverse((o) => {
        o.geometry?.dispose()
        for (const m of [].concat(o.material || [])) m.dispose?.() // auch Mehrfach-Materialien (Array)
        o.dispose?.()
      })
    },
  }
}
