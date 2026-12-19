import * as THREE from 'three/webgpu'

const clamp = (x, a, b) => Math.max(a, Math.min(x, b))
const levels = [
  [50, 13],
  [60, 20],
  [65, 25],
  [75, 35],
  [90, 50],
  [110, 72],
]
const names = ['Zu Fuß', 'Bike', 'Kettenbagger', 'Planierraupe', 'Muldenkipper']
function machine(root, type) {
  const body = new THREE.Group(),
    yellow = 0xf5a617,
    steel = 0x32383b,
    black = 0x161b20
  root.add(body)
  function part(parent, x, y, z, w, h, d, c = yellow, round = false) {
    const geo = round ? new THREE.CylinderGeometry(h / 2, h / 2, w, 16) : new THREE.BoxGeometry(w, h, d)
    if (round) geo.rotateZ(Math.PI / 2)
    const m = new THREE.Mesh(geo, new THREE.MeshStandardMaterial({ color: c, roughness: 0.72 }))
    m.position.set(x, y, z)
    parent.add(m)
    m.castShadow = true
    return m
  }
  const truck = type === 4,
    excavator = type === 2,
    wheels = []
  for (const s of [-1, 1]) {
    if (!truck) part(body, s, 0.5, 0, 0.62, 0.86, 3.8, black)
    for (const z of [-1.45, 0, 1.45]) {
      if (truck) wheels.push(part(body, s, 0.61, z, 0.58, 1.22, 1, black, true))
      part(body, s * 1.03, 0.55, z, 0.63, truck ? 0.72 : 0.69, 1, steel, true)
      part(body, s * 1.07, 0.55, z, 0.65, 0.36, 1, yellow, true)
    }
  }
  part(body, 0, 1, 0, 2.1, 0.45, 4, steel)
  const deck = new THREE.Group()
  body.add(deck)
  part(deck, 0, 1.4, 0, 2.25, 0.62, 3.7)
  const x = excavator ? 0.61 : 0,
    z = truck ? 1.32 : -0.55
  part(deck, x, 2.28, z, excavator ? 0.95 : 1.55, 1.3, 1.36, 0x263e48)
  part(deck, x, 3, z, excavator ? 1.15 : 1.8, 0.14, 1.54)
  for (const s of [-1, 1]) {
    part(deck, x + s * (excavator ? 0.45 : 0.74), 2.3, z + 0.68, 0.09, 1.32, 0.08, black)
    part(deck, s * 0.83, 1.53, 1.87, 0.36, 0.19, 0.09, 0xfff6d5)
  }
  part(deck, -0.9, 2.05, -1.45, 0.12, 1.2, 0.12, steel)
  const tool = new THREE.Group()
  deck.add(tool)
  if (truck) {
    tool.position.set(0, 1.7, -2)
    part(tool, 0, 0, 1.28, 2.45, 0.15, 2.65)
    for (const s of [-1, 1]) part(tool, s * 1.17, 0.54, 1.25, 0.14, 1, 2.7)
    part(tool, 0, 0.54, 2.53, 2.45, 1, 0.14)
    part(tool, 0, 0.36, 1.34, 2.2, 0.64, 2.36, 0x794729)
  } else if (excavator) {
    tool.position.set(-0.33, 1.63, 0.65)
    part(tool, 0, 1, 1, 0.38, 0.43, 3).rotation.x = -0.8
    part(tool, 0, 0.65, 0.94, 0.18, 0.18, 2.3, steel).rotation.x = -0.74
    part(tool, 0, 0.55, 2.93, 0.32, 0.38, 3.6).rotation.x = 1.02
    part(tool, 0, -0.96, 3.8, 1.18, 1, 0.79, steel)
    part(tool, 0, -1.4, 3.4, 1.18, 0.16, 0.94, steel)
  } else {
    for (const s of [-1, 1]) part(tool, s, 0.69, 1.86, 0.22, 0.23, 1.86, steel)
    part(tool, 0, 0.75, 2.68, 3.8, 1.32, 0.24).rotation.x = 0.17
    part(tool, 0, 0.14, 2.56, 3.86, 0.22, 0.29, steel)
  }
  return { body, deck, tool, wheels }
}

