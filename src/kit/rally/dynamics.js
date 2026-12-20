import { clamp, mix } from './stage.js'
const gravity = 9.81,
  front = 1.12,
  rear = 1.46,
  base = front + rear
const ratios = [0, 10, 17, 24, 32, 41, 53]
export function spawn(stage, s = 0) {
  const a = stage.at(s)
  return {
    x: a.x,
    z: a.z,
    y: a.y,
    s,
    lane: 0,
    h: a.h,
    v: 0,
    side: 0,
    yaw: 0,
    steer: 0,
    pedal: 0,
    ax: 0,
    ay: 0,
    slip: 0,
    gear: 1,
    rpm: 1000,
    shift: 0,
    roll: 0,
    pitch: 0,
    travel: 0,
    damage: 0,
    time: 0,
    penalty: 0,
    hits: 0,
    cool: 0,
    splits: [],
    started: false,
  }
}
export function recover(p, stage) {
  const stats = {
    time: p.time,
    penalty: p.penalty + 3,
    hits: p.hits,
    damage: p.damage,
    splits: p.splits,
    started: true,
  }
  Object.assign(p, spawn(stage, Math.max(0, p.s - 2)), stats)
}
// Reifen: Seitenkraft wächst bis zum Schräglauf-Höchstwert (peak, Asphalt ≈ 6°, Schnee ≈ 9°) und fällt danach weich
// auf rund 80 % ab. Über der Grenze rutscht der Wagen also spürbar, statt zu kleben oder schlagartig abzureißen.
const tyre = (a, peak) => Math.sin(1.5 * Math.atan((a * 1.732) / peak))
const wrap = (a) => Math.atan2(Math.sin(a), Math.cos(a))
function integrate(p, i, r, stage, dt) {
  const hand = !!(i.brake || i.fire),
    gas = clamp(i.throttle || 0, -1, 1)
  const v = Math.abs(p.v),
    rev = p.v < -0.3,
    dir = Math.sign(p.v)
  const road = stage.at(p.s, p.lane)
  const steer = clamp(i.steer || 0, -1, 1)
  const loose = clamp((Math.abs(p.lane) - stage.width + 0.65) / 1.4, 0, 1)
  const mu = stage.grip * (0.55 + 0.09 * r.grip) * (1 - loose * 0.48)
  const peak = clamp(0.2 - 0.09 * stage.grip, 0.09, 0.16) * (1 + loose * 0.4)
  // Lenkung: voller Einschlag = so viel, wie die Vorderreifen bei diesem Tempo tragen (plus Schräglauf bis knapp
  // über die Grenze). Tastatur fühlt sich so wie ein Stick an; wer mehr will, muss das Heck mit Bremse/Handbremse
  // eindrehen. Rutscht das Heck, lenkt die Stabilisierung (route.assist) ein Stück gegen.
  const beta = v > 4 ? Math.atan2(p.side, v) : 0
  const lock = Math.min(0.52, Math.atan((base * mu * gravity * 1.1) / Math.max(v * v, 1)) + peak * 1.15) * (r.steer ?? 1)
  const counter = Math.abs(beta) > 0.05 ? clamp(beta * (r.assist ?? 0.5) * 0.9, -0.3, 0.3) : 0
  const target = clamp(steer * lock + (rev ? 0 : counter), -0.6, 0.6)
  // Einlenken mit Gefühl, Zurückstellen deutlich schneller (Lenkrad läuft von selbst zurück)
  const back = Math.abs(target) < Math.abs(p.steer) || target * p.steer < 0
  const rate = (2.8 / (1 + v / 24)) * (r.steer ?? 1) * (back ? 1.9 : 1)
  p.steer += clamp(target - p.steer, -dt * rate, dt * rate)
  // Pedale: Taste drücken = Gas baut sich in rund 0,2 s auf, Bremse in 0,1 s, Loslassen geht schneller.
  // So lässt sich auch mit der Tastatur dosieren (antippen = halbes Gas).
  if (gas * (p.pedal || 0) < 0) p.pedal = 0 // von Gas direkt auf Bremse: kein Umweg über halbes Gas
  const building = gas !== 0 && Math.abs(gas) > Math.abs(p.pedal || 0) && (p.pedal || 0) * gas >= 0
  const pedalRate = gas < 0 && dir > 0 ? 10 : building ? 4.8 : 11
  p.pedal = (p.pedal || 0) + clamp(gas - (p.pedal || 0), -dt * pedalRate, dt * pedalRate)
  const pedal = p.pedal
  const brake = pedal * dir < 0 && v > 0.25 ? Math.abs(pedal) : 0
  // Let braking settle at standstill before engaging reverse on the same trigger.
  p.reverseDelay = gas < 0 && p.v < 0.26 ? (p.reverseDelay || 0) + dt : 0
  const holding = gas < 0 && p.v < 0.26 && p.v >= 0 && p.reverseDelay < 0.36
  const drive = brake || holding || (gas < 0 && pedal > 0) ? 0 : pedal
  p.shift = Math.max(0, p.shift - dt)
  if (!p.shift) {
    if (v > ratios[p.gear] && p.gear < 6) {
      p.gear++
      p.shift = 0.13
    } else if (p.gear > 1 && v < ratios[p.gear - 1] * 0.75) {
      p.gear--
      p.shift = 0.095
    }
  }
  p.rpm = mix(p.rpm, clamp(850 + (v / ratios[p.gear]) * 6450 + Math.abs(drive) * 280, 900, 7700), dt * 16)
  const torque = drive * (p.shift ? 0.26 : 1) * (drive < 0 ? 4 : 9.1 - p.gear * 0.88) * (1 - p.damage * 0.003)
  const uphill = gravity * road.slope * Math.cos(p.h - road.h)
  const roll = dir * (0.34 + loose * 3.1 + v * v * 0.0028 + (drive === 0 ? 0.85 : 0))
  // Allrad, Bremskraft 60 % vorn. Handbremse blockiert nur hinten.
  const requested = torque - dir * brake * 13
  // Traktionshilfe: in voller Kurvenfahrt höchstens gut die Hälfte der Haftung für Vortrieb – Vollgas am
  // Kurvenausgang schiebt dann nicht mehr stur geradeaus. Bremsen bleibt voll (dafür gibt es die Bremse).
  const corner = clamp(Math.abs(p.ay) / (mu * gravity), 0, 1)
  const tc = mu * gravity * (1 - (0.3 + 0.4 * (r.assist ?? 0.5)) * corner)
  const longitudinal = clamp(requested, -mu * gravity, tc)
  // Lastwechsel: Bremsen drückt Gewicht nach vorn (Vorderreifen beißen, Heck wird leicht), Gas nach hinten.
  // Gedämpft wie bei echten Reifen (mehr Last bringt unterproportional mehr Grip), damit Gas/Bremse nicht hin- und herschalten.
  const frontLoad = clamp((rear - (0.36 * p.ax) / gravity) / base, 0.38, 0.7)
  const capF = mu * gravity * frontLoad,
    capR = mu * gravity * (1 - frontLoad)
  const handPull = hand && v > 0.3 ? Math.min(5.2, capR * 0.9) : 0
  const lonF = longitudinal * (longitudinal < 0 ? 0.6 : 0.5),
    lonR = longitudinal - lonF - dir * handPull
  // Reibungskreis je Achse: was für Gas/Bremse gebraucht wird, fehlt seitlich
  const latF = Math.sqrt(Math.max(0.06 * capF * capF, capF * capF - lonF * lonF))
  const latR = Math.sqrt(Math.max(0.04 * capR * capR, capR * capR - lonR * lonR)) * (hand ? 0.42 : 1)
  const u = Math.max(v, 3)
  const fSlip = Math.atan2(p.side + front * p.yaw, u) - p.steer * (rev ? -1 : 1)
  const rSlip = Math.atan2(p.side - rear * p.yaw, u)
  const fy = -latF * tyre(fSlip, peak),
    ry = -latR * tyre(rSlip, peak * 1.12)
  const cosS = Math.cos(p.steer),
    sinS = Math.sin(p.steer)
  const lateral = fy * cosS + ry
  // Vorderreifen quer zur Fahrt bremsen mit (Untersteuern kostet Tempo)
  const scrub = -dir * Math.abs(fy * sinS)
  const yawAccel = (front * fy * cosS - rear * ry) / 1.5
  const dynamic = clamp((v - 3) / 5, 0, 1)
  const yawTarget = (p.v * Math.tan(p.steer)) / base
  // Stabilisierung bremst nur das Drehen, das über die gefahrene Bahn hinausgeht (Heck kommt), nicht das Einlenken
  const stability = hand ? 0.15 : 0.4 + (r.assist ?? 0.5) * 2.2
  p.yaw = mix(yawTarget, p.yaw + (yawAccel - stability * (p.yaw - lateral / u)) * dt, dynamic)
  p.side = mix(p.yaw * rear, p.side + (lateral - p.yaw * p.v - road.bank * gravity) * dt, dynamic)
  const lon = longitudinal - dir * handPull + scrub
  p.ax = mix(p.ax, lon - roll - uphill, dt * 9)
  p.ay = mix(p.ay, lateral, dt * 9)
  p.v += dt * (lon - roll - uphill + p.side * p.yaw * dynamic)
  if (holding || (hand && dir * p.v <= 0) || (Math.abs(p.v) < 0.1 && !gas) || (brake && dir * p.v < 0)) p.v = 0
  p.v = clamp(p.v, -6, r.max)
  p.h += p.yaw * dt
  p.x += (p.v * Math.sin(p.h) + p.side * Math.cos(p.h)) * dt
  p.z += (p.v * Math.cos(p.h) - p.side * Math.sin(p.h)) * dt
  Object.assign(p, stage.project(p.x, p.z, p.s))
  if (p.s === 0 && p.z < 0) {
    p.z = 0
    p.v = 0
  }
  p.cool = Math.max(0, p.cool - dt)
  const limit = stage.width + 1.6
  if (Math.abs(p.lane) > limit) {
    // Böschung/Leitplanke: nur der Anteil quer zur Straße wird abgefangen (leicht zurückgefedert), der Wagen
    // schrammt entlang und dreht sich ein Stück in Fahrtrichtung – kein Festkleben, kein Herumreißen.
    const sign = Math.sign(p.lane),
      a = stage.at(p.s, sign * (limit - 0.08))
    const nx = sign * Math.cos(a.h),
      nz = -sign * Math.sin(a.h)
    let vx = p.v * Math.sin(p.h) + p.side * Math.cos(p.h),
      vz = p.v * Math.cos(p.h) - p.side * Math.sin(p.h)
    const normal = vx * nx + vz * nz
    if (normal > 0) {
      vx -= 1.25 * normal * nx
      vz -= 1.25 * normal * nz
    }
    vx *= 0.9
    vz *= 0.9
    if (Math.abs(normal) > 2 && !p.cool) {
      p.damage = Math.min(100, p.damage + Math.abs(normal) * 1.25)
      p.hits++
      p.cool = 0.65
    }
    p.x = a.x
    p.z = a.z
    p.lane = sign * (limit - 0.08)
    p.h = a.h + clamp(wrap(p.h - a.h), -1.2, 1.2) * 0.7
    p.v = vx * Math.sin(p.h) + vz * Math.cos(p.h)
    p.side = vx * Math.cos(p.h) - vz * Math.sin(p.h)
    p.yaw *= 0.35
  }
  p.y = stage.at(p.s, p.lane).y
  p.travel += p.v * dt
  p.slip = Math.abs(rSlip)
  p.pitch = mix(p.pitch, -p.ax * 0.007, dt * 7)
  p.roll = mix(p.roll, p.ay * 0.009, dt * 8)
}
export function stepCar(p, i, r, stage, dt) {
  if (!p.started && !(i.throttle > 0)) return
  p.started = true
  p.time += dt
  const n = Math.ceil(dt * 120)
  for (let j = 0; j < n; j++) integrate(p, i, r, stage, dt / n)
}
