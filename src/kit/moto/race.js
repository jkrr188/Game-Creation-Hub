// Rennen: KI-Fahrer auf der Ideallinie (Gummiband, verschiedene Stärke, springen, stürzen, steigen wieder auf),
// Aufzeichnung aller Fahrer (20 Hz) und TV-Wiederholung mit Regie (Streckenkameras mit Zoom, Sprung-Kamera von unten,
// Drohne, Heli). Alles ohne Rapier: Fahrer folgen der Strecke (Bogenlänge s + Seitenabstand d) über der Höhenkarte.
import * as THREE from 'three/webgpu'
import { buildBike, TEAMS } from './bike.js'

const clamp = (v, a, b) => Math.max(a, Math.min(b, v))
const wrap = a => Math.atan2(Math.sin(a), Math.cos(a))
const lerp = (a, b, k) => a + (b - a) * k
export const NAMES = ['Kowalski', 'Brandt', 'Rossi', 'Lindqvist', 'Moreau', 'Novak', 'Huber', 'Jansen']

// Roost: Hinterrad schleudert Dreck als Fächer nach hinten oben (feine Krümel + ein paar Brocken), in Kurven
// nach außen. dust = dazu eine weiche Staubfahne (teurer: ein Sprite je Wolke, auf Niedrig weglassen).
// Nur Math.random – der Zufall der Rennen (rnd) bleibt unberührt.
const dustHex = new Map()
export function roostFx(fx, col, { x, y, z, yaw, v, side = 0, k = 1, dust = false }) {
  const bx = -Math.sin(yaw), bz = -Math.cos(yaw), lx = Math.cos(yaw), lz = -Math.sin(yaw), back = 3.5 + v * 0.16, sw = side * (1.5 + v * 0.06)
  const at = { x: x + bx * 0.85, y: y + 0.18, z: z + bz * 0.85 }
  fx.spawn(at, { n: Math.max(1, Math.round(3 * k)), color: col, speed: 1.9, size: 0.055, life: 0.7, up: 1.2, glow: false, gravity: 15, vel: { x: bx * back + lx * sw, y: 3.4, z: bz * back + lz * sw } })
  if (Math.random() < 0.7 * k) fx.spawn(at, { n: 1, color: col, speed: 1.4, size: 0.12, life: 0.9, up: 1.2, glow: false, gravity: 18, vel: { x: bx * back * 0.8 + lx * sw, y: 3.4, z: bz * back * 0.8 + lz * sw } })
  if (dust) {
    // Mitte über dem Boden und steigend, damit die große Wolke nicht hart am Boden abgeschnitten wird
    // feste helle Staubfarbe je Bodenfarbe (fx legt je Farbe ein Material an)
    if (!dustHex.has(col)) dustHex.set(col, new THREE.Color(col).lerp(new THREE.Color(0xd9cbb4), 0.55).getHex())
    fx.spawn({ x: at.x + bx * 0.6, y: y + 0.7, z: at.z + bz * 0.6 }, { n: 1, color: dustHex.get(col), speed: 0.9, size: 0.85 + v * 0.022, life: 1.6, up: 0.35, glow: false, gravity: -0.6, soft: true, grow: 3.1, vel: { x: bx * 1.5 + lx * sw * 0.6, y: 0.7, z: bz * 1.5 + lz * sw * 0.6 } })
  }
}

// Punkt auf der Strecke bei Bogenlänge s (beliebig, wird umgebrochen) und Seitenabstand d, glatt interpoliert.
// Achtung: ohne `out` wird immer dasselbe Objekt zurückgegeben – wer zwei Punkte gleichzeitig braucht, gibt eigene `out` mit.
export function trackFrame(T) {
  const N = T.N, L = T.L, shared = { x: 0, z: 0, yaw: 0, k: 0, i: 0 }
  return (s, d = 0, out = shared) => {
    s = ((s % L) + L) % L
    let i = Math.min(N - 1, Math.floor(s / L * N))
    while (i < N - 1 && T.pts[i + 1].s <= s) i++
    while (i > 0 && T.pts[i].s > s) i--
    const a = T.pts[i], b = T.pts[(i + 1) % N], sb = i + 1 < N ? b.s : L, k = clamp((s - a.s) / Math.max(1e-3, sb - a.s), 0, 1)
    const yaw = a.yaw + wrap(b.yaw - a.yaw) * k, x = lerp(a.x, b.x, k), z = lerp(a.z, b.z, k)
    out.x = x + Math.cos(yaw) * d; out.z = z - Math.sin(yaw) * d; out.yaw = yaw; out.k = a.k; out.i = i
    return out
  }
}

