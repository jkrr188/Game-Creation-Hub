// Motocross-Strecke ohne Grafik: Sprünge planen, Segmente → Mittellinie, Höhenkarte und Belag. Auch für den Unity-Export (tools/unity/).
const clamp = (v, a, b) => Math.max(a, Math.min(b, v))
const smooth = (a, b, x) => { const t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t) }
export const BANK = 0.46
const DS = 0.5, SIDE = 14, BASE = 6, FACE = 1.8, LAND = 5 // FACE: Krümmung der Absprungrampe, BANK: Neigung der Anlieger, LAND: Länge des Landehangs je Meter Höhe

export const featLen = f => ({
  table: () => f.up + f.top + f.down, double: () => f.up + f.gap + f.land,
  whoops: () => f.n * f.len, rollers: () => f.n * f.len, turbo: () => 4,
}[f.type]?.() ?? 0)

// Höhe eines Hindernisses, u = Meter ab Hindernis-Anfang, d = seitlicher Abstand
function featHeight(f, u, d) {
  if (f.type === 'whoops' || f.type === 'rollers') return f.h * 0.5 * (1 - Math.cos(2 * Math.PI * u / f.len))
  if (f.type === 'table') return u < f.up ? f.h * (u / f.up) ** 1.4 : u < f.up + f.top ? f.h : f.h * (1 - smooth(0, f.down, u - f.up - f.top))
  if (f.type === 'double') {
    if (u <= f.up) return f.h * (u / f.up) ** FACE
    const v = u - f.up, back = f.landH * 1.8
    if (v < f.gap) {
      if (f.fill) return f.h + (f.landH - f.h) * v / f.gap // Table: Lücke aufgefüllt, verzeiht zu kurze Sprünge
      for (let i = 0; i < (f.bus || 0); i++) if (Math.abs(v - 4 - i * 4) < 1.3 && Math.abs(d) < 5.5) return 2.8
      return v > f.gap - back ? f.landH * (v - f.gap + back) / back : 0
    }
    return f.landH * (1 - (v - f.gap) / f.land) ** 1.3
  }
  return 0
}

// Längsbeschleunigung: Gasstellung bestimmt Kraft und Endtempo (Gas weg = Motorbremse), dazu Hangabtrieb, Luft- und Rollwiderstand (auch für die Streckenplanung)
export const wt = B => 175 / (B.weight || 175) // Gewicht: schwerer = zieht langsamer hoch
export const accel = (B, v, thr, pitch, top, roll) => Math.max(-3, B.accel * wt(B) * (thr - v / top)) - B.gravity * Math.sin(pitch) - v * Math.abs(v) * 0.001 - clamp(v, -1, 1) * roll

