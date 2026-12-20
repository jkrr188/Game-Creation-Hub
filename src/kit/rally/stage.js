export const stages = [
  {
    name: 'Kozji Pass',
    surface: 'Schotter',
    grip: 0.86,
    texture: 'gelaende/kies',
    width: 4.7,
    grade: -0.032,
    // straight, bend length, target compass bearing in degrees
    turns: [
      [95, 75, 43],
      [46, 112, -39],
      [74, 59, -7],
      [38, 86, 68],
      [44, 136, -56],
      [60, 66, 2],
      [140, 88, -37],
      [37, 115, 55],
      [26, 67, 0],
    ],
  },
  {
    name: 'Kehrenwand',
    surface: 'Asphalt',
    grip: 1.13,
    texture: 'stadt/asphalt_alt',
    width: 4.2,
    grade: 0.057,
    turns: [
      [75, 86, -62],
      [56, 84, 66],
      [64, 104, -69],
      [86, 88, 22],
      [52, 58, 62],
      [67, 100, -64],
      [90, 93, 0],
    ],
  },
  {
    name: 'Bijeli Vrh',
    surface: 'Schnee',
    grip: 0.57,
    texture: 'gelaende/schnee',
    width: 5.2,
    grade: -0.017,
    turns: [
      [132, 111, 39],
      [65, 135, -44],
      [37, 87, 0],
      [121, 108, 52],
      [64, 158, -53],
      [50, 89, 0],
    ],
  },
]
export const clamp = (n, lo, hi) => Math.min(hi, Math.max(lo, n))
export const mix = (a, b, t) => a + (b - a) * t
export function buildStage(r, seed) {
  const def = stages[r.variant] || stages[0],
    length = Math.round(r.length),
    points = [],
    notes = []
  let x = 0,
    z = 0,
    h = 0,
    y = 0,
    s = 0
  const advance = (heading, bank) => {
    const slope = def.grade + 0.041 * Math.sin(s * 0.023 + seed) + 0.024 * Math.sin(s * 0.056)
    points.push({ x, y, z, h: heading, bank, slope })
    x += Math.sin(heading)
    z += Math.cos(heading)
    y += slope
    s++
  }
  const straight = (n) => {
    for (let i = 0; i < n; i++) advance(h, 0)
  }
  let turn = 0
  while (s < length) {
    const [run, len, target] = def.turns[turn++ % def.turns.length]
    straight(run + ((seed * 13 * turn) % 31))
    if (s + len + 50 > length) break
    const end = ((target * Math.PI) / 180) * (seed % 2 ? 1 : -1),
      delta = end - h
    const radius = len / (Math.abs(delta) * 1.14)
    const speed = Math.floor((Math.sqrt(9.81 * def.grip * radius) * 3.35) / 5) * 5
    notes.push({ s, end: s + len, dir: Math.sign(delta), speed, number: clamp(Math.round((radius - 18) / 20), 1, 6) })
    // Linear curvature shoulders avoid abrupt changes in steering force.
    for (let j = 0; j < len; j++) {
      const u = j / len,
        a = 0.12,
        q = Math.min(u, 1 - u),
        v = q < a ? (q * q) / (2 * a) : q - a / 2
      advance(
        h + delta * (u < 0.5 ? v / (1 - a) : 1 - v / (1 - a)),
        -Math.sign(delta) * Math.min(0.057, 2.4 / radius) * Math.min(q / a, 1),
      )
    }
    h = end
  }
  straight(length + 85 - s)
  function sample(d) {
    const i = clamp(Math.floor(d), 0, points.length - 2),
      t = d - i,
      a = points[i],
      b = points[i + 1]
    return {
      x: mix(a.x, b.x, t),
      z: mix(a.z, b.z, t),
      h: mix(a.h, b.h, t),
      y: mix(a.y, b.y, t),
      bank: mix(a.bank, b.bank, t),
      slope: mix(a.slope, b.slope, t),
    }
  }
  function at(d, l = 0) {
    const a = sample(d)
    a.x += Math.cos(a.h) * l
    a.z -= Math.sin(a.h) * l
    a.y += a.bank * l
    return a
  }
  function project(x, z, prev) {
    let best = Infinity,
      d = prev,
      lane = 0
    for (let j = Math.max(0, Math.floor(prev) - 4); j <= Math.min(points.length - 2, Math.floor(prev) + 4); j++) {
      const a = points[j],
        dx = x - a.x,
        dz = z - a.z,
        nx = Math.cos(a.h),
        nz = Math.sin(a.h)
      const u = clamp(dx * nz + dz * nx, 0, 1),
        dist = (dx - u * nz) ** 2 + (dz - u * nx) ** 2
      if (dist < best) {
        best = dist
        d = j + u
        lane = dx * nx - dz * nz
      }
    }
    return { s: d, lane }
  }
  return { ...def, width: def.width + (r.width - 5), points, notes, length, at, project }
}