// Pose-Zustand eines Fahrers (für Bild und Aufzeichnung): Motorrad-Lage + Körperhaltung + gestürzter Fahrer
export const POSE_KEYS = ['x', 'y', 'z', 'yaw', 'pitch', 'roll', 'steer', 'sus', 'wh', 'lift', 'fork', 'shock', 'weight', 'stand', 'tp', 'lean', 'shift', 'dab', 'dabSide', 'legsOut', 'trick', 'side', 'crash', 'rx', 'ry', 'rz', 'rrx', 'rry', 'rrz', 'speed', 'gas', 'land', 'air', 'whip']
export const newPose = () => Object.fromEntries(POSE_KEYS.map(k => [k, 0]))
const E = new THREE.Euler(0, 0, 0, 'YXZ'), MASS = 0.95, qUp = new THREE.Quaternion(), vA = new THREE.Vector3(), vB = new THREE.Vector3()
// Griffe am Lenker eines eigenen Modells ausmessen (Motorrad-Raum): äußerstes Ende je Seite, davon die hinterste Stange
// (Handschützer und Hebel liegen davor). Ergebnis je Seite { at: Griffmitte, axis: Stangenrichtung nach +x } oder null.
function findGrips(parts) {
  const pts = [], out = {}, mean = list => list.reduce((a, v) => a.add(v), new THREE.Vector3()).divideScalar(list.length)
  for (const p of parts) p.traverse(o => {
    const a = o.isMesh && o.geometry.attributes.position
    for (let i = 0; i < (a ? a.count : 0); i++) { const v = new THREE.Vector3().fromBufferAttribute(a, i).applyMatrix4(o.matrixWorld); if (v.y > 0.85 && Math.abs(v.x) > 0.15) pts.push(v) }
  })
  for (const s of [-1, 1]) {
    const own = pts.filter(v => v.x * s > 0); if (own.length < 6) return null
    const edge = own.reduce((m, v) => Math.max(m, v.x * s), 0), tip = own.filter(v => v.x * s > edge - 0.04), back = tip.reduce((m, v) => Math.min(m, v.z), 9) // reduce: feine Modelle haben zu viele Ecken für Math.max(...)
    const end = mean(tip.filter(v => v.z < back + 0.05)), usual = new THREE.Vector3(s * 0.963, 0.053, -0.267).normalize()
    const inner = own.filter(v => { const d = edge - v.x * s; return d > 0.07 && d < 0.17 && Math.hypot(v.y - end.y, v.z - end.z) < 0.05 })
    const dir = inner.length >= 3 ? end.clone().sub(mean(inner)).normalize() : usual.clone()
    if (dir.x * s < 0.9) dir.copy(usual); else dir.add(usual).normalize()
    const at = end.clone().addScaledVector(dir, -0.062)
    if (edge < 0.25 || edge > 0.55 || at.y > 1.35 || at.z < 0 || at.z > 0.6) return null
    out[s] = { at, axis: dir.multiplyScalar(s) }
  }
  return out
}
// Eigenes Modell lenkbar machen: Gruppen fork… (mit front_wheel…) und throttle… (Lenker) hängen danach an einem Drehpunkt
// in der Lenkachse (durch die Vorderachse, 26° nach hinten geneigt). Vor dem Einhängen ins Motorrad aufrufen.
export function steerPivot(model, obj) {
  obj.updateMatrixWorld(true)
  const parts = []; let wheel = null
  obj.traverse(o => {
    if (!wheel && /^front_wheel/.test(o.name)) wheel = o
    if (!/^(fork|throttle|front_wheel)/.test(o.name)) return
    for (let q = o.parent; q; q = q.parent) if (parts.includes(q)) return
    parts.push(o)
  })
  if (!wheel) return
  const at = new THREE.Box3().setFromObject(wheel).getCenter(new THREE.Vector3()), axis = new THREE.Vector3(0, Math.cos(0.45), -Math.sin(0.45))
  model.bars.userData.grips = findGrips(parts)
  const pivot = new THREE.Group(); pivot.name = 'lenkung'; pivot.position.copy(obj.worldToLocal(at.clone())); obj.add(pivot); pivot.updateMatrixWorld(true)
  for (const p of parts) pivot.attach(p)
  model.steer = { pivot, axis: axis.clone().transformDirection(new THREE.Matrix4().copy(obj.matrixWorld).invert()) }
  model.bars.userData.steer = { at, axis } // Hände folgen derselben Achse
}
// Pose auf das 3D-Modell legen. root = Welt-Gruppe (gestürzter Fahrer fliegt dort getrennt)
export function applyPose(model, st, dt, root, clock = 0) {
  const m = model.bike
  // Raise the chassis around the rear axle, including during a replay.
  const lift = st.lift || 0, fork = st.fork || 0, shock = st.shock || 0
  const pitch = st.pitch + st.wh + lift - (fork - shock) * .32
  m.position.set(st.x, st.y - st.sus * .6 - (fork + shock) * .18, st.z)
  m.quaternion.setFromEuler(E.set(-pitch, st.yaw, st.roll))
  // Whip: um den Schwerpunkt kippen statt um die Reifen – die Räder schwingen seitlich hoch, der Fahrer bleibt in der Flugbahn
  const whip = st.whip || 0, wa = Math.min(1, Math.abs(whip)), hang = Math.min(1, wa * 2.5)
  if (hang > 0) {
    vB.set(0, MASS, 0).applyQuaternion(m.quaternion)
    m.position.addScaledVector(vA.set(0, MASS, 0).applyQuaternion(qUp.setFromEuler(E.set(-pitch, st.yaw, 0))).sub(vB), hang)
  }
  if (lift > 0) {
    if (!model.axle) {
      const wheel = model.spin?.find(o => o.name.startsWith('rear_wheel'))
      model.axle = wheel ? m.worldToLocal(wheel.getWorldPosition(new THREE.Vector3())) : new THREE.Vector3(0, .35, -.7)
    }
    const { y, z } = model.axle
    const sin = Math.sin(pitch) - Math.sin(st.pitch), cos = Math.cos(pitch) - Math.cos(st.pitch)
    const forward = y * sin - z * cos
    m.position.x += forward * Math.sin(st.yaw)
    m.position.z += forward * Math.cos(st.yaw)
    m.position.y -= y * cos + z * sin
  }
  // Im Whip zeigt der Lenker dagegen, also weiter in Flugrichtung
  const bar = st.steer * 0.3 * (1 - wa) - whip * 0.5
  model.bars.rotation.y = bar; model.steer?.pivot.quaternion.setFromAxisAngle(model.steer.axis, bar); model.wf.rotation.x += st.speed * dt * 3; model.wr.rotation.x += st.speed * dt * 3
  model.wf.position.y = 0.35 + st.sus * 0.6 - st.wh * 0.75 + fork*.4; model.wr.position.y = 0.35 + st.sus * 0.6 + st.wh * 0.7 + shock*.4
  model.federung?.() // Werksbike: Gabel und Schwinge folgen den Rädern
  if (model.spin) for (const w of model.spin) w.rotateX(-st.speed * dt * 3)
  const r = model.rider
  if (st.crash > 0.5) {
    if (r.parent !== root) root.add(r)
    r.position.set(st.rx, st.ry, st.rz); r.rotation.set(st.rrx, st.rry, st.rrz)
    model.pose({ crash: true, t: clock })
  } else {
    if (r.parent !== m) m.add(r)
    model.pose({ whip, look:st.steer * (1 - wa), lift, weight:st.weight, stand: st.stand, pitch: st.tp, lean: st.lean * (1 - wa), shift: st.shift * (1 - wa), dab: st.dab, dabSide: st.dabSide, legsOut: st.legsOut, trick: st.trick, side: st.side, crouch: Math.min(1, Math.max(0, st.sus) * 1.5 + Math.max(0, fork + shock) * 1.3 + (st.land || 0) * .52) })
  }
}