// ---------- Anspruchsvolle Strecke (track.skill: true) ----------
// Kurven-Tempo, das die Reifen mit dosiertem Gas sauber halten (Grip + Anlieger, 10 % Reserve)
export const cornerV = (R, B) => 0.9 * Math.sqrt(R * (B.grip + Math.min(BANK, 20 / R) * B.gravity))
// Tempo-Verlust beim Aufsetzen: im Landehang fast nichts, im Flachen bis 35 %
export const landLoss = impact => clamp((impact - 7) * 0.05, 0, 0.35)
// Flugbahn ab der Kante (Höhe h) bis sie im Sinken die Höhe end erreicht, mit Luftwiderstand wie beim Fahren
function fly(v, theta, h, end, g) {
  let x = 0, y = h, hv = v * Math.cos(theta), vy = v * Math.sin(theta)
  for (let i = 0; i < 600 && !(vy < 0 && y <= end); i++) { vy -= g / 60; const k = 1 - 0.0015 * Math.hypot(hv, vy) / 60; hv *= k; vy *= k; x += hv / 60; y += vy / 60 }
  return { x, hv, vy }
}
// Sprung so bauen, dass das geplante Tempo knapp vor der Mitte des Landehangs aufsetzt. Merkt sich das Tempo-Fenster am
// Rampenfuß (min/max): langsamer = zu kurz, schneller = über den Hang hinaus ins Flache. Gibt das Tempo nach dem Aufsetzen zurück.
const HIT = 0.45, SLOPE = 4.6
function fitJump(f, B) {
  const v = f.vLip, g = B.gravity, th = f.theta
  f.land = f.landH * SLOPE
  const hit = fly(v, th, f.h, f.landH * (1 - HIT) ** 1.3, g)
  f.gap = Math.round(Math.max(6, f.bus ? f.bus * 4 + 2 + f.landH * 1.8 : 0, hit.x - HIT * f.land))
  const solve = ok => { let a = 0.3, c = 1.8; for (let i = 0; i < 18; i++) { const q = (a + c) / 2; if (ok(q)) c = q; else a = q } return c }
  const lo = solve(q => fly(v * q, th, f.h, f.landH, g).x >= f.gap + 0.5), hi = solve(q => fly(v * q, th, f.h, f.landH * 0.1, g).x >= f.gap + 0.85 * f.land)
  const foot = q => Math.sqrt(Math.max(16, f.v0 * f.v0 + v * v * (q * q - 1)))
  f.min = foot(lo); f.max = foot(hi)
  const a = Math.atan(1.3 / SLOPE * (1 - HIT) ** 0.3), impact = -hit.vy * Math.cos(a) - hit.hv * Math.sin(a)
  return (hit.hv * Math.cos(a) - hit.vy * Math.sin(a)) * (1 - landLoss(impact))
}

// Streckenplaner: fährt jede Gerade mit normalem Gas (oder f.gas) durch und setzt jede Landung dorthin, wo man wirklich ankommt.
export function design(def, B) {
  const segs = def.segments.map(([t, a, b]) => t === 'S' ? [t, a, (b || []).map(f => ({ ...f }))] : [t, a, b])
  const straights = segs.filter(s => s[0] === 'S'), skill = def.skill && !def.id
  for (const seg of straights) {
    const turn = segs[(segs.indexOf(seg) - 1 + segs.length) % segs.length] // Kurve davor bestimmt das Tempo am Anfang der Geraden
    let u = 0, v = skill && turn[0] !== 'S' ? Math.min(cornerV(turn[2], B), B.topSpeed * 0.85) : def.cornerSpeed, gas = B.cruise
    const drive = (len, pitch) => { for (let x = 0; x < len; x += 0.25) v = Math.sqrt(Math.max(25, v * v + 0.5 * accel(B, v, gas, pitch(x), B.topSpeed, 0.3))) }
    for (const f of seg[2]) {
      if (f.type === 'start') continue
      gas = skill ? 1 : f.gas ?? B.cruise; drive(f.run, () => 0); u += f.run; f.at = u
      if (skill) v *= f.slow || 1 // slow: 0.8 = mit 80 % des möglichen Tempos anfahren (vorher bremsen)
      f.v0 = v
      if (f.type === 'double') {
        const face = x => Math.atan(FACE * f.h / f.up * (x / f.up) ** (FACE - 1))
        drive(f.up, face)
        f.theta = face(f.up * 0.93); f.vLip = v
        if (skill) {
          f.landH ??= f.h; v = fitJump(f, B)
          drive(f.land * (1 - HIT), () => -Math.atan(0.8 / SLOPE)); u += featLen(f); continue
        }
        // Kurze Lücke, langer Landehang: ab rund 65 % des möglichen Tempos kommt man rüber, und wer voll
        // durchzieht, landet immer noch im Hang. landH höher als h = Step-up, niedriger = Step-down
        f.landH ??= f.h
        const range = q => { const w = v * q, vy = w * Math.sin(f.theta); return w * Math.cos(f.theta) * (vy + Math.sqrt(Math.max(0, vy * vy - 2 * B.gravity * (f.landH - f.h)))) / B.gravity }
        const need = def.id ? 0.72 : f.fill ? 0.66 : 0.6
        f.gap = Math.round(Math.max(range(need), f.bus ? f.bus * 4 + 2 + f.landH * 1.8 : 0))
        f.land = Math.max(f.landH * LAND, range(1) * (def.id ? 1.34 : 1.2) - f.gap)
        f.min = Math.sqrt((v * need) ** 2 + 2 * B.gravity * f.h) // Mindesttempo am Rampenfuß
        // Tempo nach der Landung: Fallhöhe gibt Schwung, Luftwiderstand (rund 14 % Energie) und Aufprall kosten welchen
        v = 0.95 * Math.sqrt(v * v * 0.86 + 2 * B.gravity * (f.h - f.landH * 0.65))
        gas = Math.min(gas, B.cruise); drive(f.land * 0.62, () => -Math.atan(0.65 * f.landH / (0.62 * f.land)))
      }
      u += featLen(f)
    }
    seg[1] = Math.max(seg[1], u + def.runout)
  }
  // Runde schließen: Strecke im Kopf abfahren und eine passend ausgerichtete Gerade um den Rest verlängern
  let x = 0, z = 0, yaw = 0
  const dirs = []
  for (const s of segs) {
    if (s[0] === 'S') { dirs.push({ s, x: Math.sin(yaw), z: Math.cos(yaw) }); x += Math.sin(yaw) * s[1]; z += Math.cos(yaw) * s[1]; continue }
    const sg = s[0] === 'L' ? 1 : -1, y1 = yaw + sg * s[1] * Math.PI / 180
    x += sg * s[2] * (Math.cos(yaw) - Math.cos(y1)); z += sg * s[2] * (Math.sin(y1) - Math.sin(yaw)); yaw = y1
  }
  for (const [axis, e] of [['x', x], ['z', z]]) { const d = dirs.findLast(d => -Math.sign(e) * d[axis] > 0.99); if (d) d.s[1] += Math.abs(e) }
  return { ...def, segments: segs }
}