export function yard({ T, root, b, model, stage, camera, place, chunks, ribbon, lab, audio, slug, puff }) {
  const key = 'mx-yard-1:' + slug + ':' + T.nx + 'x' + T.nz
  let unlocked = 1
  try {
    unlocked = clamp(Number(localStorage.getItem('mx-lab')) || 1, 1, levels.length)
  } catch {}
  const original = T.H.slice(),
    dirt = T.dirt.slice(),
    changed = new Set(),
    history = [],
    keys = new Set()
  let level = 0,
    active = lab ? 2 : 0,
    run = false,
    flight = false,
    delay = 0,
    msg = '',
    timer = 0,
    stroke = null,
    reach = 0
  const actors = [
    { x: 2, z: 14, yaw: 0 },
    b,
    ...[2, 3, 4].map((t, i) => ({ x: 6 + i * 5, z: 20, yaw: 0, ...machine(root, t) })),
  ]
  const panel = document.createElement('div')
  panel.style.cssText =
    'position:absolute;z-index:3;bottom:15px;left:50%;transform:translateX(-50%);width:max-content;max-width:92%;background:#101820ef;color:white;border-left:4px solid #ffc521;padding:10px 16px;font:600 13px/1.6 system-ui;border-radius:6px;pointer-events:none;white-space:pre-line'
  stage.append(panel)
  function flag(color) {
    const m = new THREE.Mesh(new THREE.ConeGeometry(0.42, 1.35, 8), new THREE.MeshBasicMaterial({ color }))
    root.add(m)
    return m
  }
  const flags = lab ? [flag(0xffaa11), flag(0xffaa11), flag(0x43efbb), flag(0x43efbb)] : []
  const pointer = new THREE.Mesh(
    new THREE.RingGeometry(1.7, 1.85, 36),
    new THREE.MeshBasicMaterial({
      color: 0xffcc22,
      side: THREE.DoubleSide,
      depthTest: false,
      transparent: true,
      opacity: 0.8,
    }),
  )
  pointer.rotation.x = -Math.PI / 2
  root.add(pointer)
  const trace = new THREE.Line(new THREE.BufferGeometry(), new THREE.LineBasicMaterial({ color: 0xffe267 }))
  const trail = new THREE.Float32BufferAttribute(new Float32Array(600 * 3), 3)
  trace.geometry.setAttribute('position', trail)
  trace.geometry.setDrawRange(0, 0)
  trace.frustumCulled = false
  if (lab) root.add(trace)
  let count = 0,
    bucket = 0,
    dustClock = 0
  const target = () => 35 + levels[level][1]
  function refresh(x, z, r) {
    for (const { geo, cells } of [...chunks, { geo: ribbon.geometry }]) {
      const { position: p, color } = geo.attributes
      if (!geo.boundingBox) geo.computeBoundingBox()
      const { min, max } = geo.boundingBox
      if (x + r < min.x || x - r > max.x || z + r < min.z || z - r > max.z) continue
      let touched = false
      for (let j = 0; j < p.count; j++) {
        const X = p.getX(j),
          Z = p.getZ(j)
        if (Math.abs(X - x) > r || Math.abs(Z - z) > r) continue
        const i = cells?.[j]
        const nx = T.height(X - 1, Z) - T.height(X + 1, Z),
          nz = T.height(X, Z - 1) - T.height(X, Z + 1),
          len = Math.hypot(nx, 2, nz)
        geo.attributes.normal.setXYZ(j, nx / len, 2 / len, nz / len)
        p.setY(j, cells ? T.H[i] : T.height(X, Z) + 0.05)
        if (cells && T.dirt[i] > 0.9) color.setXYZ(j, 0.39, 0.245, 0.14)
        touched = true
      }
      if (touched) {
        p.needsUpdate = color.needsUpdate = true
        geo.attributes.normal.needsUpdate = true
        geo.boundingSphere = null
      }
    }
  }
  function finish() {
    if (stroke?.size) {
      history.push(stroke)
      if (history.length > 35) history.shift()
    }
    stroke = null
  }
  function write(i, h) {
    if (!stroke) {
      stroke = new Map()
      stroke.bucket = bucket
    }
    if (!stroke.has(i)) stroke.set(i, [T.H[i], T.dirt[i]])
    T.H[i] = clamp(h, -5, 35)
    T.dirt[i] = 1
    changed.add(i)
  }
  function reset() {
    trace.geometry.setDrawRange(0, 0)
    finish()
    history.length = 0
    bucket = 0
    changed.clear()
    msg = ''
    T.H.set(original)
    T.dirt.set(dirt)
    if (lab) {
      for (let z = 9; z <= target() + 22; z++)
        for (let x = -10; x <= 10; x++) {
          const i = T.cell(x, z),
            f = clamp((10 - Math.abs(x)) / 4, 0, 1)
          T.H[i] += (6 + 0.55 * Math.max(0, 1 - Math.min(Math.abs(z - 35), Math.abs(z - target())) / 3) - T.H[i]) * f
        }
      Object.assign(actors[2], { x: 4, z: 31, yaw: 0 })
      active = 2
    }
    refresh(0, 0, Infinity)
  }
  function save() {
    try {
      localStorage.setItem(key, JSON.stringify([...changed].map((i) => [i, T.H[i], T.dirt[i]])))
      msg = 'Strecke gespeichert'
    } catch {
      msg = 'Speichern fehlgeschlagen'
    }
  }
  function load() {
    try {
      const data = JSON.parse(localStorage.getItem(key))
      if (!Array.isArray(data)) return
      reset()
      for (const [i, h, d] of data)
        if (Number.isInteger(i) && i >= 0 && i < T.H.length && Number.isFinite(h) && Number.isFinite(d)) {
          T.H[i] = h
          T.dirt[i] = d
          changed.add(i)
        }
      refresh(0, 0, Infinity)
      msg = 'Strecke geladen'
    } catch {
      msg = 'Laden fehlgeschlagen'
    }
  }
  if (lab) reset()
  else load()
  function nearest() {
    const a = actors[0]
    return actors.findIndex((v, i) => i > 0 && Math.hypot(a.x - v.x, a.z - v.z) < 3.6)
  }
  function keydown(e) {
    if (!document.getElementById('startOv')?.classList.contains('hidden')) return
    if (
      e.ctrlKey ||
      e.metaKey ||
      e.altKey ||
      e.target.closest?.('input,textarea,select,[contenteditable]') ||
      run ||
      delay
    )
      return
    if (e.repeat) return
    const k = e.code
    keys.add(k)
    finish()
    if (lab) {
      if (k === 'KeyT') {
        count = 0
        trace.geometry.setDrawRange(0, 0)
        place(14, levels[level][0] / 3.6)
        run = true
        timer = 0
        flight = false
        msg = ''
        audio.play('beep')
      }
      if (k === 'BracketRight' || k === 'KeyN') {
        if (level + 1 < unlocked) {
          level++
          reset()
        }
      }
      if (k === 'BracketLeft' || k === 'KeyB') {
        if (level > 0) {
          level--
          reset()
        }
      }
      if (k === 'KeyG') {
        actors[2].z = actors[2].z > 35 ? 31 : target() - 4
        actors[2].x = 4
      }
    } else {
      if (k === 'KeyE') {
        if (active === 0) {
          const n = nearest()
          if (n > 0) active = n
        } else if (active !== 1 || (b.ground && !b.crash)) {
          const a = actors[active]
          Object.assign(actors[0], { x: a.x + 2.2 * Math.cos(a.yaw), z: a.z - 2.2 * Math.sin(a.yaw), yaw: a.yaw })
          active = 0
        }
      }
      if (/^Digit[1-4]$/.test(k) && !b.crash && b.ground) active = Number(k.at(-1))
      if (active === 1 && b.ground) b.y = T.height(b.x, b.z)
      if (k === 'KeyV') save()
      if (k === 'KeyL') load()
    }
    if (k === 'KeyZ' && history.length) {
      const last = history.pop()
      bucket = last.bucket
      for (const [i, [h, d]] of last) {
        T.H[i] = h
        T.dirt[i] = d
      }
      refresh(0, 0, Infinity)
      msg = 'Rückgängig'
    }
    if (k === 'KeyX' && e.shiftKey) reset()
  }
  const up = (e) => keys.delete(e.code),
    blur = () => keys.clear()
  addEventListener('keydown', keydown)
  addEventListener('keyup', up)
  addEventListener('blur', blur)
  const held = (k) => Number(keys.has('Key' + k))
  function edit(a, dt) {
    const excavator = active === 2,
      truck = active === 4
    if (excavator) reach = clamp(reach + (held('U') - held('O')) * dt * 2, -1.3, 1.3)
    const angle = a.yaw + (excavator ? reach : 0),
      range = truck ? -3 : excavator ? 4.3 : 3
    let x = a.x + Math.sin(angle) * range,
      z = a.z + Math.cos(angle) * range
    if (lab) {
      x = 0
      z = a.z + 4
    }
    pointer.position.set(x, T.height(x, z) + 0.23, z)
    const push = held('J'),
      cut = held('K'),
      smooth = held('H')
    const on = push || cut || smooth
    a.tool.rotation.x = THREE.MathUtils.lerp(
      a.tool.rotation.x,
      on ? (truck ? 0.82 : excavator ? 0.05 : 0) : excavator ? -0.26 : 0,
      dt * 6,
    )
    if (excavator) a.deck.rotation.y = reach
    if (!on) {
      finish()
      return
    }
    const scoop = excavator && !lab && !smooth
    if (scoop && ((push && bucket < 0.001) || (cut && bucket > 11.999))) {
      msg = push ? 'Schaufel leer · K zum Graben' : 'Schaufel voll · J zum Entladen'
      return
    }
    dustClock -= dt
    if (dustClock <= 0) {
      puff(x, T.height(x, z) + 0.18, z, 0.8, 0, 0)
      dustClock = 0.09
    }
    msg = ''
    const radius = lab ? 11 : active === 3 ? 8 : 4
    const center = T.height(x, z)
    for (let Z = Math.floor(z - radius); Z <= z + radius; Z++)
      for (let X = Math.floor(x - radius); X <= x + radius; X++) {
        const dx = X - x,
          dz = Z - z,
          i = T.cell(X, Z)
        if (i < T.nx || i >= T.H.length - T.nx) continue
        let f = Math.max(0, 1 - Math.hypot(dx, dz) / radius) ** 1.5
        if (lab || active === 3) {
          const along = lab ? (z > 35 + levels[level][1] / 2 ? -dz : dz) : dx * Math.sin(angle) + dz * Math.cos(angle)
          const side = lab ? dx : dx * Math.cos(angle) - dz * Math.sin(angle)
          f = clamp((5 - Math.abs(side)) / 2, 0, 1) * clamp(1 + along / 10, 0, 1) * clamp(1 - along / 3, 0, 1)
        }
        if (!f || (lab && (Z < 24 || Z > target() + 12))) continue
        const avg = (T.H[i - 1] + T.H[i + 1] + T.H[i - T.nx] + T.H[i + T.nx]) / 4
        const before = T.H[i]
        let amount = dt * f * (smooth ? ((truck ? center : avg) - before) * 10 : (push - cut) * (truck ? 4 : 1.8))
        if (scoop) amount = clamp(amount, bucket - 12, bucket)
        write(i, before + amount)
        if (scoop) bucket = clamp(bucket + before - T.H[i], 0, 12)
      }
    refresh(x, z, radius + 4)
  }
  function step(dt, inp) {
    if (delay) {
      delay -= dt
      if (delay <= 0) {
        delay = 0
        run = false
        place(14, 0)
      }
      return true
    }
    if (run) {
      timer += dt
      if (count < 600) {
        trail.setXYZ(count++, b.x, b.y + 0.32, b.z)
        trail.needsUpdate = true
        trace.geometry.setDrawRange(0, count)
      }
      if (!b.ground && !b.crash && b.z > 30) flight = true
      if (b.crash || (flight && b.ground) || b.z > target() + 6 || timer > 9) {
        const miss = b.z - target()
        const pass = flight && !b.crash && b.ground && miss >= -1 && miss <= 5 && b.gp < -0.07
        if (pass) {
          unlocked = Math.max(unlocked, Math.min(levels.length, level + 2))
          try {
            localStorage.setItem('mx-lab', unlocked)
          } catch {}
        }
        msg = pass
          ? 'Sauber gelandet! ' + (level === 5 ? 'Alle Prüfungen geschafft' : 'N · Weiter')
          : b.crash
            ? 'Sturz · Übergang glätten'
            : !flight
              ? 'Absprung erhöhen'
              : miss < -1
                ? (-miss).toFixed(1) + ' m zu kurz'
                : miss > 5
                  ? miss.toFixed(1) + ' m zu weit'
                  : 'Landung abfallend formen'
        msg += '  ·  ' + Math.round((b.gp * 180) / Math.PI) + '°'
        delay = 1.1
        return true
      }
      return false
    }
    if (active === 1) return false
    const a = actors[active]
    a.yaw += (inp.steer || 0) * dt * (active ? 1.2 : 2.4)
    a.speed = THREE.MathUtils.lerp(a.speed || 0, (inp.throttle || 0) * (active === 4 ? 11 : 5), dt * 6)
    const d = a.speed * dt
    a.x = clamp(a.x + Math.sin(a.yaw) * d, T.x0 + 4, T.x0 + T.nx - 4)
    a.z = clamp(a.z + Math.cos(a.yaw) * d, T.z0 + 4, T.z0 + T.nz - 4)
    audio.motor(36 + Math.abs(a.speed) * 4 + 15 * (held('J') + held('K')), active ? 0.043 : 0)
    if (active) {
      edit(a, dt)
      for (const w of a.wheels) w.rotation.x += d / 0.61
    }
    return true
  }
  function render() {
    const ride = run || active === 1,
      a = actors[active]
    for (const v of actors.slice(2)) {
      v.body.position.set(v.x, T.height(v.x, v.z), v.z)
      const h = (d) => T.height(v.x + d * Math.sin(v.yaw), v.z + d * Math.cos(v.yaw))
      v.body.rotation.set(-Math.atan2(h(1) - h(-1), 2), v.yaw, 0, 'YXZ')
    }
    flags.forEach((f, i) => {
      const x = i % 2 ? 3 : -3,
        z = i < 2 ? 35 : target()
      f.position.set(x, T.height(x, z) + 0.65, z)
    })
    pointer.visible = !ride && active > 1
    if (!ride) {
      model.bike.visible = !lab
      model.rider.visible = false
      model.bike.position.y = T.height(b.x, b.z)
      const y = T.height(a.x, a.z),
        forward = (d) => [a.x + Math.sin(a.yaw) * d, a.z + Math.cos(a.yaw) * d]
      const [x, z] = forward(active ? -9 : 0),
        [u, v] = forward(active ? 3 : 5)
      if (lab) {
        camera.position.set(Math.max(17, levels[level][1] * 0.83), 20 + levels[level][1] * 0.22, 35 + levels[level][1] / 2)
        camera.lookAt(0, 7, 35 + levels[level][1] / 2)
      } else {
        camera.position.set(x, Math.max(y + (active ? 6 : 1.74), T.height(x, z) + 1.5), z)
        camera.lookAt(u, y + 1.5, v)
      }
    }
    const label = lab
      ? 'JUMP LAB   ' + (level + 1) + '/6   ·   ' + levels[level][0] + ' km/h   ·   ' + levels[level][1] + ' m'
      : 'TRACK BUILDER   /   ' + names[active] + (active === 2 ? '   ' + bucket.toFixed(1) + ' / 12 m³' : '')
    const hint = lab
      ? 'G Absprung / Landung   ·   J erhöhen   K senken   ·   T testen   ·   B/N Level'
      : active === 0
        ? 'WASD laufen   ·   ' + (nearest() > 0 ? 'E ' + names[nearest()] : '1 Bike   2 Bagger   3 Raupe   4 Kipper')
        : active === 1
          ? 'E absteigen   ·   WASD fahren'
          : 'J aufschütten   K abtragen   H glätten   E aussteigen' + (active === 2 ? '   U/O drehen' : '')
    const line =
      label +
      '    ' +
      msg +
      '\n' +
      (run
        ? 'Testfahrt'
        : hint + '\nZ zurück   Shift+X Reset   ' + (lab ? 'W/S Werkzeug bewegen' : 'V speichern   L laden'))
    if (panel.textContent !== line) panel.textContent = line
    return !ride
  }
  return {
    step,
    render,
    get test() {
      return run
    },
    get speed() {
      return levels[level][0] / 3.6
    },
    dispose() {
      panel.remove()
      removeEventListener('keydown', keydown)
      removeEventListener('keyup', up)
      removeEventListener('blur', blur)
    },
  }
}