// ---------- KI-Gegner ----------
// Jeder Fahrer hat eine eigene Linie (Spur + innen/außen in Kurven, wechselt langsam), eigenes Können (±6 %),
// eigenes Sprung-Tempo und macht ab und zu Fehler. Fahrer halten Abstand zueinander und zum Spieler.
// Charakter reihum (r.art): 0 Angreifer (zieht schnell vorbei, patzt öfter) · 1 Verteidiger (macht vor dir die Linie zu) ·
// 2 Showfahrer (jeder Sprung mit Whip). Dazu Windschatten auf Geraden und Können je Stufe (spec.rules.difficulty).
// K.O.-Rennen: r.out = Runde, in der er rausfliegt (rollt an den Rand aus), r.weg = danach nicht mehr da.
const KOENNEN = { leicht: 0.95, normal: 1, schwer: 1.045 }
export function createRivals({ T, B, spec, root, startS, gateS, slots, rnd, fx, audio, dirt, n, lo = () => false }) {
  const at = trackFrame(T), H = T.height, W = T.W, L = T.L, N = T.N
  const fP = { x: 0, z: 0, yaw: 0, k: 0, i: 0 }, fA = { ...fP }, fB = { ...fP } // eigene Punkte für pose() (at() teilt sonst ein Objekt)
  // Tempo-Profil der Ideallinie: Kurven nach Seitenhalt, vor Sprüngen auf Planungstempo, rückwärts bremsen
  const prof = new Float32Array(N), top = B.topSpeed * 0.9, jumpZone = new Uint8Array(N)
  for (let i = 0; i < N; i++) { const k = Math.abs(T.pts[i].k); prof[i] = k > 1e-4 ? Math.min(top, T.cornerV ? T.cornerV(k) : Math.sqrt(15 / k)) : top }
  const ramp = new Float32Array(N) // track.skill: geplantes Tempo auf der Rampe (waagrecht), damit die KI genau im Landehang landet
  for (const f of T.feats) {
    if (!f.v0) continue
    const cap = f.type === 'double' ? f.v0 * 1.02 : f.v0
    if (f.max) for (let u = 0; u < f.up; u += 0.25) ramp[Math.floor((f.s + u) / L * N) % N] = lerp(f.v0, f.vLip * Math.cos(f.theta), u / f.up)
    for (let s = f.s - (f.max ? 6 : 16); s < f.s + (f.up || 0); s += 0.5) { const i = Math.floor((((s % L) + L) % L) / L * N) % N; prof[i] = Math.min(prof[i], cap); jumpZone[i] = 1 }
  }
  for (const f of T.feats) if (f.type === 'whoops' || f.type === 'rollers') for (let s = f.s; s < f.end; s += 0.5) { const i = Math.floor(s / L * N) % N; prof[i] = Math.min(prof[i], 24) }
  for (let pass = 0; pass < 2; pass++) for (let j = N - 1; j >= 0; j--) { const i = j, nx = (j + 1) % N; prof[i] = Math.min(prof[i], Math.sqrt(prof[nx] * prof[nx] + 2 * 11 * (L / N))) }
  const firstTurn = (() => { for (let i = Math.floor(startS / L * N); i < N; i++) if (Math.abs(T.pts[i].k) > 1e-4) return T.pts[i].s; return startS + 40 })()
  const LANES = [-2.6, 2.2, -0.9, 3.0, 0.8], SKILL = [1.04, 0.97, 1.01, 0.94, 0.99]
  const riders = [], koennen = KOENNEN[spec.rules?.difficulty] ?? 1
  for (let k = 0; k < n; k++) {
    const team = TEAMS[1 + (k % (TEAMS.length - 1))], num = [12, 23, 41, 5, 88, 31][k % 6]
    const model = buildBike({ team, number: num, dash: false, werk: !!spec.bike?.werk && !spec.race?.models?.length })
    root.add(model.bike)
    const skill = (SKILL[k] ?? 0.98) + (rnd() - 0.5) * 0.03
    riders.push({ k, art: k % 3, out: 0, outT: 0, weg: false, team, num, name: NAMES[k % NAMES.length], model, st: newPose(), skill, lane: LANES[k] ?? (rnd() - 0.5) * 5, line: k % 2 ? 1 : -1,
      jumpK: 0.98 + rnd() * 0.06, phase: rnd() * 6.3, mistakeT: 0, nextMistake: 6 + rnd() * 14,
      s: gateS - 1.0, d: slots[k + 1] ?? 0, v: 0, y: 0, vy: 0, air: false, airT: 0, crashT: 0, rider: null, bikeC: null, finish: null, style: 0, styleAmt: 0, lapStart: 0, laps: 0, holeshot: false })
  }
  function reset() { for (const r of riders) { Object.assign(r, { s: gateS - 1.0, d: slots[r.k + 1] ?? 0, v: 0, vy: 0, air: false, airT: 0, crashT: 0, rider: null, bikeC: null, finish: null, mistakeT: 0, out: 0, outT: 0, weg: false }); const p = at(r.s, r.d); r.y = H(p.x, p.z); pose(r, 0, 0) } }
  const slope = (s, d) => { const a = at(s - 0.35, d), ya = H(a.x, a.z), b = at(s + 0.35, d); return (H(b.x, b.z) - ya) / 0.7 }
  function crash(r) {
    if (r.crashT > 0) return
    r.crashT = 2.6; const p = at(r.s, r.d), yaw = p.yaw, px = p.x, pz = p.z
    r.rider = { x: px, y: r.y + 1.2, z: pz, vx: Math.sin(yaw) * r.v * 0.7 + (rnd() - 0.5) * 3, vy: 5 + rnd() * 2, vz: Math.cos(yaw) * r.v * 0.7 + (rnd() - 0.5) * 3, rx: 0, ry: yaw, rz: 0 }
    // Motorrad überschlägt sich, rutscht auf der Seite aus
    r.bikeC = { x: px, y: r.y, z: pz, vx: Math.sin(yaw) * r.v * 0.55, vy: 3 + rnd() * 2, vz: Math.cos(yaw) * r.v * 0.55, yaw, pitch: 0, pv: 6 + rnd() * 5, roll: 0, side: rnd() < 0.5 ? -1 : 1 }
    r.v *= 0.3; fx.spawn({ x: px, y: r.y + 0.3, z: pz }, { n: 10, color: dirt(), speed: 4, size: 0.5, life: 1.2, up: 1.5, glow: false, gravity: 0, soft: true, grow: 3 })
  }
  const gapOf = (a, b) => { let ds = a - b; ds -= Math.round(ds / L) * L; return ds }
  // ctx: { go (Gatter offen), others: [{ s, d, v, me? }], player: { prog }, raceT, laps }
  function step(dt, ctx) {
    for (const r of riders) {
      if (r.weg) continue
      if (r.out && (r.outT += dt) > 4.5) { r.weg = true; continue }
      const p0 = at(r.s, r.d), idx = p0.i, k0 = p0.k
      if (r.crashT > 0) {
        r.crashT -= dt; const q = r.rider
        q.vy -= 14 * dt; q.x += q.vx * dt; q.y += q.vy * dt; q.z += q.vz * dt; q.rx += dt * 7; q.rz += dt * 4
        if (q.y < H(q.x, q.z) + 0.3) { q.y = H(q.x, q.z) + 0.3; q.vy = Math.abs(q.vy) * 0.35; q.vx *= 0.6; q.vz *= 0.6 }
        const c = r.bikeC
        if (c) {
          c.vy -= 14 * dt; c.x += c.vx * dt; c.y += c.vy * dt; c.z += c.vz * dt; c.pitch += c.pv * dt
          const g = H(c.x, c.z) + 0.3
          if (c.y < g) { c.y = g; c.vy = Math.abs(c.vy) * 0.3; c.vx *= 0.75; c.vz *= 0.75; c.pv *= 0.5 }
          if (c.y <= g + 0.05) { const fr = Math.exp(-dt * 2.5); c.vx *= fr; c.vz *= fr; c.pv *= Math.exp(-dt * 6) }
          c.roll += (c.side * 1.45 - c.roll) * Math.min(1, dt * 5)
        }
        r.v = Math.max(0, r.v - 14 * dt)
        if (r.crashT <= 0) { // aufsteigen: wieder auf die Strecke, ein Stück hinter dem Motorrad
          r.rider = null; r.air = false; r.v = 2
          if (c) { const ni = T.near[T.cell(c.x, c.z)]; if (ni >= 0) r.s += gapOf(T.pts[ni].s, ((r.s % L) + L) % L) }
          r.bikeC = null; const p = at(r.s, r.d); r.y = H(p.x, p.z)
        }
        continue
      }
      // Zielgeschwindigkeit: Profil × Können × Gummiband (sanft: vorne höchstens 7 % langsamer, hinten 7 % schneller)
      const gap = r.s - (ctx.player?.prog ?? r.s), rb = gap > 0 ? 1 - clamp(gap / 320, 0, 0.07) : 1 + clamp(-gap / 300, 0, 0.07)
      let vt = r.out ? 5 : ctx.go && !r.finish ? prof[idx] * r.skill * koennen * rb * (jumpZone[idx] ? r.jumpK : 1) : r.finish ? 9 : 0
      // Fahrfehler: kurz aus dem Rhythmus (verbremst, Linie verpasst)
      if (ctx.go && !r.finish && !r.air) {
        r.nextMistake -= dt * (r.art === 0 ? 1.25 : r.art === 1 ? 0.8 : 1)
        if (r.nextMistake <= 0) { r.mistakeT = 0.7 + rnd() * 0.9; r.nextMistake = 8 + rnd() * 18 * r.skill; r.mDir = rnd() < 0.5 ? -1 : 1 }
      }
      if (r.mistakeT > 0) { r.mistakeT -= dt; vt *= 0.8 }
      // Eigene Linie: Grundspur pendelt langsam, in Kurven innen oder außen, bei Fehlern weit raus
      const corner = clamp(Math.abs(k0) * 30, 0, 1) * Math.sign(k0 || 1)
      let dT = r.lane + Math.sin(r.s * 0.011 + r.phase) * 1.2 + r.line * corner * 2.6 + (r.mistakeT > 0 ? r.mDir * 1.8 : 0)
      // Nicht auffahren: langsamer Fahrer vor einem in der gleichen Spur → vorbei (innen/außen) oder dahinter bleiben
      for (const o of ctx.others) {
        if (o === r) continue
        if (o.weg) continue
        const ds = gapOf(o.s, r.s), dd = r.d - o.d
        if (!k0 && !jumpZone[idx] && ds > 4 && ds < 16 && Math.abs(dd) < 1.4) vt = Math.max(vt, Math.min(vt * 1.03, B.topSpeed)) // Windschatten
        if (r.art === 1 && o.me && !r.air && ds < -3 && ds > -13 && o.v > r.v - 1) dT = lerp(dT, o.d, 0.65) // Verteidiger macht zu
        if (ds > 0.5 && ds < 9 && Math.abs(dd) < 1.8 && o.v < r.v + 1.5) { dT = o.d + (Math.abs(o.d + 2.2) < Math.abs(o.d - 2.2) && o.d > -W + 3.4 ? -2.2 : 2.2); if (ds < 3.2) vt = Math.min(vt, o.v * 0.99) }
      }
      if (r.out) dT = (r.d < 0 ? -1 : 1) * W // ausgeschieden: an den Rand
      dT = clamp(dT, -W + 1.1, W - 1.1)
      const quer = (r.art === 0 ? 3.4 : 2.6) * dt
      if (!r.air && ctx.go) r.d += clamp(dT - r.d, -quer, quer)
      // Abstand halten: nebeneinander nie ineinander (Spieler mindestens 1,2 m seitlich)
      for (const o of ctx.others) {
        if (o === r || o.weg || (o.crashT > 0)) continue
        const ds = gapOf(o.s, r.s), dd = r.d - o.d, minD = o.me ? 1.25 : 1.3
        if (Math.abs(ds) < 2.3 && Math.abs(dd) < minD) {
          const sgn = dd !== 0 ? Math.sign(dd) : (r.k % 2 ? 1 : -1)
          r.d += sgn * Math.min(3 * dt, minD - Math.abs(dd))
          if (!o.me) o.d -= sgn * Math.min(3 * dt, minD - Math.abs(dd)) * 0.5
          if (Math.abs(ds) < 1.2) { if (ds > 0) r.v = Math.min(r.v, o.v + 0.3); if (!r.air && r.v > 6 && rnd() < dt * 3) fx.spawn({ x: p0.x, y: r.y + 0.2, z: p0.z }, { n: 1, color: dirt(), speed: 1.5, size: 0.5, life: 0.7, up: 0.4, glow: false, gravity: 0, soft: true, grow: 2 }) }
        }
      }
      r.d = clamp(r.d, -W + 0.8, W - 0.8)
      const sl = slope(r.s, r.d), grav = -B.gravity * sl / Math.sqrt(1 + sl * sl)
      if (!r.air) {
        const engine = B.accel * (175 / (B.weight || 175)) * Math.max(0, 1 - r.v / Math.max(vt, 1))
        if (ramp[idx] && r.v > ramp[idx] * 0.65) r.v = lerp(r.v, ramp[idx] * r.jumpK, Math.min(1, dt * 8))
        else r.v += (r.v < vt ? engine : -Math.min(11, (r.v - vt) * 4)) * dt + grav * dt
        r.v = Math.max(0, r.v)
        const surf = sl * r.v, free = r.vy - B.gravity * dt, flying = r.v > 3 && free > surf + 0.12
        r.vy = flying ? free : surf
        r.s += r.v * dt; r.y += r.vy * dt
        const p = at(r.s, r.d), h = H(p.x, p.z)
        if (r.y - h > (flying ? 0.1 : 0.3)) { r.air = true; r.airT = 0; r.whipLeft = 1; const q = rnd(); r.style = q < 0.35 ? 1 : q < 0.55 ? 2 : q < 0.62 ? 3 : 0; r.styleAmt = 0.6 + rnd() * 0.5; if (r.art === 2 && !r.style) r.style = 1; if (r.art === 2) r.styleAmt = Math.min(1.15, r.styleAmt * 1.25) } // 1 Whip, 2 Scrub, 3 Superman
        else if (!flying || r.y < h) r.y = h
      } else {
        r.airT += dt; r.vy -= B.gravity * dt; r.s += r.v * dt; r.y += r.vy * dt
        const p = at(r.s, r.d), h = H(p.x, p.z), px = p.x, pz = p.z
        if (r.y <= h) {
          const impact = Math.max(0, -r.vy - Math.max(0, -sl) * r.v)
          r.y = h; r.air = false; r.vy = sl * r.v; r.st.land = r.airT > 0.35 ? clamp(impact / 10, 0.3, 1.5) : 0
          if (r.airT > 0.35) fx.spawn({ x: px, y: h + 0.2, z: pz }, { n: 4, color: dirt(), speed: 3, size: 0.6, life: 0.9, up: 0.6, glow: false, gravity: 0, soft: true, grow: 3 })
          if (r.airT > 0.6 && rnd() < 0.022 * (2 - r.skill * 1.5)) crash(r)
        }
      }
      // Runden + Ziel
      const lapNow = Math.floor((r.s - startS) / L) + 1
      if (lapNow > r.laps) { r.laps = lapNow; r.lapStart = ctx.raceT }
      if (!r.finish && !r.out && ctx.laps && r.s >= startS + ctx.laps * L) r.finish = ctx.raceT
      if (!r.holeshot && r.s >= firstTurn && ctx.go) r.holeshot = true
    }
  }
  // Pose aus dem Zustand (läuft auch während Pause nicht)
  function pose(r, dt, clock) {
    const st = r.st, p = at(r.s, r.d, fP), pa = at(r.s + 0.9, r.d, fA), pb = at(r.s - 0.9, r.d, fB)
    const gy = Math.atan2(pa.x - pb.x, pa.z - pb.z), sl = (H(pa.x, pa.z) - H(pb.x, pb.z)) / 1.8
    st.speed = r.v; st.crash = r.crashT > 0 ? 1 : 0
    const k = p.k, lat = k * r.v * r.v
    if (r.crashT > 0) {
      const q = r.rider, c = r.bikeC; st.rx = q.x; st.ry = q.y - 0.5; st.rz = q.z; st.rrx = q.rx; st.rry = q.ry; st.rrz = q.rz
      if (c) { st.x = c.x; st.y = c.y; st.z = c.z; st.yaw = c.yaw; st.pitch = c.pitch; st.roll = c.roll } // liegt auf der Seite
      st.gas = 0; st.air = 0; st.whip = 0; return
    }
    st.x = p.x; st.z = p.z; st.y = r.y
    const f = 1 - Math.exp(-dt * 8)
    st.yaw = gy + clamp((r.lane - r.d) * 0.02, -0.1, 0.1)
    let whip = 0
    if (!r.air) { st.pitch = lerp(wrap(st.pitch), Math.atan(sl), 1 - Math.exp(-dt * 14)); st.roll = lerp(st.roll, clamp(-Math.atan(lat / B.gravity) * 0.6, -0.8, 0.8), f) }
    else {
      st.pitch = lerp(st.pitch, Math.atan2(r.vy, Math.max(4, r.v)) * 0.8, 1 - Math.exp(-dt * 3))
      const ph = Math.sin(clamp(r.airT / 0.9, 0, 1) * Math.PI) * r.styleAmt
      // Whip wie beim Spieler: ab der Kante aufbauen, stehen lassen, kurz vor dem Aufsetzen zurück (jeder Fahrer hat seine Seite)
      if (r.style === 1) {
        let left = 0.7
        for (let t = 0.1; t < 0.7; t += 0.1) { const q = at(r.s + r.v * t, r.d, fA); if (r.y + r.vy * t - B.gravity * t * t / 2 <= H(q.x, q.z)) { left = t; break } }
        whip = THREE.MathUtils.smoothstep(r.airT, 0, 0.5) * r.styleAmt * (r.k % 2 ? -1 : 1) * r.whipLeft
        r.whipLeft = lerp(r.whipLeft, THREE.MathUtils.smoothstep(left, 0.1, 0.65), 1 - Math.exp(-dt * 12))
      }
      st.yaw += whip * 0.8; st.roll = lerp(st.roll, r.style === 1 ? -whip * .31 : r.style === 2 ? ph * 0.7 : 0, 1 - Math.exp(-dt * 12))
    }
    st.whip = r.air ? whip : lerp(st.whip, 0, 1 - Math.exp(-dt * 14))
    st.trick = lerp(st.trick, r.air && r.style === 3 ? r.styleAmt : 0, f); st.side = 0
    st.stand = lerp(st.stand, r.air || (r.v > 12 && Math.abs(k) < 0.012) ? 1 : 0, 1 - Math.exp(-dt * 5))
    st.dab = lerp(st.dab, !r.air && Math.abs(k) > 0.02 && r.v < 22 ? 1 : 0, 1 - Math.exp(-dt * 6)); st.dabSide = Math.sign(k) || 1
    st.legsOut = Math.max(0, st.legsOut - dt * 2.5); if (st.land > 0.9 || r.mistakeT > 0.5) st.legsOut = 0.8
    st.sus = lerp(st.sus, r.air ? -0.07 : 0.03 + st.land * 0.12, 1 - Math.exp(-dt * 10)); st.land = Math.max(0, st.land - dt * 3)
    st.lean = -clamp(-Math.atan(lat / B.gravity) * 0.25, -0.3, 0.3); st.tp = r.air ? -0.1 : 0.05
    st.steer = clamp(k * 25, -0.6, 0.6); st.gas = r.v < (prof[p.i] * 0.95) ? 1 : 0.4; st.air = r.air ? 1 : 0
    // Dreck hinter dem Hinterrad
    // (rnd nur wie bisher ab 4 m/s ziehen, damit der Rennverlauf gleich bleibt; Anfahren am Gatter mit Math.random)
    if (dt && !r.air && st.gas > 0.5 && r.v > 1.5 && (r.v > 4 ? rnd() : Math.random()) < 0.3) roostFx(fx, dirt(), { x: p.x, y: r.y, z: p.z, yaw: st.yaw, v: r.v, side: -clamp(k * 30, -1, 1), k: lo() ? 0.6 : 1.6, dust: !lo() && r.v > 2 && Math.random() < (r.v < 10 ? 0.7 : 0.3) })
  }
  return { riders, reset, step, pose, crash, firstTurn, prof, at }
}