// G = Rasterweite der Höhenkarte in Metern (Spiel: 1, Unity-Export: 0,5)
export function buildTrack(def, G = 1) {
  const W = def.width, pts = [], feats = []
  let x = 0, z = 0, yaw = 0, s0 = 0
  for (const [type, a, b] of def.segments) {
    const turn = type !== 'S', len = turn ? a * Math.PI / 180 * b : a
    const n = Math.round(len / DS), ds = len / n, k = turn ? (type === 'L' ? 1 : -1) / b : 0
    if (!turn) for (const f of b || []) { const at = s0 + f.at; feats.push({ ...f, s: at, end: at + featLen(f) }) }
    for (let i = 0; i < n; i++) {
      pts.push({ x, z, yaw, k, s: s0 + i * ds })
      const m = yaw + k * ds / 2; x += Math.sin(m) * ds; z += Math.cos(m) * ds; yaw += k * ds
    }
    s0 += len
  }
  const N = pts.length, L = s0
  pts.forEach((p, i) => { p.x -= x * i / N; p.z -= z * i / N }) // Restfehler verteilen, Runde schließt
  const x0 = Math.floor(Math.min(...pts.map(p => p.x)) - 60), z0 = Math.floor(Math.min(...pts.map(p => p.z)) - 60)
  const nx = (Math.ceil(Math.max(...pts.map(p => p.x)) + 60) - x0) / G + 1, nz = (Math.ceil(Math.max(...pts.map(p => p.z)) + 60) - z0) / G + 1
  const ambient = (x, z) => {
    const e = Math.min(x - x0, z - z0, x0 + (nx - 1) * G - x, z0 + (nz - 1) * G - z)
    return BASE + 1.8 * Math.sin(x * 0.021 + 0.7) * Math.cos(z * 0.016) + 1.1 * Math.sin((x + z) * 0.037) + (13 + 4*Math.sin(x*.085 + z*.06) + 2.8*Math.sin(x*.16-z*.12)) * (1 - smooth(0, def.id ? 14 : 34, e))
  }
  const raw = pts.map(p => ambient(p.x, p.z))
  const avg = (get, r) => pts.map((_, i) => { let a = 0, c = 0; for (let j = -r; j <= r; j += 4) { a += get((i + j + N) % N); c++ } return a / c })
  const base = avg(i => raw[i], 60), bank = avg(i => -clamp(pts[i].k * 20, -BANK, BANK), 20)
  const featAt = s => feats.find(f => s >= f.s && s < f.end)
  const near = new Int32Array(nx * nz).fill(-1), best = new Float32Array(nx * nz).fill(1e9)
  const R = Math.ceil(W + SIDE), Rc = R / G
  pts.forEach((p, i) => {
    const cx = Math.round((p.x - x0) / G), cz = Math.round((p.z - z0) / G)
    for (let iz = cz - Rc; iz <= cz + Rc; iz++) for (let ix = cx - Rc; ix <= cx + Rc; ix++) {
      const q = (ix * G + x0 - p.x) ** 2 + (iz * G + z0 - p.z) ** 2, c = iz * nx + ix
      if (q < best[c]) { best[c] = q; near[c] = i }
    }
  })
  const H = new Float32Array(nx * nz), lat = new Float32Array(nx * nz).fill(999), dirt = new Float32Array(nx * nz)
  for (let iz = 0; iz < nz; iz++) for (let ix = 0; ix < nx; ix++) {
    const c = iz * nx + ix, X = ix * G + x0, Z = iz * G + z0, amb = ambient(X, Z), i = near[c]
    // Weite Hügel nur abseits der Strecke (nah an der Strecke bleibt alles wie geplant)
    const hill = (def.id ? .35 : .32) * (5.5 * Math.sin(X * 0.0105 + 1.3) * Math.cos(Z * 0.0125 - 0.4) + 2.4 * Math.sin(X * 0.026 + Z * 0.019) + 3)
    H[c] = amb + hill
    if (i < 0) continue
    const p = pts[i], dx = X - p.x, dz = Z - p.z
    const d = dx * Math.cos(p.yaw) - dz * Math.sin(p.yaw), dc = clamp(d, -W, W), along = dx * Math.sin(p.yaw) + dz * Math.cos(p.yaw)
    const s = p.s + clamp(along, -DS, DS), f = featAt(s), ad = Math.sqrt(best[c])
    const h = base[i] + bank[i] * dc, fh = f ? featHeight(f, s - f.s, d) : 0
    const hp = hill * smooth(W + 5, R, ad)
    // Hindernisse haben steile Seitenwände (rund 45°) statt weicher Hügel: Absprung, Tisch und Landung lesen sich als Sprung
    const fs = fh * (1 - smooth(W - 0.2, W + 1.4 + fh * 0.85, ad))
    H[c] = h + (amb - h) * smooth(W, W + SIDE, ad) + fs + hp
    lat[c] = ad
    dirt[c] = Math.max(1 - smooth(W, W + 2.5, ad), clamp(fs / 0.4, 0, 1), clamp((H[c] - fs - hp - amb - 0.6) / 1.5, 0, 1)) // Tisch-Seiten ganz aus Erde
  }
  const height = (x, z) => {
    const fx = clamp((x - x0) / G, 0, nx - 1.001), fz = clamp((z - z0) / G, 0, nz - 1.001), i = Math.floor(fx), j = Math.floor(fz), a = fx - i, b = fz - j, c = j * nx + i
    return (H[c] * (1 - a) + H[c + 1] * a) * (1 - b) + (H[c + nx] * (1 - a) + H[c + nx + 1] * a) * b
  }
  const cell = (x, z) => clamp(Math.round((z - z0) / G), 0, nz - 1) * nx + clamp(Math.round((x - x0) / G), 0, nx - 1)
  const at = s => pts[Math.floor((((s % L) + L) % L) / L * N) % N]
  return { W, L, N, pts, feats, H, lat, dirt, near, x0, z0, nx, nz, height, cell, at, featAt, base }
}
