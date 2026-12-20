import { rampStroke, sculpt } from './shape.js'
import { profileView } from './profile.js'
import { compress, footprint } from './lines.js'
import { dirtStream } from './stream.js'
import { machineView } from './controls.js'
import { soil, drive } from './soil.js'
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
  tracks,
  canvas,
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
  const depth = new Float32Array(T.H.length)
  let travel = 0
  function compact(x, z, slip, distance) {
    if (lab || active !== 1) return
    if (compress(T, depth, x, z, slip, distance)) {
      travel += distance
      if (travel >= 4) {
        refresh(x, z, 7)
        travel = 0
      }
    }
  }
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
  const shadows = footprint(root, T, actors.slice(2))
  const sections = T.feats.filter((f) => f.type === 'double' || f.type === 'rollers' || f.type === 'whoops')
  let selected = -1,
    lastMachine = 2,
    profile = 0,
    workPoint = null
  const stream = dirtStream(root, T)
  const survey = profileView(stage, T)
  const ground = soil(T, write)
  const driving = () => !lab && active > 1 && document.getElementById('startOv')?.classList.contains('hidden')
  const view = machineView(canvas, camera, T, driving, keys)
  let easy = true, form = 0, brush = null
  const forms = ['Absprung', 'Landung', 'Glätten']
  let wide = true,
    digging = false,
    help = false
  for (const a of actors.slice(2)) {
    a.lift = 0
    a.extension = 0
  }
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
  const overlayStyle = document.createElement('style')
  overlayStyle.textContent =
    '.mx-working #hud,.mx-working .mx-hud{visibility:hidden}.mx-working.photo .mx-controls,.mx-working.photo .mx-survey{display:none}'
  panel.className = 'mx-controls'
  panel.style.cssText +=
    ';box-sizing:border-box;box-shadow:0 6px 24px #0005;text-align:center;border-radius:10px;background:linear-gradient(120deg,#121a20f5,#202b32eb);font-size:clamp(11px,1.55cqw,14px)'
  stage.append(overlayStyle, panel)
  function flag(color) {
    const m = new THREE.Mesh(new THREE.ConeGeometry(0.42, 1.35, 8), new THREE.MeshBasicMaterial({ color }))
    root.add(m)
    return m
  }
  const flags = lab ? [flag(0xffaa11), flag(0xffaa11), flag(0x43efbb), flag(0x43efbb)] : []
  const pointer = new THREE.Mesh(
    new THREE.RingGeometry(1.73, 1.83, 64),
    new THREE.MeshBasicMaterial({
      color: 0xffcc22,
      side: THREE.DoubleSide,
      depthTest: true,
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
        if (cells && T.dirt[i] > 0.9) color.setXYZ(j, 0.56, 0.162, 0.068)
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
    brush = null
    if (stroke?.size) {
      history.push(stroke)
      if (history.length > 35) history.shift()
    }
    stroke = null
  }
  function write(i, h) {
    if (!stroke) tracks.clear()
    depth[i] = 0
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
    tracks.clear()
    depth.fill(0)
    survey.record([])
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
      localStorage.setItem(key, JSON.stringify([...changed].map((i) => [i, T.H[i] + depth[i], T.dirt[i]])))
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
      (e.ctrlKey && !e.code.startsWith('Control')) ||
      e.metaKey ||
      e.altKey ||
      e.target.closest?.('input,textarea,select,[contenteditable]') ||
      run ||
      delay
    )
      return
    if (e.repeat) return
    const k = e.code
    if (driving() && active === 2) {
      if (k === 'F2') {
        e.preventDefault()
        finish()
        easy = !easy
        digging = false
        keys.delete('MouseWork')
        if (easy) { reach = 0; actors[2].extension = actors[2].lift = 0 }
        msg = easy ? 'Einfach' : 'Profi · Erde versetzen'
        return
      }
      if (easy && k === 'KeyG') {
        finish()
        form = (form+1)%forms.length
        msg = ''
        return
      }
      if (easy && (k === 'KeyK' || k === 'KeyJ')) {
        finish()
        easy = false
      }
    }
    if (driving() && k === 'F1') {
      help = !help
      e.preventDefault()
      return
    }
    keys.add(k)
    if (driving() && k === 'KeyC') view.toggle()
    if (k === 'KeyE' || k.startsWith('Digit')) {
      msg = ''
      help = false
      keys.delete('MouseWork')
    }
    if (driving() && k === 'KeyP') keys.clear()
    if (driving() && k === 'Home') {
      view.reset()
      e.preventDefault()
    }
    if (!lab && active === 4 && k === 'KeyG') wide = !wide
    if (!['ShiftLeft', 'ShiftRight', 'ControlLeft', 'ControlRight', 'KeyW', 'KeyS', 'KeyA', 'KeyD'].includes(k))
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
    if (['KeyZ', 'KeyL', 'Delete'].includes(k)) {
      actors[3].lift = 0
      actors[4].lift = 0
      actors[4].tool.rotation.x = 0
    }
    if (k === 'KeyZ' && history.length) {
      tracks.clear()
      const last = history.pop()
      bucket = last.bucket
      for (const [i, [h, d]] of last) {
        depth[i] = 0
        T.H[i] = h
        T.dirt[i] = d
      }
      refresh(0, 0, Infinity)
      msg = 'Rückgängig'
    }
    if (k === 'Delete' && e.shiftKey) {
      keys.delete(k)
      reset()
    }
  }
  const up = (e) => keys.delete(e.code),
    blur = () => keys.clear()
  addEventListener('keydown', keydown)
  addEventListener('keyup', up)
  addEventListener('blur', blur)
  let controller
  function pad(r) {
    controller = r?.pad ? r : null
    if (!controller || run || delay) return
    const press = (code) => {
      if (keys.has(code)) return
      keydown({ code, target: canvas, preventDefault() {} })
      keys.delete(code)
    }
    if (!lab && r.machine) return press('Digit' + ((active % 4) + 1))
    if (!lab && active === 1) {
      if (r.left) press('KeyY')
      return
    }
    if (!lab && !active) {
      if (r.accept) press('KeyE')
      return
    }
    if (!lab && active === 2) {
      if (r.toggle) press('F2')
      if (easy && r.down) press('KeyZ')
    }
    if (r.cam) press(lab ? 'KeyG' : 'KeyC')
    if (r.left || r.right) press(r.left ? 'KeyB' : 'KeyN')
    if (r.xTap && !lab) press('KeyG')
    if (r.reset && !lab) press('KeyE')
    else if (r.accept) press('KeyT')
  }
  const held = (k) => Number(!!(keys.has('Key' + k) || (k === 'J' && controller?.rb) || (k === 'K' && controller?.lb)))
  function liftInput() {
    return (
      Number(controller?.raise || keys.has('ShiftLeft') || keys.has('ShiftRight')) -
      Number(
        controller?.lower ||
          keys.has('ControlLeft') ||
          keys.has('ControlRight') ||
          (keys.has('KeyX') && !keys.has('ShiftLeft') && !keys.has('ShiftRight')),
      )
    )
  }
  function mark(x, z, yaw, dt) {
    workPoint = { x, z, yaw }
    refresh(x, z, 9)
    dustClock -= dt
    if (dustClock <= 0) {
      puff(x, T.height(x, z) + 0.2, z, 0.65, 0, 0)
      dustClock = 0.09
    }
  }
  function handleEquipment(a, dt) {
    const truck = active === 4
    const click = keys.has('MouseWork')
    let amount = 0
    const lift = liftInput()
    if (truck) {
      // A latched bed pours continuously while raised. A click is a momentary pour.
      a.lift = clamp(a.lift + lift * dt * 1.35, 0, 1)
      const aim = held('J') || click ? 1 : a.lift
      a.tool.rotation.x = THREE.MathUtils.damp(a.tool.rotation.x, -aim * 0.94, 6, dt)
      const rate = clamp((-a.tool.rotation.x - 0.14) / 0.8, 0, 1)
      const x = a.x - Math.sin(a.yaw) * 3.65,
        z = a.z - Math.cos(a.yaw) * 3.65
      pointer.position.set(x, T.height(x, z) + 0.18, z)
      a.load.scale.y = 1.25 - rate * 0.74
      if (rate > 0) amount = ground.spill(x, z, rate * dt * (wide ? 36 : 20), wide)
      if (amount) {
        stream.emit(
          a.x - Math.sin(a.yaw) * 3,
          T.height(a.x, a.z) + 1.55,
          a.z - Math.cos(a.yaw) * 3,
          a.yaw + Math.PI,
          wide ? 2.45 : 0.9,
          amount,
        )
        mark(x, z, a.yaw, dt)
      } else finish()
      return
    }
    reach = clamp(reach + (held('U') - held('O')) * dt * 1.8, -Math.PI, Math.PI)
    a.deck.rotation.y = reach
    a.extension = clamp(a.extension + (held('I') - held('Q')) * dt, -0.45, 0.42)
    a.stick.rotation.x = -a.extension
    if (!click) digging = false
    else if (!digging) digging = bucket > 0.05 ? 'drop' : 'dig'
    const cut = held('K') || digging === 'dig',
      drop = held('J') || digging === 'drop'
    a.lift = clamp(a.lift + lift * dt * 1.15, -0.65, 1)
    if (cut && !lift) a.lift = Math.max(-0.65, a.lift - dt * 1.8)
    a.tool.rotation.x = THREE.MathUtils.damp(a.tool.rotation.x, -a.lift * 0.52, 9, dt)
    a.bucketMesh.rotation.x = THREE.MathUtils.damp(a.bucketMesh.rotation.x, drop ? 0.87 : cut ? -0.38 : -0.2, 9, dt)
    // Project the bucket joint through the articulated arm onto the height field.
    const theta = a.tool.rotation.x,
      phi = a.stick.rotation.x
    const y = -3.66 * Math.cos(phi) - 0.97 * Math.sin(phi) + 3.06
    const z0 = -3.66 * Math.sin(phi) + 0.97 * Math.cos(phi) + 2.93
    const dist = 0.56 + y * Math.sin(theta) + z0 * Math.cos(theta)
    const angle = a.yaw + reach
    const x = a.x + Math.sin(angle) * dist - 0.19 * Math.cos(angle),
      z = a.z + Math.cos(angle) * dist + 0.19 * Math.sin(angle)
    const tip = T.height(a.x, a.z) + 1.57 + y * Math.cos(theta) - z0 * Math.sin(theta) - 0.98
    if (!cut && !drop && msg === 'Arm senken oder näher heranfahren') msg = ''
    pointer.position.set(x, T.height(x, z) + 0.16, z)
    if (cut && bucket < 11.999) {
      amount = ground.scoop(x, z, 12 - bucket, tip, dt)
      bucket = clamp(bucket + amount, 0, 12)
      msg = amount ? '' : 'Arm senken oder näher heranfahren'
    } else if (drop && bucket > 0.001) {
      amount = ground.spill(x, z, Math.min(bucket, dt * 9))
      stream.emit(x, Math.max(tip + 0.3, T.height(x, z) + 0.45), z, angle, 0.84, amount)
      bucket = clamp(bucket - amount, 0, 12)
      msg = ''
    } else if (cut || drop) msg = cut ? 'Schaufel voll · J entladen' : 'Schaufel leer · K graben'
    a.load.scale.y = 0.01 + bucket / 22
    if (amount) mark(x, z, angle, dt)
    else finish()
  }
  function assist(a, dt) {
    const mode = held('H') ? 2 : form
    const down = keys.has('ControlLeft') || keys.has('ControlRight') || keys.has('KeyX') || controller?.lb
    const up = keys.has('ShiftLeft') || keys.has('ShiftRight') || keys.has('MouseWork') || controller?.rb
    const dir = down ? -1 : up || held('H') ? 1 : 0
    const x = a.x + Math.sin(a.yaw)*4.45, z = a.z + Math.cos(a.yaw)*4.45
    a.deck.rotation.y = 0
    a.stick.rotation.x = 0
    a.load.scale.y = .01 + bucket/22
    a.bucketMesh.rotation.x = THREE.MathUtils.damp(a.bucketMesh.rotation.x,dir*.4,9,dt)
    if (!dir || (brush && (brush.mode !== mode || brush.dir !== dir))) finish()
    if (dir && !brush) {
      brush = rampStroke(T,x,z,a.yaw,mode)
      brush.dir = dir
      workPoint = {x,z,yaw:a.yaw}
      msg = ''
    }
    const point = brush || {x,z}
    if (brush) {
      sculpt(brush,dir,dt,write)
      refresh(point.x,point.z,brush.radius+2)
      dustClock -= dt
      if (dustClock <= 0) {
        puff(point.x,T.height(point.x,point.z)+.18,point.z,.55,0,0)
        dustClock = .1
      }
    }
    const y = T.height(point.x,point.z)
    a.tool.rotation.x = THREE.MathUtils.damp(a.tool.rotation.x,clamp((T.height(a.x,a.z)-y-.18)/4,-.54,.32),9,dt)
    pointer.position.set(point.x,y+.12,point.z)
  }
  function edit(a, dt) {
    if (!lab && active === 2 && easy) return assist(a,dt)
    if (!lab && active !== 3) return handleEquipment(a, dt)
    if (!lab) {
      a.lift = clamp(a.lift + liftInput() * dt * 1.1, -0.68, 1)
      a.tool.position.y = a.lift * 0.63
      const x = a.x + Math.sin(a.yaw) * 3,
        z = a.z + Math.cos(a.yaw) * 3
      if (a.lift < -0.03 && !held('J') && !held('K') && !held('H')) {
        pointer.position.set(x, T.height(x, z) + 0.16, z)
        const height =
          T.height(a.x, a.z) +
          a.lift +
          1.5 *
            (T.height(a.x + Math.sin(a.yaw), a.z + Math.cos(a.yaw)) -
              T.height(a.x - Math.sin(a.yaw), a.z - Math.cos(a.yaw)))
        const pushed = ground.blade(x, z, a.yaw, height, Math.max(0, a.speed * dt))
        if (pushed) mark(x, z, a.yaw, dt)
        else finish()
        return
      }
    }
    const angle = a.yaw
    const x = lab ? 0 : a.x + Math.sin(angle) * 3,
      z = lab ? a.z + 4 : a.z + Math.cos(angle) * 3
    pointer.position.set(x, T.height(x, z) + 0.23, z)
    const push = held('J'),
      cut = held('K'),
      smooth = held('H') || keys.has('MouseWork')
    const on = push || cut || smooth
    a.tool.rotation.x = THREE.MathUtils.lerp(a.tool.rotation.x, lab ? (on ? 0.05 : -0.26) : 0, dt * 6)
    if (!on) {
      finish()
      return
    }
    dustClock -= dt
    if (dustClock <= 0) {
      puff(x, T.height(x, z) + 0.18, z, 0.8, 0, 0)
      dustClock = 0.09
    }
    msg = ''
    if (!lab) workPoint = { x, z, yaw: angle }
    const radius = lab ? 11 : profile === 1 ? 25 : 17

    for (let Z = Math.floor(z - radius); Z <= z + radius; Z++)
      for (let X = Math.floor(x - radius); X <= x + radius; X++) {
        const dx = X - x,
          dz = Z - z,
          i = T.cell(X, Z)
        if (i < T.nx || i >= T.H.length - T.nx) continue
        let f = Math.max(0, 1 - Math.hypot(dx, dz) / radius) ** 1.5
        if (lab) {
          const along = lab ? (z > 35 + levels[level][1] / 2 ? -dz : dz) : dx * Math.sin(angle) + dz * Math.cos(angle)
          const side = lab ? dx : dx * Math.cos(angle) - dz * Math.sin(angle)
          f = clamp((5 - Math.abs(side)) / 2, 0, 1) * clamp(1 + along / 10, 0, 1) * clamp(1 - along / 3, 0, 1)
        }
        if (!lab) {
          const d = dx * Math.sin(angle) + dz * Math.cos(angle),
            side = dx * Math.cos(angle) - dz * Math.sin(angle)
          const shape =
            profile === 0
              ? // Blend the added soil into the lip without doubling its launch angle.
                (0.5 + 0.5 * Math.cos(Math.PI * clamp(-d / 18, 0, 1))) * clamp(1 - d / 6, 0, 1)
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
        let amount = dt * f * (smooth ? (avg - before) * 10 : (push - cut) * 1.8)
        write(i, before + amount)
      }
    refresh(x, z, radius + 4)
  }
  function step(dt, inp) {
    stream.step(dt)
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
        airborne ??= { x: b.x, z: b.z, t: 0, path: [] }
        if (airborne.path.length < 300) airborne.path.push({ x: b.x, y: b.y, z: b.z })
        airborne.t += dt
      } else if (airborne) {
        const dist = Math.hypot(b.x - airborne.x, b.z - airborne.z)
        if (dist > 5) {
          msg = dist.toFixed(1) + ' m · ' + airborne.t.toFixed(2) + ' s Airtime' + (dist > record ? ' · Bestweite' : '')
          record = Math.max(dist, record)
          survey.record(airborne.path)
        }
        airborne = null
      }
      return false
    }
    const a = actors[active]
    const lastYaw = a.yaw
    const grade = T.height(a.x + Math.sin(a.yaw), a.z + Math.cos(a.yaw)) - T.height(a.x, a.z)
    let d = 0
    if (active === 2 && easy && brush) {
      a.speed = 0
    } else if (active && !lab) {
      d = drive(
        a,
        active,
        inp.throttle || 0,
        inp.steer || 0,
        grade,
        active === 2 ? bucket / 12 : active === 3 ? Math.max(0, -a.lift) : a.lift,
        dt,
      )
      if (d || lastYaw !== a.yaw) a.tread?.(d, a.yaw - lastYaw)
    } else {
      a.yaw += (inp.steer || 0) * dt * 2.4
      a.speed = THREE.MathUtils.lerp(a.speed || 0, (inp.throttle || 0) * 5, dt * 6)
      d = a.speed * dt
    }
    a.x = clamp(a.x + Math.sin(a.yaw) * d, T.x0 + 4, T.x0 + T.nx - 4)
    a.z = clamp(a.z + Math.cos(a.yaw) * d, T.z0 + 4, T.z0 + T.nz - 4)
    audio.motor(36 + Math.abs(a.speed) * 4 + 15 * (held('J') + held('K')), active ? 0.043 : 0)
    if (active) {
      edit(a, dt)
      for (const w of a.wheels) w.rotation.x += d / 0.61
    }
    return true
  }
  function render(dt) {
    const ride = run || active === 1,
      a = actors[active]
    for (const v of actors.slice(2)) {
      v.body.position.set(v.x, T.height(v.x, v.z), v.z)
      const h = (d) => T.height(v.x + d * Math.sin(v.yaw), v.z + d * Math.cos(v.yaw))
      const across = (d) => T.height(v.x + d * Math.cos(v.yaw), v.z - d * Math.sin(v.yaw))
      v.body.rotation.set(-Math.atan2(h(1) - h(-1), 2), v.yaw, Math.atan2(across(1) - across(-1), 2), 'YXZ')
    }
    shadows.update()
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
    stage.classList.toggle('mx-working', !ride && !lab)
    if (!lab && !ride && active) {
      pointer.material.color.setHex(
        active === 2 ? (bucket > 0 ? 0x88f8bd : 0xffc448) : active === 4 ? 0xf9a942 : 0x9acfff,
      )
      pointer.scale.setScalar(active === 2 && easy ? 2 : active === 4 && wide ? 1.85 : 1)
    }
    if (active > 1 && !lab && !ride) {
      const p = pointer.geometry.attributes.position
      for (let i = 0; i < p.count; i++) {
        const x = pointer.position.x + p.getX(i) * pointer.scale.x
        const z = pointer.position.z - p.getY(i) * pointer.scale.y
        p.setZ(i, (T.height(x, z) + 0.13 - pointer.position.y) / pointer.scale.z)
      }
      p.needsUpdate = true
      pointer.frustumCulled = false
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
        view.update(a, active === 4, dt, controller)
      } else {
        camera.position.set(x, Math.max(y + (active ? 6 : 1.74), T.height(x, z) + 1.5), z)
        camera.lookAt(u, y + 1.5, v)
      }
    }
    survey.draw(dt, !lab && active > 1 ? workPoint || a : null, sections[selected]?.name || 'Baulinie')
    const label = lab
      ? 'JUMP LAB   ' + (level + 1) + '/6   ·   ' + levels[level][0] + ' km/h   ·   ' + levels[level][1] + ' m'
      : (park.name || 'TRACK BUILDER') +
        '   /   ' +
        names[active] +
        (active > 1 ? ' · ' + Math.round(Math.abs(a.speed || 0) * 3.6) + ' km/h' : '') +
        (active === 4
          ? ' · Mulde ' + Math.round((-a.tool.rotation.x / 0.94) * 100) + '% · ' + (wide ? 'Breit' : 'Punkt')
          : '') +
        (active === 3 ? ' · G ' + shapes[profile] + ' · Schild ' + Math.round(a.lift * 100) + ' cm' : '') +
        (active === 2 && easy ? ' · Einfach · ' + forms[form] : active === 2 ? ' · Profi · ' + bucket.toFixed(1) + ' / 12 m³' : '')
    const hint = lab
      ? 'G Absprung / Landung   ·   J erhöhen   K senken   ·   T testen   ·   B/N Level'
      : active === 0
        ? 'WASD laufen   ·   ' + (nearest() > 0 ? 'E ' + names[nearest()] : '1 Bike   2 Bagger   3 Raupe   4 Kipper')
        : active === 1
          ? 'E absteigen   ·   WASD fahren'
          : active === 2
            ? easy ? 'Klick / Shift höher · Strg tiefer · G Form · H glätten · Z zurück' : 'K graben · J leeren · U/O drehen · I/Q Reichweite · Shift/Strg Arm ↑↓'
            : active === 3
              ? 'Shift/Strg Schild ↑↓ · W schieben · H glätten · J/K Profil ±'
              : 'Shift/Strg Mulde ↑↓ · G Streubreite · J kurz schütten'
    const line =
      label +
      '    ' +
      msg +
      '\n' +
      (run
        ? 'Testfahrt'
        : hint +
          '\nZ zurück   Shift+Entf Reset   ' +
          (lab
            ? 'W/S Werkzeug bewegen'
            : 'V/L sichern/laden · B/N Sprung · T testen · Y zurück' +
              (active > 1 ? '\nRechts ziehen · Mausrad Zoom · C Draufsicht · E aussteigen' : '')))
    const guidance =
      active === 2
        ? easy ? 'N zum Sprung · Halten bis die Höhe passt · T testen · Y zurück' : 'Linksklick halten zum Graben, loslassen und erneut halten zum Leeren.'
        : active === 3
          ? 'Schild absenken und vorwärts schieben. G wechselt das Bauprofil.'
          : 'Mit angehobener Mulde fahren. Zum Stoppen die Mulde senken.'
    const output = lab
      ? line
      : active > 1
        ? label +
          '\n' +
          hint +
          '\n' +
          (msg ? msg + ' · ' : '') +
          'T Probefahrt · B/N Sprung · C Ansicht · F1 Hilfe' + (active===2 ? (easy ? ' · F2 Profi' : ' · F2 Einfach') : '') +
          (help
            ? '\n' +
              guidance +
              '\nRechts ziehen · Rad zoomen · Pos1 zurück · X statt Strg\nWASD fahren · E aussteigen · Z zurück · V/L sichern/laden'
            : '')
        : active === 1
          ? label + ' · ' + msg + '\nE absteigen · T erneut · Y zur Maschine'
          : line
    let shown = output
    if (controller?.pad) {
      if (lab) shown = label + ' · ' + msg + '\nY Seite · LB/RB formen · A testen · ← → Level'
      else if (active===2) shown = label + (easy
        ? '\nRB höher · LB tiefer · X Form · ↓ zurück · R3 Profi'
        : '\nLB graben · RB leeren · ↑ ↓ Arm · R3 Einfach') + '\n← → Sprung · A testen · Y Kamera · B aussteigen'
      else if (!active) shown = label + '\nA einsteigen · L3 Fahrzeug wechseln'
      else if (active === 1) shown = label + ' · ' + msg + '\n← zurück zur Maschine · L3 wechseln'
      else
        shown =
          label + '\n↑ ↓ Höhe · LB/RB Werkzeug · Y Ansicht · L3 wechseln\n← → Sprung · A Probefahrt · B aussteigen'
    }
    if (panel.textContent !== shown) panel.textContent = shown
    return !ride
  }
  return {
    step,
    pad,
    compact,
    render,
    get working() {
      return driving()
    },
    get test() {
      return run
    },
    get speed() {
      return levels[level][0] / 3.6
    },
    dispose() {
      stream.dispose()
      survey.dispose()
      shadows.dispose()
      stage.classList.remove('mx-working')
      overlayStyle.remove()
      view.dispose()
      for (const a of actors.slice(2)) a.wear.dispose()
      panel.remove()
      removeEventListener('keydown', keydown)
      removeEventListener('keyup', up)
      removeEventListener('blur', blur)
    },
  }
}