// ---------- Aufzeichnung + Wiederholung ----------
export function createRecorder(count, seconds = 150, hz = 20) {
  const stride = POSE_KEYS.length, cap = seconds * hz, data = new Float32Array(cap * count * stride), times = new Float64Array(cap)
  let head = 0, size = 0, nextT = 0
  return {
    hz,
    // sample(t, poses[]) – nur alle 1/hz s
    sample(t, poses) {
      if (t < nextT) return; nextT = t + 1 / hz
      const off = head * count * stride
      poses.forEach((st, j) => { for (let k = 0; k < stride; k++) data[off + j * stride + k] = st[POSE_KEYS[k]] })
      times[head] = t; head = (head + 1) % cap; size = Math.min(size + 1, cap)
    },
    clear() { head = 0; size = 0; nextT = 0 },
    get first() { return size ? times[(head - size + cap) % cap] : 0 }, get last() { return size ? times[(head - 1 + cap) % cap] : 0 }, get size() { return size },
    // Zustand bei Zeit t (zwischen zwei Proben interpoliert) in out[] schreiben
    read(t, outs) {
      if (!size) return false
      let lo = 0, hi = size - 1; const idx = i => (head - size + i + cap) % cap
      if (t <= times[idx(0)]) hi = 0; else if (t >= times[idx(hi)]) lo = hi
      else while (hi - lo > 1) { const m = (lo + hi) >> 1; if (times[idx(m)] <= t) lo = m; else hi = m }
      const a = idx(lo), b = idx(hi), k = hi === lo ? 0 : clamp((t - times[a]) / Math.max(1e-6, times[b] - times[a]), 0, 1)
      outs.forEach((st, j) => {
        for (let q = 0; q < stride; q++) {
          const key = POSE_KEYS[q], va = data[a * count * stride + j * stride + q], vb = data[b * count * stride + j * stride + q]
          st[key] = ['yaw', 'pitch', 'roll', 'rrx', 'rry', 'rrz'].includes(key) ? va + wrap(vb - va) * k : key === 'crash' || key === 'dabSide' || key === 'side' ? (k < 0.5 ? va : vb) : key === 'land' ? Math.max(va, vb) : lerp(va, vb, k)
        }
      })
      return true
    },
  }
}

