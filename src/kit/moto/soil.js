// Grid spacing is one metre. A metre of height in a cell equals one cubic metre.
const clamp = (v, l, h) => Math.max(l, Math.min(v, h))

export function soil(T, write) {
  function patch(x, z, r, visit) {
    for (let Z = Math.ceil(z - r); Z <= z + r; Z++)
      for (let X = Math.ceil(x - r); X <= x + r; X++) {
        if (X < T.x0 + 1 || Z < T.z0 + 1 || X >= T.x0 + T.nx - 1 || Z >= T.z0 + T.nz - 1) continue
        const dx = X - x,
          dz = Z - z
        if (dx * dx + dz * dz <= r * r) visit(T.cell(X, Z), dx, dz)
      }
  }
  // Weighted distribution keeps the last partial bucket centred even at low speed.
  function transfer(points, volume) {
    let total = 0,
      moved = 0
    for (const p of points) total += p.weight
    if (total <= 0) return 0
    for (const { i, weight } of points) {
      const h = T.H[i],
        next = Math.fround(clamp(h + (volume * weight) / total, -5, 35))
      if (h === next) continue
      write(i, next)
      moved += T.H[i] - h
    }
    return moved
  }
  function scoop(x, z, capacity, tip, dt) {
    const points = []
    patch(x, z, 1.95, (i, dx, dz) => {
      const depth = T.H[i] - tip
      if (depth > 0) points.push({ i, weight: Math.min(depth, 1) * (1 - (dx * dx + dz * dz) / 4) })
    })
    return -transfer(points, -Math.min(capacity, dt * 6))
  }
  function spill(x, z, volume, wide = false) {
    const points = [],
      radius = wide ? 3.7 : 1.75
    patch(x, z, radius, (i, dx, dz) => points.push({ i, weight: (1 - Math.hypot(dx, dz) / radius) ** 1.25 }))
    const amount = transfer(points, volume)
    // Let steep neighbouring cells slump towards a stable bank. No global simulation.
    patch(x, z, radius + 2, (i) => {
      for (const j of [i + 1, i + T.nx, i - 1, i - T.nx]) {
        const diff = T.H[i] - T.H[j]
        if (diff <= 0.83) continue
        const share = (diff - 0.83) * 0.22
        write(i, T.H[i] - share)
        write(j, T.H[j] + share)
      }
    })
    return amount
  }
  function blade(x, z, yaw, height, travel) {
    if (travel <= 0) return 0
    const sx = Math.sin(yaw),
      sz = Math.cos(yaw),
      cuts = [],
      pile = []
    patch(x, z, 4, (i, dx, dz) => {
      const forward = dx * sx + dz * sz,
        lateral = Math.abs(dx * sz - dz * sx)
      if (lateral > 2.25) return
      const mask = clamp(2.25 - lateral, 0, 1)
      if (Math.abs(forward) < 0.85 && T.H[i] > height) cuts.push({ i, weight: mask * Math.min(0.8, T.H[i] - height) })
      if (forward > 1 && forward < 3.2 && T.H[i] < 34)
        pile.push({ i, weight: mask * (1 - Math.abs(forward - 2) / 1.25) })
    })
    if (!pile.length || !cuts.length) return 0
    const removed = -transfer(cuts, -travel * cuts.reduce((s, p) => s + p.weight, 0) * 0.62)
    const placed = transfer(pile, removed)
    if (removed - placed > 0.0001) transfer(cuts, removed - placed)
    return placed
  }
  return { scoop, spill, blade }
}

export function drive(a, type, throttle, steer, grade, load, dt) {
  const truck = type === 4,
    tracked = type === 2
  const top = truck ? 14 : tracked ? 3.8 : 5.7
  const current = a.speed || 0
  const desired =
    throttle * top * (throttle < 0 ? 0.55 : 1) * clamp(1 - grade * Math.sign(throttle) * 0.85 - load * 0.34, 0.24, 1.12)
  const braking = !throttle || current * throttle < 0
  const accel = braking ? (truck ? 10 : 14) : truck ? 5 : tracked ? 3 : 4.7
  a.speed = current + clamp(desired - current, -dt * accel, dt * accel)
  a.turn = (a.turn || 0) + (steer - (a.turn || 0)) * (1 - Math.exp(-dt * 9))
  const yawRate = truck ? Math.sign(a.speed) * Math.min(1.05, Math.abs(a.speed) * 0.29) : tracked ? 1.32 : 1.04
  a.yaw += a.turn * yawRate * dt
  return a.speed * dt
}
