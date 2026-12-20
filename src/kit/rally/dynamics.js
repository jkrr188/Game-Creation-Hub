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
function integrate(p, i, r, stage, dt) {
  const hand = !!(i.brake || i.fire),
    gas = clamp(i.throttle || 0, -1, 1)
  const v = Math.abs(p.v),
    rev = p.v < -0.3,
    dir = Math.sign(p.v)
  const road = stage.at(p.s, p.lane)
  const steer = clamp(i.steer || 0, -1, 1)
  // Rate-limited rack. At high speed the same stick throw gives less steering lock.
  const target = steer * (0.055 + 0.5 / (1 + (v / 10) ** 2))
  p.steer += clamp(target - p.steer, -dt * (v > 16 ? 0.82 : 1.7), dt * (v > 16 ? 0.82 : 1.7))
  const loose = clamp((Math.abs(p.lane) - stage.width + 0.65) / 1.4, 0, 1)
  const mu = stage.grip * (0.55 + 0.09 * r.grip) * (1 - loose * 0.48)
  const brake = gas * dir < 0 && v > 0.25 ? Math.abs(gas) : 0
  // Let braking settle at standstill before engaging reverse on the same trigger.
  p.reverseDelay = gas < 0 && p.v < 0.26 ? (p.reverseDelay || 0) + dt : 0
  const holding = gas < 0 && p.v < 0.26 && p.v >= 0 && p.reverseDelay < 0.36
  const drive = brake || holding ? 0 : gas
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
  const requested = torque - dir * (brake * 13 + (hand ? 4.8 : 0))
  const longitudinal = clamp(requested, -mu * gravity, mu * gravity)
  const frontLoad = clamp((rear - (0.51 * p.ax) / gravity) / base, 0.28, 0.76)
  const combined = Math.sqrt(Math.max(0.12, 1 - 0.78 * (longitudinal / (mu * gravity)) ** 2))
  const grip = mu * gravity * combined
  const fSlip = Math.atan2(p.side + front * p.yaw, Math.max(v, 3)) - p.steer * (rev ? -1 : 1)
  const rSlip = Math.atan2(p.side - rear * p.yaw, Math.max(v, 3))
  const fy = -grip * frontLoad * Math.tanh(fSlip * 9)
  const ry = -grip * (1 - frontLoad) * Math.tanh(rSlip * 10) * (hand ? 0.19 : 1)
  const lateral = fy + ry
  const yawAccel = (front * fy - rear * ry) / 1.36
  const dynamic = clamp((v - 3) / 5, 0, 1)
  const yawTarget = (p.v * Math.tan(p.steer)) / base
  const stability = hand ? 0.28 : 1.08 + (r.assist ?? 0.5) * 1.45
  p.yaw = mix(yawTarget, p.yaw + (yawAccel - stability * p.yaw * 0.45) * dt, dynamic)
  p.side = mix(p.yaw * rear, p.side + (lateral - p.yaw * p.v - road.bank * gravity) * dt, dynamic)
  p.ax = mix(p.ax, longitudinal - roll - uphill, dt * 9)
  p.ay = mix(p.ay, lateral, dt * 9)
  p.v += dt * (longitudinal - roll - uphill + p.side * p.yaw * dynamic)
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
    const sign = Math.sign(p.lane),
      a = stage.at(p.s, sign * (limit - 0.08)),
      angle = p.h - a.h
    const normal = p.v * Math.sin(angle) + p.side * Math.cos(angle)
    const along = (p.v * Math.cos(angle) - p.side * Math.sin(angle)) * 0.92
    if (Math.abs(normal) > 2 && !p.cool) {
      p.damage = Math.min(100, p.damage + Math.abs(normal) * 1.25)
      p.hits++
      p.cool = 0.65
    }
    p.x = a.x
    p.z = a.z
    p.lane = sign * (limit - 0.08)
    p.h = a.h + clamp(angle, -0.48, 0.48) * 0.55
    p.v = along * Math.cos(p.h - a.h)
    p.side = -along * Math.sin(p.h - a.h) - sign * 1.2
    p.yaw = -sign * 0.24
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