// TV-Regie: wählt Kameras nach dem Geschehen (Sprung → Kamera unten am Landehang, sonst Strecke mit Zoom, Drohne, Heli)
export function createDirector({ T, side, extra = [], rnd, crowd = [] }) {
  const H = T.height, W = T.W, cams = []
  for (let s = 10, i = 0; s < T.L; s += 48, i++) {
    const sd = i % 2 ? 1 : -1, d = sd * (W + 9 + rnd() * 7), p = side(s, d)
    if (T.lat[T.cell(p.x, p.z)] < W + 5) continue
    cams.push({ x: p.x, y: H(p.x, p.z) + 2.6 + rnd() * 3, z: p.z, s, kind: 'zoom' })
  }
  for (const c of extra) { const i = T.near[T.cell(c.x, c.z)]; cams.push({ ...c, s: i >= 0 ? T.pts[i].s : 0, kind: 'zoom' }) }
  const jumps = T.feats.filter(f => f.type === 'double').map((f, i) => {
    // neben der steilen Tisch-Seitenwand, halb so hoch wie der Sprung (sonst sieht die Kamera nur die Wand)
    // Kamera etwa auf Höhe der Tischkante (sieht über die Flanke auf die Anfahrt, Flug vor dem Himmel).
    // Seite ohne Zuschauer nehmen (sonst steht die Kamera mitten im Publikum); stehen auf beiden Seiten welche,
    // rückt die Kamera vor den Zaun und über die Tischkante
    const sc = f.s + f.up + f.gap * 0.55, busy = sd => crowd.some(q => q.sd === sd && sc > q.s0 - 3 && sc < q.s1 + 3)
    let sd = i % 2 ? 1 : -1; if (busy(sd)) sd = -sd
    const close = busy(sd), p = side(sc, sd * (close ? W + 3.1 : W + 3.4 + f.h * 0.9)), c = side(sc, 0), base = T.base[T.near[T.cell(c.x, c.z)]]
    return { f, x: p.x, y: Math.max(H(p.x, p.z) + 0.45, base + f.h * (close ? 1.15 : 0.95)), z: p.z, from: f.s - 4, to: f.s + f.up + f.gap + f.land * 0.5 }
  })
  let shot = null, shotT = 0, last = -1
  const look = new THREE.Vector3(), want = new THREE.Vector3(), tmp = new THREE.Vector3()
  function choose(st, s, airy) {
    const L = T.L, ahead = c => { let ds = c.s - s; ds -= Math.floor(ds / L) * L; return ds }
    const j = jumps.find(j => { let ds = s - j.from; ds -= Math.floor(ds / L) * L; return ds < j.to - j.from })
    if (j && (!shot || shot.kind !== 'jump' || shot.ref !== j)) return { kind: 'jump', ref: j, x: j.x, y: j.y, z: j.z, min: 1.6 }
    const opts = cams.filter(c => { const a = ahead(c); return a > 8 && a < 70 })
    const r = rnd()
    if (opts.length && r < 0.55 && last !== 'zoom') { const c = opts[Math.floor(rnd() * opts.length)]; return { kind: 'zoom', x: c.x, y: c.y, z: c.z, min: 2.4 } }
    if (r < 0.8 || last === 'drone') return { kind: last === 'drone' ? 'heli' : 'drone', a: rnd() * 6.3, min: 3 }
    return { kind: 'drone', a: rnd() * 6.3, min: 2.6 }
  }
  return {
    reset() { shot = null; shotT = 0; last = -1 },
    // st = Pose des Ziel-Fahrers, s = Bogenlänge, dt = Wiedergabe-Zeit
    update(camera, st, s, dt) {
      shotT += dt
      const tx = st.crash > 0.5 ? st.rx : st.x, ty = (st.crash > 0.5 ? st.ry : st.y) + 1, tz = st.crash > 0.5 ? st.rz : st.z
      want.set(tx, ty, tz)
      const dist = shot && shot.x != null ? Math.hypot(shot.x - tx, shot.z - tz) : 0
      const done = !shot || shotT > (shot.min || 2.5) && (shot.kind === 'jump' ? !st.air && shotT > 2.4 : shot.kind === 'zoom' ? dist > 55 || shotT > 6 : shotT > 5.5)
      let cut = false
      if (done) { const n = choose(st, s, st.air); if (!shot || n.kind !== shot.kind || n.ref !== shot.ref || n.x !== shot.x) { shot = n; shotT = 0; last = n.kind; cut = true } }
      const yaw = st.yaw
      if (shot.kind === 'drone') { shot.a += dt * 0.15; tmp.set(tx - Math.sin(yaw + Math.sin(shot.a) * 0.6) * 9, ty + 4.2, tz - Math.cos(yaw + Math.sin(shot.a) * 0.6) * 9) }
      else if (shot.kind === 'heli') { shot.a += dt * 0.25; tmp.set(tx + Math.cos(shot.a) * 26, ty + 16, tz + Math.sin(shot.a) * 26) }
      else tmp.set(shot.x, shot.y, shot.z)
      tmp.y = Math.max(tmp.y, H(tmp.x, tmp.z) + 0.4)
      const k = cut ? 1 : 1 - Math.exp(-dt * (shot.kind === 'drone' ? 3 : 8))
      camera.position.lerp(tmp, shot.kind === 'zoom' || shot.kind === 'jump' ? 1 : k)
      look.lerp(want, cut ? 1 : 1 - Math.exp(-dt * 10)); camera.lookAt(look)
      const d = camera.position.distanceTo(look)
      const fov = shot.kind === 'zoom' ? clamp(2 * Math.atan(3.4 / d) * 57.3, 7, 50) : shot.kind === 'jump' ? clamp(2 * Math.atan(6 / d) * 57.3, 30, 75) : shot.kind === 'heli' ? 40 : 58
      camera.fov = cut ? fov : lerp(camera.fov, fov, 1 - Math.exp(-dt * 6)); camera.updateProjectionMatrix()
      return shot.kind
    },
    get shot() { return shot?.kind || null },
  }
}
