import { machine } from './plant.js'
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
export function yard({
  park,
  paint,
  teleport,
  T,
  root,
  b,
  model,
  stage,
  camera,
  place,
  chunks,
  ribbon,
  lab,
  audio,
  slug,
  puff,
}) {
  const key = 'mx-yard-1:' + slug + ':' + (park.id ? park.id + ':' : '') + T.nx + 'x' + T.nz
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
    ...[2, 3, 4].map((t, i) => ({ x: 4, z: 24 + i * 14, yaw: 0, ...machine(root, t) })),
  ]
  const sections = T.feats.filter((f) => f.type === 'double' || f.type === 'rollers' || f.type === 'whoops')
  let selected = -1,
    lastMachine = 2,
    orbit = 1.09,
    profile = 0,
    workPoint = null
  const shapes = ['Absprung', 'Landung', 'Wellen']
  function moveTo(i) {
    if (!sections.length) return
    selected = (i + sections.length) % sections.length
    const f = sections[selected],
      pos = f.s + (f.up || f.len / 2)
    if (active < 2) active = lastMachine
    const p = T.at(pos + (active === 4 ? 3 : -4))
    Object.assign(actors[active], { x: p.x, z: p.z, yaw: p.yaw, speed: 0 })
    reach = 0
    workPoint = T.at(pos)
    msg = f.name || 'Wellenfeld'
  }
  function testRide() {
    airborne = null
    if (active > 1) lastMachine = active
    const p = workPoint || actors[active],
      idx = T.near[T.cell(p.x, p.z)]
    const feature = idx < 0 ? null : sections.find((f) => T.pts[idx].s >= f.s - 10 && T.pts[idx].s <= f.end + 5)
    if (feature) teleport(feature.s - Math.min(35, feature.run - 1), feature.v0)
    else {
      const yaw = p.yaw,
        x = p.x - 35 * Math.sin(yaw),
        z = p.z - 35 * Math.cos(yaw)
      place(0, 20)
      Object.assign(b, { x, z, y: T.height(x, z), yaw, hd: yaw, pitch: 0, gp: 0 })
    }
    active = 1
    msg = 'Probefahrt · W Gas · Y zurück'
  }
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
  let airborne = null,
    record = 0
  const target = () => 35 + levels[level][1]
  // Index the long surface ribbon once. A tool stroke only touches nearby bins.
  const bins = new Map(),
    rp = ribbon.geometry.attributes.position
  for (let i = 0; i < rp.count; i++) {
    const id = Math.floor(rp.getX(i) / 32) + ':' + Math.floor(rp.getZ(i) / 32)
    if (!bins.has(id)) bins.set(id, [])
    bins.get(id).push(i)
  }
  function refresh(x, z, r) {
    if (!Number.isFinite(r)) paint()
    for (const { geo, cells } of [...chunks, { geo: ribbon.geometry }]) {
      const { position: p, color } = geo.attributes
      if (!geo.boundingBox) geo.computeBoundingBox()
      const { min, max } = geo.boundingBox
      if (x + r < min.x || x - r > max.x || z + r < min.z || z - r > max.z) continue
      let touched = false
      const local = !cells && Number.isFinite(r) ? [] : null
      if (local)
        for (let a = Math.floor((x - r) / 32); a <= Math.floor((x + r) / 32); a++)
          for (let b = Math.floor((z - r) / 32); b <= Math.floor((z + r) / 32); b++) {
            const bin = bins.get(a + ':' + b)
            if (bin) local.push(...bin)
          }
      for (let k = 0; k < (local ? local.length : p.count); k++) {
        const j = local ? local[k] : k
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
        // The editable height interval is fixed. Avoid a full ribbon scan on every frame.
        if (!geo.userData.editBounds) {
          geo.userData.editBounds = true
          geo.boundingBox.min.y = -6
          geo.boundingBox.max.y = 40
          geo.boundingSphere = geo.boundingBox.getBoundingSphere(new THREE.Sphere())
        }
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
      if (k === 'KeyT') testRide()
      if (k === 'KeyY') {
        if (b.crash || !b.ground) place(0, 0)
        active = lastMachine
        msg = ''
      }
      if (k === 'KeyN' || k === 'KeyB') moveTo(selected < 0 ? 0 : selected + (k === 'KeyN' ? 1 : -1))
      if (k === 'KeyG' && active === 3) profile = (profile + 1) % 3
      if (active > 1) lastMachine = active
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
      on ? (truck ? -0.82 : excavator ? 0.05 : 0) : excavator ? -0.26 : 0,
      dt * 6,
    )
    if (excavator) {
      a.deck.rotation.y = reach
      a.bucketMesh.rotation.x = THREE.MathUtils.lerp(a.bucketMesh.rotation.x, cut ? -0.42 : push ? 0.6 : -0.14, dt * 6)
      a.load.scale.y = 0.01 + bucket / 22
    }
    if (truck) a.load.scale.y = 1.25 + a.tool.rotation.x * 0.9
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
    if (!lab) workPoint = { x, z, yaw: angle }
    const radius = lab ? 11 : active === 3 ? (profile === 1 ? 25 : 17) : 4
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
        if (!lab && active === 3) {
          const d = dx * Math.sin(angle) + dz * Math.cos(angle),
            side = dx * Math.cos(angle) - dz * Math.sin(angle)
          const shape =
            profile === 0
              ? clamp(1 + d / 16, 0, 1) ** 1.65 * clamp(1 - d / 6, 0, 1)
              : profile === 1
                ? clamp(1 + d / 7, 0, 1) * clamp(1 - d / 24, 0, 1) ** 1.3
                : Math.abs(d) < 15
                  ? (1 + Math.cos((Math.PI * d) / 5)) * 0.5
                  : 0
          f = shape * clamp((8 - Math.abs(side)) / 3, 0, 1)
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
    if (active === 1) {
      if (b.crash) {
        airborne = null
        msg = 'Sturz · T neu · Y umbauen'
      } else if (!b.ground) {
        airborne ??= { x: b.x, z: b.z, t: 0 }
        airborne.t += dt
      } else if (airborne) {
        const dist = Math.hypot(b.x - airborne.x, b.z - airborne.z)
        if (dist > 5) {
          msg = dist.toFixed(1) + ' m · ' + airborne.t.toFixed(2) + ' s Airtime' + (dist > record ? ' · Bestweite' : '')
          record = Math.max(dist, record)
        }
        airborne = null
      }
      return false
    }
    const a = actors[active]
    orbit += (held('F') - held('R')) * dt * 1.7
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
      const across = (d) => T.height(v.x + d * Math.cos(v.yaw), v.z - d * Math.sin(v.yaw))
      v.body.rotation.set(-Math.atan2(h(1) - h(-1), 2), v.yaw, Math.atan2(across(1) - across(-1), 2), 'YXZ')
    }
    flags.forEach((f, i) => {
      const x = i % 2 ? 3 : -3,
        z = i < 2 ? 35 : target()
      f.position.set(x, T.height(x, z) + 0.65, z)
    })
    for (const v of actors.slice(2)) {
      const range = Math.hypot(v.x - (ride ? b.x : a.x), v.z - (ride ? b.z : a.z))
      v.body.visible = range < 230
      v.detail.visible = range < 64
      v.proxy.visible = range >= 64
    }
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
        camera.position.set(
          Math.max(17, levels[level][1] * 0.83),
          20 + levels[level][1] * 0.22,
          35 + levels[level][1] / 2,
        )
        camera.lookAt(0, 7, 35 + levels[level][1] / 2)
      } else if (active) {
        const angle = a.yaw + orbit
        const cx = a.x - 8 * Math.sin(angle),
          cz = a.z - 8 * Math.cos(angle)
        camera.position.set(cx, Math.max(y + 4.3, T.height(cx, cz) + 1.4), cz)
        camera.lookAt(a.x + Math.sin(a.yaw), y + 1.25, a.z + Math.cos(a.yaw))
      } else {
        camera.position.set(x, Math.max(y + (active ? 6 : 1.74), T.height(x, z) + 1.5), z)
        camera.lookAt(u, y + 1.5, v)
      }
    }
    const label = lab
      ? 'JUMP LAB   ' + (level + 1) + '/6   ·   ' + levels[level][0] + ' km/h   ·   ' + levels[level][1] + ' m'
      : (park.name || 'TRACK BUILDER') +
        '   /   ' +
        names[active] +
        (active === 3 ? ' · G ' + shapes[profile] : '') +
        (active === 2 ? '   ' + bucket.toFixed(1) + ' / 12 m³' : '')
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
        : hint +
          '\nZ zurück   Shift+X Reset   ' +
          (lab ? 'W/S Werkzeug bewegen' : 'V/L speichern/laden · B/N Sprung · T testen · Y zurück · R/F Kamera'))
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
