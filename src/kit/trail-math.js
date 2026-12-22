// Fixed-step dynamics, in metres and seconds. Positive lateral displacement goes left.
export function course({ world, route: r }) {
  const bike = r.bike,
    k = r.variant === 1 ? 0.048 : 0.032
  const x = (s) => Math.sin(k * s + world.seed) * 10 + Math.sin(0.071 * s) * 2.1
  const y = (s) => {
    const period = r.variant === 2 ? 48 : 78,
      u = ((s % period) + period) % period
    return (
      -s * (bike ? 0.145 : 0.058) +
      1.2 * Math.sin(s * 0.051) +
      (bike && u > 25 && u < 39 ? 1.55 * Math.sin(((u - 25) * Math.PI) / 14) ** 2 : 0)
    )
  }
  return { x, y, slope: (s) => (y(s + 0.2) - y(s - 0.2)) / 0.4, heading: (s) => Math.atan((x(s + 1) - x(s - 1)) * 0.5) }
}
// f = spec.fahrt (optional, live): { antritt: Pedal-/Motorkraft in m/s² (Rad 5, Auto 12), sprung: Absprung in m/s (4),
// bremse: Bremskraft in m/s² (19) }. Ohne f gelten die alten Werte.
export function drive(p, i, r, c, dt, f = {}) {
  const hand = i.fire || i.brake,
    off = Math.abs(p.lane) > r.width
  const steer = i.steer || 0,
    gas = i.throttle || 0
  const drift = !r.bike && hand
  p.time += dt
  if (i.flip) {
    p.lane = p.side = p.v = p.vy = 0
    p.y = c.y(p.s)
    p.air = false
    p.time += 2
  }
  const a =
    Math.max(0, gas) * (f.antritt ?? (r.bike ? 5 : 12)) +
    Math.min(0, gas) * (f.bremse ?? 19) -
    (off ? 8 : 1) -
    c.slope(p.s) * 9 -
    (drift ? 5 : 0) -
    0.004 * p.v * p.v
  if (!p.air) p.v = Math.max(0, Math.min(r.max, p.v + a * dt))
  const curvature = (c.heading(p.s + 2) - c.heading(p.s - 2)) * 0.25
  if (!p.air) {
    const target = steer * Math.min(p.v * 0.56, r.bike ? 7 : 13)
    p.side += ((target - p.side) * (drift ? 1.8 : r.grip) - curvature * p.v * p.v * (drift ? 1.35 : 0.65)) * dt
    if (r.bike && hand && !p.held && p.v > 2) {
      p.vy += f.sprung ?? 4
      p.air = true
    }
  }
  p.held = !!hand
  p.lane += p.side * dt
  if (Math.abs(p.lane) > r.width + 1.4) {
    p.lane = Math.sign(p.lane) * (r.width + 1.38)
    p.side *= -0.2
    p.v *= 0.6
    p.time += 1
  }
  p.s = Math.min(r.length, p.s + p.v * dt)
  const ground = c.y(p.s)
  p.vy -= 9.81 * dt
  p.y += p.vy * dt
  let message = ''
  if (!r.bike || p.y <= ground + 0.001) {
    if (p.air && p.flight > 0.25) {
      const hard = p.vy - p.v * c.slope(p.s) < -8
      if (hard) p.v *= 0.63
      else p.points += Math.round(100 * p.flight)
      message = hard ? 'Harte Landung' : p.flight.toFixed(2) + ' s Airtime'
    }
    p.flight = 0
    p.y = ground
    p.vy = c.slope(p.s) * p.v
    p.air = false
  } else {
    p.air = true
    p.flight += dt
  }
  if (drift && !off && p.v > 8) p.points += Math.abs(p.side) * dt * 4
  if (p.s >= p.gate && p.s < r.length) {
    const hit = Math.abs(p.lane - Math.sin(p.gate) * r.width * 0.4) < r.width * 0.62
    if (hit) p.points += 150
    else p.time += 2
    message = hit ? 'Tor · +150' : 'Tor verpasst · +2 s'
    p.gate += 100
  }
  return message
}
