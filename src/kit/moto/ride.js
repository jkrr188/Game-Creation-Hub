const clamp = (x, lo, hi) => Math.min(hi, Math.max(lo, x))
const axis = (value, dead = 0.13) => {
  const x = clamp((Math.abs(value) - dead) / (1 - dead), 0, 1)
  return Math.sign(value) * x * (0.58 + 0.42 * x)
}

// Standard Gamepad layout. Poll every slot so a reconnect or a second pad works.
export function riderInput() {
  let last = null,
    previous = 0
  return (pads, keys) => {
    const list = Array.from(pads || []).filter((p) => p && p.connected !== false && p.buttons.length >= 8)
    const pad =
      list.find((p) => p.buttons.some((b) => b.pressed || b.value > 0.08) || p.axes.some((v) => Math.abs(v) > 0.22)) ||
      list.find((p) => p.index === last) ||
      list[0]
    if (last !== pad?.index) previous = 0
    last = pad?.index
    const bit = (i) => !!pad?.buttons[i]?.pressed
    const trig = (i) => clamp(((pad?.buttons[i]?.value || 0) - 0.035) / 0.965, 0, 1)
    const mask = pad ? pad.buttons.reduce((m, b, i) => (b.pressed ? m | (1 << i) : m), 0) : 0
    const tap = (i) => !!(mask & ~previous & (1 << i))
    const rt = trig(7),
      lt = trig(6)
    const steer = -axis(pad?.axes[0] || 0) || 0,
      pitch = axis(pad?.axes[1] || 0)
    const state = {
      pad: !!pad,
      raise: bit(12),
      lower: bit(13),
      steer,
      rt,
      lt,
      weight: pitch || Number(keys('KeyQ')) - Number(keys('KeyF')),
      rear: bit(5) || keys('KeyX'),
      trick: bit(0),
      cam: tap(3),
      reset: tap(1),
      pause: tap(9),
      up: tap(12),
      down: tap(13),
      left: tap(14),
      right: tap(15),
      accept: tap(0),
      xTap: tap(2),
      toggle: tap(11),
      machine: tap(10),
      rx: axis(pad?.axes[2] || 0),
      ry: axis(pad?.axes[3] || 0),
      lb: bit(4),
      rb: bit(5),
      a: bit(0),
      x: bit(2),
      y: bit(3),
      b: bit(1),
      menu: tap(8),
      clutch: bit(4),
      scrub: bit(2) || keys('KeyG'),
    }
    previous = mask
    return state
  }
}

export function resetRide(b) {
  Object.assign(b, {
    scrub: 0,
    lift: 0,
    liftRate: 0,
    balanceMetres: 0,
    weight: 0,
    back: 0,
    slide: 0.6,
    fork: 0,
    shock: 0,
    forkV: 0,
    shockV: 0,
    compressed: 0,
    gear: 1,
    shiftTime: 0,
  })
}

// Damped pitch under engine torque. More rearward weight initiates the lift.
// At the balance point a smaller input sustains it. Holding full pull loops out.
export function wheelie(b, input, dt, grade = 0) {
  const drive = clamp((b.gas - 0.19) / 0.61, 0, 1)
  const speed = input.hold
    ? clamp((b.speed - 1.5) / 2.5, 0, 1) * clamp((52 - b.speed) / 16, 0.6, 1)
    : clamp((b.speed - 3) / 4, 0, 1) * clamp((34 - b.speed) / 10, 0, 1)
  const torque = drive * speed * clamp(1.05 - grade * 0.6, 0.25, 1.15)
  let weight = input.weight || 0
  // hold (Shift): der Fahrer balanciert selbst auf rund 35 Grad, an Rampen kommt das Vorderrad herunter
  if (input.hold) {
    const aim = 0.62 * clamp(1 - grade * 4, 0.1, 1),
      level = 4.1 + 3.8 * b.lift + 2.7 * Math.abs(b.steer) - clamp(b.lift / 0.42, 0, 1) * torque * 2.7
    weight = torque > 0.05 ? clamp((level + 12 * (aim - b.lift) - 2 * b.liftRate) / (11 * torque), -0.4, 1) : 1
  }
  b.weight += (weight - b.weight) * (1 - Math.exp(-11 * dt))
  const pulling = b.weight > 0 ? b.weight * torque : b.weight
  const brake = input.rear ? 1 : input.lt || 0
  const assist = clamp(b.lift / 0.42, 0, 1)
  const moment = 11 * pulling + assist * torque * 2.7 - 4.1 - 3.8 * b.lift - 14 * brake - 2.7 * Math.abs(b.steer)
  b.liftRate += (moment - 5.65 * b.liftRate) * dt
  b.lift += b.liftRate * dt
  if (b.lift <= 0) {
    b.lift = 0
    b.liftRate = 0
  }
  if (b.lift > 0.21) b.balanceMetres += Math.max(0, b.speed) * dt
  return b.lift > 1.22
}

export function suspension(b, dt, front, rear) {
  const load = b.ground ? clamp(b.n || 0, 0, 2) : 0
  const shift = clamp((b.wh || 0) * 0.42 + b.weight * 0.032, -0.065, 0.08)
  const fork = b.ground && b.lift < 0.08 ? load * 0.037 - shift + front : -0.055
  const shock = b.ground ? load * 0.042 + shift + rear : -0.045
  b.forkV += ((fork - b.fork) * 248 - b.forkV * 21) * dt
  b.shockV += ((shock - b.shock) * 186 - b.shockV * 17) * dt
  b.fork = clamp(b.fork + b.forkV * dt, -0.075, 0.23)
  b.shock = clamp(b.shock + b.shockV * dt, -0.065, 0.24)
}
export function transmission(b, input, dt, manual) {
  b.shiftTime = Math.max(0, b.shiftTime - dt)
  const speed = Math.abs(b.speed),
    gears = [0, 10, 16, 23, 30, 37, 48]
  let gear = b.gear
  if (manual) gear = clamp(gear + Number(!!input.up) - Number(!!input.down), 1, 6)
  else if (b.ground && !b.shiftTime) {
    if (gear < 6 && speed > gears[gear]) gear++
    else if (gear > 1 && speed < gears[gear - 1] - 0.95) gear--
  }
  if (gear !== b.gear) {
    b.shiftTime = 0.095
    b.gear = gear
  }
  b.rev = clamp(0.19 + (0.76 * speed) / gears[gear] + 0.075 * (b.gas || 0), 0.19, 1)
  return manual ? clamp((gears[gear] + 2 - speed) * 0.55, 0, 1) * clamp((speed + 8) / (gears[gear] * 0.66), 0.3, 1) : 1
}

// Let the rear step out horizontally. Release the stick to square the wheels
// up with the velocity vector. Ease off the yaw target close to touchdown.
export function whipRate(offset, rate, input, spin, assist, clearance, vertical, dt) {
  const recovery = vertical < -1 ? clamp(clearance / (-vertical * .34), 0, 1) : 1
  const target = Math.abs(input) > .1 ? input * .94 * recovery : 0
  const k = target && recovery === 1 ? spin * 6 : 58 + assist * 9
  return clamp(rate + ((target - offset) * k - rate * 1.88 * Math.sqrt(k)) * dt, -4.8, 4.8)
}

export function whipRoll(offset, steer) {
  return clamp(-offset * .32 - steer * .045, -.37, .37)
}
