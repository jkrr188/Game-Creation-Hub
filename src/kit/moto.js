import {atmosphere} from './moto/atmosphere.js'
import * as NATUR from './moto/natur.js'
import { ImprovedNoise } from 'three/addons/math/ImprovedNoise.js'
import { applyMat } from './materials.js'
import {tyreLines} from './moto/lines.js'
import {resetRide,wheelie,suspension,transmission,whipRoll,whipRate} from './moto/ride.js'
import {terrainRange, nearInstances} from './moto/distance.js'
import { yard } from './moto/yard.js'
// Motocross-Laufzeit: Strecke aus Segmenten -> Höhenkarte, Arcade-Motorrad, Tricks, Ego-Kamera.
// Rennen gegen KI-Fahrer mit Startgatter + TV-Wiederholung (moto/race.js), Streckenrand (moto/deko.js), Fahrer (moto/bike.js), HUD (moto/hud.js).
import { artDirection } from './moto/direction.js'
import * as THREE from 'three/webgpu'
import { PREFS } from './prefs.js'
import { applyStyle, loeseLichter, texFor, makeMaterial, styleBase, styleCam, texFlat } from './styles.js'
import { BUILD } from './models.js'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'
import { createFx } from './fx.js'
import { loadModel, modelSpec, reportModelError, loadTextureSet, groundSpec, loadSky } from './assets.js'
import { bedienteile, buildBike, textTex, mesh, box } from './moto/bike.js'
import { WERKSTEAM } from './moto/werksbike.js'
import { echtesMotorrad, schmutz } from './moto/ausruestung.js'
import { zerlegtesMotorrad } from './moto/zerlegen.js'
import { buildDeko } from './moto/deko.js'
import { baueOrte } from './moto/orte.js'
import { createGeist, createLawine, MODI } from './moto/modi.js'
import { createRivals, createRecorder, createDirector, newPose, applyPose, steerPivot, trackFrame, roostFx } from './moto/race.js'
import { createMotoHud } from './moto/hud.js'
import { ergebnis, fehlerListe } from './ergebnis.js'
import { baueBerge } from './moto/berge.js'
import { baueAlpin, HUETTE } from './moto/alpin.js'

const DS = 0.5, SIDE = 14, BASE = 6, FACE = 1.8, BANK = 0.46, LAND = 5 // FACE: Krümmung der Absprungrampe, BANK: Neigung der Anlieger, LAND: Länge des Landehangs je Meter Höhe
const COLORS = {
  toon: { dirt: 0xc07f45, grass: 0x76bf63 },
  lowpoly: { dirt: 0xd4a77a, grass: 0xa6c98a }, miniatur: { dirt: 0xd9904a, grass: 0x6fd04f }, gemalt: { dirt: 0x8a6440, grass: 0x5a7a38 },
  realistic: { dirt: 0x6e4f35, grass: 0x4c6a36 },
  comic: { dirt: 0xd08a40, grass: 0x55d040 }, aquarell: { dirt: 0xc09a70, grass: 0x9cbf80 }, retro: { dirt: 0xb8743a, grass: 0x7cc83c }, pixel: { dirt: 0xa07040, grass: 0x6fae4a }, neon: { dirt: 0x2a2038, grass: 0x182828 }, regen: { dirt: 0x26222a, grass: 0x16201e }, goldstunde: { dirt: 0x7a5636, grass: 0x5a6a2a }, endzeit: { dirt: 0x9a7048, grass: 0x8a7a48 }, frost: { dirt: 0x8a8278, grass: 0xc8d4de }, nebel: { dirt: 0x4a4034, grass: 0x2e3a28 },
}
const WHITE = new THREE.Color(0xffffff)
const clamp = (v, a, b) => Math.max(a, Math.min(b, v))
const wrap = a => Math.atan2(Math.sin(a), Math.cos(a))
const smooth = (a, b, x) => { const t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t) }
const fmt = t => `${Math.floor(t / 60)}:${(t % 60).toFixed(1).padStart(4, '0')}`
function seeded(seed) { let s = (seed * 48271) % 2147483647 || 1; return () => (s = (s * 16807) % 2147483647) / 2147483647 }

const featLen = f => ({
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
      if (f.huette) { const q = Math.abs(v - f.gap / 2); if (q < HUETTE.halb - 0.4 && Math.abs(d) < HUETTE.breit) return HUETTE.trauf + HUETTE.first * (1 - q / HUETTE.halb) } // Dach: rauf bis zum First, dahinter runter
      return v > f.gap - back ? f.landH * (v - f.gap + back) / back : 0
    }
    return f.landH * (1 - (v - f.gap) / f.land) ** 1.3
  }
  return 0
}

// Längsbeschleunigung: Gasstellung bestimmt Kraft und Endtempo (Gas weg = Motorbremse), dazu Hangabtrieb, Luft- und Rollwiderstand (auch für die Streckenplanung)
const wt = B => 175 / (B.weight || 175) // Gewicht: schwerer = zieht langsamer hoch
const accel = (B, v, thr, pitch, top, roll) => Math.max(-3, B.accel * wt(B) * (thr - v / top)) - B.gravity * Math.sin(pitch) - v * Math.abs(v) * 0.001 - clamp(v, -1, 1) * roll

// ---------- Anspruchsvolle Strecke (track.skill: true) ----------
// Kurven-Tempo, das die Reifen mit dosiertem Gas sauber halten (Grip + Anlieger, 10 % Reserve)
// bk = track.bank: steilere, hohle Anlieger. Gerechnet wird mit der Schräge auf der Fahrlinie (etwas außerhalb der Mitte)
const cornerV = (R, B, bk) => 0.9 * Math.sqrt(R * (B.grip + (bk ? Math.min(bk, 20 / R * bk / BANK) * (1 + 0.8 * LINIE) : Math.min(BANK, 20 / R)) * B.gravity))
const LINIE = 0.35 // Fahrlinie des Autopiloten in der Kurve: Anteil der halben Breite nach außen
// Tempo-Verlust beim Aufsetzen: im Landehang fast nichts, im Flachen bis 35 %
const landLoss = impact => clamp((impact - 7) * 0.05, 0, 0.35)
// Flugbahn ab der Kante (Höhe h) bis sie im Sinken die Höhe end erreicht, mit Luftwiderstand wie beim Fahren
// grade = Steigung der Geraden: h und end zählen dann ab der schrägen Grundlinie
function fly(v, theta, h, end, g, grade = 0) {
  let x = 0, y = h, hv = v * Math.cos(theta), vy = v * Math.sin(theta)
  for (let i = 0; i < 600 && !(vy < grade * hv && y - grade * x <= end); i++) { vy -= g / 60; const k = 1 - 0.0015 * Math.hypot(hv, vy) / 60; hv *= k; vy *= k; x += hv / 60; y += vy / 60 }
  return { x, hv, vy }
}
// Sprung so bauen, dass das geplante Tempo knapp vor der Mitte des Landehangs aufsetzt. Merkt sich das Tempo-Fenster am
// Rampenfuß (min/max): langsamer = zu kurz, schneller = über den Hang hinaus ins Flache. Gibt das Tempo nach dem Aufsetzen zurück.
const HIT = 0.45, SLOPE = 4.6
// def.landing / f.long = Landehang länger (1 = Standard), def.hit = wo das geplante Tempo aufsetzt (0.45 = knapp vor der Mitte):
// langer Hang + frühes Aufsetzen = weites Tempo-Fenster, auch Vollgas landet noch im Hang
function fitJump(f, B, def = {}, grade = 0) {
  const v = f.vLip, g = B.gravity, th = f.theta, at = f.hit ?? def.hit ?? HIT, long = f.long ?? def.landing ?? 1
  f.land = f.landH * SLOPE * long
  const hit = fly(v, th, f.h, f.landH * (1 - at) ** 1.3, g, grade)
  f.gap = Math.round(Math.max(6, f.bus ? f.bus * 4 + 2 + f.landH * 1.8 : f.huette ? 2 * (HUETTE.halb + 3 + f.landH * 1.8) : 0, hit.x - at * f.land))
  const solve = ok => { let a = 0.3, c = 1.8; for (let i = 0; i < 18; i++) { const q = (a + c) / 2; if (ok(q)) c = q; else a = q } return c }
  const lo = solve(q => fly(v * q, th, f.h, f.landH, g, grade).x >= f.gap + 0.5), hi = solve(q => fly(v * q, th, f.h, f.landH * 0.1, g, grade).x >= f.gap + 0.85 * f.land)
  const foot = q => Math.sqrt(Math.max(16, f.v0 * f.v0 + v * v * (q * q - 1)))
  f.min = foot(lo); f.max = foot(hi)
  const a = Math.atan(1.3 / (SLOPE * long) * (1 - at) ** 0.3 - grade), impact = -hit.vy * Math.cos(a) - hit.hv * Math.sin(a)
  return (hit.hv * Math.cos(a) - hit.vy * Math.sin(a)) * (1 - landLoss(impact))
}

// Streckenplaner: fährt jede Gerade mit normalem Gas (oder f.gas) durch und setzt jede Landung dorthin, wo man wirklich ankommt.
function design(def, B) {
  // Vierter Wert einer Geraden: { grade: Steigung (0.06 = 6 % bergauf), paar: 'name' = gleich lang wie alle mit demselben Namen }
  const segs = def.segments.map(([t, a, b, o]) => t === 'S' ? [t, a, (b || []).map(f => ({ ...f })), o || {}] : [t, a, b])
  const straights = segs.filter(s => s[0] === 'S'), skill = def.skill && !def.id
  for (const seg of straights) {
    const turn = segs[(segs.indexOf(seg) - 1 + segs.length) % segs.length] // Kurve davor bestimmt das Tempo am Anfang der Geraden
    let u = 0, v = skill && turn[0] !== 'S' ? Math.min(cornerV(turn[2], B, def.bank), B.topSpeed * 0.85) : def.cornerSpeed, gas = B.cruise
    const grade = seg[3].grade || 0, tilt = a => grade ? Math.atan(Math.tan(a) + grade) : a
    const drive = (len, pitch) => { for (let x = 0; x < len; x += 0.25) v = Math.sqrt(Math.max(25, v * v + 0.5 * accel(B, v, gas, tilt(pitch(x)), B.topSpeed, 0.3))) }
    for (const f of seg[2]) {
      if (f.type === 'start') continue
      gas = skill ? 1 : f.gas ?? B.cruise; drive(f.run, () => 0); u += f.run; f.at = u
      if (skill) v *= f.slow || 1 // slow: 0.8 = mit 80 % des möglichen Tempos anfahren (vorher bremsen)
      f.v0 = v
      if (f.type === 'double') {
        const face = x => Math.atan(FACE * f.h / f.up * (x / f.up) ** (FACE - 1))
        drive(f.up, face)
        f.theta = tilt(face(f.up * 0.93)); f.vLip = v
        if (skill) {
          f.landH ??= f.h; v = fitJump(f, B, def, grade)
          drive(f.land * (1 - (f.hit ?? def.hit ?? HIT)), () => -Math.atan(0.8 / (SLOPE * (f.long ?? def.landing ?? 1)))); u += featLen(f); continue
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
  for (const s of straights) if (s[3].paar) s[1] = Math.max(...straights.filter(q => q[3].paar === s[3].paar).map(q => q[1]))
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

function buildTrack(def) {
  const W = def.width, pts = [], feats = []
  let x = 0, z = 0, yaw = 0, s0 = 0, up = 0
  for (const [type, a, b, o] of def.segments) {
    const turn = type !== 'S', len = turn ? a * Math.PI / 180 * b : a
    const n = Math.round(len / DS), ds = len / n, k = turn ? (type === 'L' ? 1 : -1) / b : 0
    if (!turn) for (const f of b || []) { const at = s0 + f.at; feats.push({ ...f, s: at, end: at + featLen(f) }) }
    for (let i = 0; i < n; i++) {
      pts.push({ x, z, yaw, k, s: s0 + i * ds, up })
      if (!turn && o?.grade) up += o.grade * ds
      const m = yaw + k * ds / 2; x += Math.sin(m) * ds; z += Math.cos(m) * ds; yaw += k * ds
    }
    s0 += len
  }
  const N = pts.length, L = s0
  pts.forEach((p, i) => { p.x -= x * i / N; p.z -= z * i / N; p.up -= up * i / N }) // Restfehler verteilen, Runde schließt
  const x0 = Math.floor(Math.min(...pts.map(p => p.x)) - 60), z0 = Math.floor(Math.min(...pts.map(p => p.z)) - 60)
  const nx = Math.ceil(Math.max(...pts.map(p => p.x)) + 60) - x0 + 1, nz = Math.ceil(Math.max(...pts.map(p => p.z)) + 60) - z0 + 1
  const ambient = (x, z) => {
    const e = Math.min(x - x0, z - z0, x0 + nx - 1 - x, z0 + nz - 1 - z)
    return BASE + (def.base ?? 1) * (1.8 * Math.sin(x * 0.021 + 0.7) * Math.cos(z * 0.016) + 1.1 * Math.sin((x + z) * 0.037)) + (13 + 4*Math.sin(x*.085 + z*.06) + 2.8*Math.sin(x*.16-z*.12)) * (def.rand ?? 1) * (1 - smooth(0, def.id ? 14 : 34, e))
  }
  const raw = pts.map(p => ambient(p.x, p.z))
  const avg = (get, r, st = 4) => pts.map((_, i) => { let a = 0, c = 0; for (let j = -r; j <= r; j += st) { a += get((i + j + N) % N); c++ } return a / c })
  // Höhenlage der Strecke (grade): die Fahrbahn folgt ihr genau, das Gelände über ein grobes Feld (8 m), nach Abstand gewichtet
  const steigt = pts.some(p => Math.abs(p.up) > 0.01), upS = steigt ? avg(i => pts[i].up, 40) : null
  let upAt = () => 0
  if (steigt) {
    const G = 8, gx = Math.ceil(nx / G) + 2, gz = Math.ceil(nz / G) + 2, F = new Float32Array(gx * gz)
    for (let j = 0; j < gz; j++) for (let i = 0; i < gx; i++) {
      const X = x0 + i * G, Z = z0 + j * G; let a = 0, w = 0
      for (let q = 0; q < N; q += 12) { const k = 1 / ((pts[q].x - X) ** 2 + (pts[q].z - Z) ** 2 + 40) ** 2; a += upS[q] * k; w += k }
      F[j * gx + i] = a / w
    }
    upAt = (X, Z) => {
      const u = (X - x0) / G, v = (Z - z0) / G, i = clamp(Math.floor(u), 0, gx - 2), j = clamp(Math.floor(v), 0, gz - 2), a = clamp(u - i, 0, 1), b = clamp(v - j, 0, 1), c = j * gx + i
      return (F[c] * (1 - a) + F[c + 1] * a) * (1 - b) + (F[c + gx] * (1 - a) + F[c + gx + 1] * a) * b
    }
  }
  const base = avg(i => raw[i], 60).map((h, i) => steigt ? h + upS[i] : h)
  // Anlieger: in 0,5-m-Schritten mitteln (gröber ergibt Stufen in der Fahrbahn). Mit track.bank zweimal über 28 m:
  // die Schräge kommt und geht ohne Knick, sonst hebt das Motorrad am Kurvenausgang ab
  const BK = def.bank ?? BANK, bank1 = avg(i => -clamp(pts[i].k * 20 * BK / BANK, -BK, BK), def.bank ? 28 : 20, 1), bank = def.bank ? avg(i => bank1[i], 28, 1) : bank1
  // track.bank: hohles Profil, nach außen immer steiler (am Rand 1,8-fach)
  const quer = (i, d) => bank[i] * d * (def.bank && bank[i] * d > 0 ? 1 + 0.4 * Math.abs(d) / W : 1)
  const steil = (i, d) => Math.abs(bank[i]) * (def.bank && bank[i] * d > 0 ? 1 + 0.8 * Math.min(1, Math.abs(d) / W) : 1)
  const bogen = def.lines ? avg(i => clamp(pts[i].k * 40, -1, 1), 20) : null // Kurve mit Richtung, weich ein- und ausgeblendet (Fahrlinien)
  const featAt = s => feats.find(f => s >= f.s && s < f.end)
  const near = new Int32Array(nx * nz).fill(-1), best = new Float32Array(nx * nz).fill(1e9)
  const R = Math.ceil(W + SIDE)
  pts.forEach((p, i) => {
    const cx = Math.round(p.x - x0), cz = Math.round(p.z - z0)
    for (let iz = cz - R; iz <= cz + R; iz++) for (let ix = cx - R; ix <= cx + R; ix++) {
      const q = (ix + x0 - p.x) ** 2 + (iz + z0 - p.z) ** 2, c = iz * nx + ix
      if (q < best[c]) { best[c] = q; near[c] = i }
    }
  })
  const H = new Float32Array(nx * nz), lat = new Float32Array(nx * nz).fill(999), dirt = new Float32Array(nx * nz)
  for (let iz = 0; iz < nz; iz++) for (let ix = 0; ix < nx; ix++) {
    const c = iz * nx + ix, X = ix + x0, Z = iz + z0, amb = ambient(X, Z) + upAt(X, Z), i = near[c]
    // Weite Hügel nur abseits der Strecke (nah an der Strecke bleibt alles wie geplant)
    const hill = (def.id ? .35 : .32) * (def.hills ?? 1) * (5.5 * Math.sin(X * 0.0105 + 1.3) * Math.cos(Z * 0.0125 - 0.4) + 2.4 * Math.sin(X * 0.026 + Z * 0.019) + 3)
    H[c] = amb + hill
    if (i < 0) continue
    const p = pts[i], dx = X - p.x, dz = Z - p.z
    const d = dx * Math.cos(p.yaw) - dz * Math.sin(p.yaw), dc = clamp(d, -W, W), along = dx * Math.sin(p.yaw) + dz * Math.cos(p.yaw)
    const s = p.s + clamp(along, -DS, DS), f = featAt(s), ad = Math.sqrt(best[c])
    const h = base[i] + quer(i, dc), fh = f ? featHeight(f, s - f.s, d) : 0
    const hp = hill * smooth(W + 5, R, ad)
    // Hindernisse haben steile Seitenwände (rund 45°) statt weicher Hügel: Absprung, Tisch und Landung lesen sich als Sprung
    const fs = fh * (1 - smooth(W - 0.2, W + 1.4 + fh * 0.85, ad))
    H[c] = h + (amb - h) * smooth(W, W + SIDE, ad) + fs + hp
    lat[c] = ad
    dirt[c] = Math.max(1 - smooth(W, W + 2.5, ad), clamp(fs / 0.4, 0, 1), clamp((H[c] - fs - hp - amb - 0.6) / 1.5, 0, 1)) // Tisch-Seiten ganz aus Erde
  }
  // Schlucht (f.schlucht = Tiefe): Graben quer durch die Lücke, unter der Fahrbahn gerade, daneben mit unruhigen Wänden
  let schlucht = null
  for (const f of feats) {
    if (!f.schlucht || !(f.gap > 14)) continue
    schlucht ||= new Float32Array(nx * nz)
    const i0 = Math.floor((f.s + f.up) / L * N) % N, p = pts[i0], sy = Math.sin(p.yaw), cy = Math.cos(p.yaw), RW = 62
    f.grund = base[i0] - f.schlucht
    for (let iz = 1; iz < nz - 1; iz++) for (let ix = 1; ix < nx - 1; ix++) {
      const dx = ix + x0 - p.x, dz = iz + z0 - p.z, a = dx * sy + dz * cy
      if (a <= -6 || a >= f.gap + 6) continue
      const d = Math.abs(dx * cy - dz * sy); if (d > RW) continue
      const c = iz * nx + ix, wild = smooth(W, W + 9, d) * (2.6 * Math.sin(d * 0.19 + a * 0.03) + 1.4 * Math.sin(d * 0.47 + 1))
      const e = Math.min(a, f.gap - a) + wild
      if (near[c] >= 0 && (pts[near[c]].s < f.s - 4 || pts[near[c]].s > f.end + 4)) continue // andere Streckenteile bleiben heil
      const m = smooth(1.2, 8, e) * (1 - smooth(40, RW, d))
      if (m <= 0) continue
      H[c] += (f.grund - H[c]) * m; schlucht[c] = m; dirt[c] *= 1 - smooth(0.02, 0.2, m)
    }
  }
  // Schnee ab einer Höhe (track.snow: { from, to } in m über dem Start), unruhige Grenze
  let snow = null
  if (def.snow) {
    snow = new Float32Array(nx * nz)
    for (let iz = 0; iz < nz; iz++) for (let ix = 0; ix < nx; ix++) {
      const X = ix + x0, Z = iz + z0
      snow[iz * nx + ix] = smooth(def.snow.from, def.snow.to, upAt(X, Z) + 1.7 * Math.sin(X * 0.052 + 0.6) * Math.cos(Z * 0.047) + 0.8 * Math.sin(X * 0.17 + Z * 0.13) + 0.4 * Math.sin(X * 0.61 - Z * 0.53))
    }
  }
  const height = (x, z) => {
    const fx = clamp(x - x0, 0, nx - 1.001), fz = clamp(z - z0, 0, nz - 1.001), i = Math.floor(fx), j = Math.floor(fz), a = fx - i, b = fz - j, c = j * nx + i
    return (H[c] * (1 - a) + H[c + 1] * a) * (1 - b) + (H[c + nx] * (1 - a) + H[c + nx + 1] * a) * b
  }
  const cell = (x, z) => clamp(Math.round(z - z0), 0, nz - 1) * nx + clamp(Math.round(x - x0), 0, nx - 1)
  const at = s => pts[Math.floor((((s % L) + L) % L) / L * N) % N]
  return { W, L, N, pts, feats, H, lat, dirt, near, x0, z0, nx, nz, height, cell, at, featAt, base, bogen, schlucht, snow, bank: def.bank, steil }
}
// Der Track Builder (und das Jump Lab, zurzeit ohne Menüknopf) baut auf flachem Grund ohne Alpen-Extras (Steigung, Schnee, Schlucht, Hütte, Fahrlinien)
const flach = def => ({ ...def, snow: null, lines: false, bank: undefined, rand: 1, segments: def.segments.map(([t, a, b, o]) => t === 'S' ? [t, a, (b || []).map(({ schlucht, huette, ...f }) => schlucht || huette ? { ...f, fill: true } : f), o ? { ...o, grade: 0 } : o] : [t, a, b]) })

function buildCow() {
  const g = new THREE.Group()
  g.add(box(0.9, 0.9, 1.7, 0xffffff, [0, 1.1, 0]), box(0.92, 0.4, 0.5, 0x222222, [0, 1.3, -0.3]), box(0.5, 0.5, 0.6, 0xffffff, [0, 1.6, 1.05]), box(0.42, 0.25, 0.15, 0xf4a6b0, [0, 1.48, 1.4]))
  for (const x of [-0.3, 0.3]) for (const z of [-0.6, 0.6]) g.add(box(0.2, 0.7, 0.2, 0x222222, [x, 0.35, z]))
  return g
}

export function runMoto({ scene, camera, renderer, spec, audio, hud }) {
  let workshop
  const building = !!spec.mxMode
  const B = spec.bike, T = buildTrack(design(building ? flach(spec.track) : spec.track, B)), rnd = seeded(7)
  // Anspruchsvolle Strecke: Kurven mit Richttempo, Liste { s, v, k } für Anzeige, Gegner und Autopilot
  const SKILL = !!spec.track.skill && !spec.track.id, corners = []
  if (SKILL) {
    T.cornerV = k => cornerV(1 / Math.abs(k), B, T.bank)
    T.pts.forEach((p, i) => { if (p.k && p.k !== T.pts[(i - 1 + T.N) % T.N].k) corners.push({ s: p.s, v: T.cornerV(p.k), k: p.k }) })
  }
  const ctx = { scene, renderer, lights: [], light: spec.world?.light, noCut: building, berge: !building && !!spec.world?.berge }, fx = createFx(scene, { wolke: NATUR.wolkenBild }), root = new THREE.Group(); scene.add(root); fx.setGround(T.height)
  const cams = spec.camera; let camIndex = 0, style = spec.style, quality = spec.quality, inp = {}
  // Rennen: spec.race = { opponents: 0–5 (0 = freie Fahrt), laps } – Startgatter vor der Ziellinie (Hindernis „start“)
  // race.modus: 'rennen' | 'ko' (je Runde fällt der Letzte raus) | 'geist' (gegen die eigene Bestfahrt) | 'lawine' (vor der Schneewand her), siehe moto/modi.js
  const RACE = spec.race || {}, MODUS = !building && MODI.includes(RACE.modus) ? RACE.modus : 'rennen', SOLO = MODUS === 'geist' || MODUS === 'lawine', KO = MODUS === 'ko', LAW = MODUS === 'lawine'
  const nRiv = building || SOLO ? 0 : clamp(Math.round(RACE.opponents ?? 0), KO ? 2 : 0, 5), raceOn = nRiv > 0 || SOLO, LAPS = SOLO ? 1 : KO ? nRiv : clamp(Math.round(RACE.laps ?? 3), 1, 9)
  const startS = T.feats.find(f => f.type === 'start')?.s ?? 0, gateS = Math.max(1.6, startS - 6), SLOTS = [-0.75, 0.75, -2.25, 2.25, -3.75, 3.75], rrnd = seeded(11)
  // flow 0..1: Leiste über dem Tacho (bis +8 % Spitze) · perfekt = perfekte Landungen · gott = Prüf-Bot wird nicht von der Lawine gefangen
  const g = { score: 0, combo: 1, flow: 0, flowMax: 0, perfekt: 0, gott: false, over: false, paused: false, ergebnis: null, fx, get spannung() { return spannung() }, rnd, text: spec.text || {}, toast: (t, ms = 1400) => hud.toast(t, ms), enemies: () => [], get bike() { return b }, // bike: x/y/z, speed (m/s), ground, crash …
    get race() { return raceInfo() }, // { on, phase: 'start'|'race'|'ziel'|'frei', place, total, lap, laps, time }
    add: (obj, o) => addObject(obj, o), remove: obj => obj?.parent?.remove(obj), build: BUILD, THREE, get scene() { return root } }
  // Fehler in Hooks: abgefangen, in errors() gesammelt (höchstens 50), das Rennen läuft weiter
  const fehler = fehlerListe({ zeit: () => clock })
  const call = (n, ...a) => fehler.fang(n, () => spec.on?.[n]?.(g, ...a))
  // Eigene Objekte (g.add): nur Deko, ohne Kollision. Ohne y: auf das Gelände bei (x, z).
  function addObject(obj, o = {}) {
    if (!obj?.isObject3D) throw new Error('g.add braucht ein 3D-Objekt (z. B. g.build.gate())')
    if (o.x != null || o.z != null) { const x = o.x ?? 0, z = o.z ?? 0; obj.position.set(x, o.y ?? T.height(x, z), z) }
    if (o.yaw != null) obj.rotation.y = o.yaw * Math.PI / 180
    root.add(obj)
    obj.traverse(m => { if (m.isMesh && m.userData.role) { m.material = makeMaterial(style, m.userData.role, m.userData.matOpts); m.castShadow = quality !== 'low' && m.userData.castShadow !== false; m.receiveShadow = quality !== 'low' } })
    return obj
  }

  // ---------- Landschaft ----------
  const grain = textTex(256, 256, c => {
    c.fillStyle = '#e8e8e8'; c.fillRect(0, 0, 256, 256)
    for (let i = 0; i < 5000; i++) { const v = 150 + Math.floor(rnd() * 105), s = 1 + rnd() * 3; c.fillStyle = `rgba(${v},${v},${v},.55)`; c.fillRect(rnd() * 256, rnd() * 256, s, s) }
  })
  grain.wrapS = grain.wrapT = THREE.RepeatWrapping; grain.anisotropy = 8
  const mischt = !building // Rennstrecken mischen Wiese, Erde, Fels und Schnee aus Fotos (Track Builder: ein Boden, er wird umgegraben)
  const chunks = [], CH = 60, blocks = new Map() // je 2×2 Stücke zu einem Mesh (weniger Draw-Calls), Auflösung je Stück
  for (let cz = 0; cz < T.nz - 1; cz += CH) for (let cx = 0; cx < T.nx - 1; cx += CH) {
    const w = Math.min(CH, T.nx - 1 - cx), l = Math.min(CH, T.nz - 1 - cz), P = [], Nn = [], UV = [], cells = [], I = []
    // Fern der Strecke reicht ein grobes Netz: spart bei der großen Karte den Großteil der Dreiecke
    let close = false
    for (let j = 0; j <= l && !close; j++) for (let i = 0; i <= w; i++) { const c = (cz + j) * T.nx + cx + i; if (T.lat[c] < 900 || T.schlucht?.[c] > 0) { close = true; break } }
    const st = building || close ? 1 : 4, steps = n => { const a = []; for (let i = 0; i < n; i += st) a.push(i); a.push(n); return a }, xs = steps(w), zs = steps(l), Mi = []
    for (const [jj, j] of zs.entries()) for (const [ii, i] of xs.entries()) {
      const X = cx + i + T.x0, Z = cz + j + T.z0, gx = T.height(X - 1, Z) - T.height(X + 1, Z), gz = T.height(X, Z - 1) - T.height(X, Z + 1), q = Math.hypot(gx, 2, gz)
      const c = (cz + j) * T.nx + cx + i
      P.push(X, T.H[c], Z); UV.push((cx + i) / 5, (cz + j) / 5);Nn.push(gx / q, 2 / q, gz / q); cells.push(c)
      if (mischt) { // Bodenmischung: Schnee, Fels (steile Hänge, Schlucht), Erde
        const erde = T.dirt[c], fels = Math.max(smooth(0.84, 0.68, 2 / q), (T.schlucht?.[c] || 0) * 0.6) * (1 - erde)
        Mi.push((T.snow?.[c] || 0) * (1 - 0.92 * erde) * (1 - 0.8 * fels), fels, erde)
      }
      if (i < w && j < l) { const a = jj * xs.length + ii, b = a + xs.length; I.push(a, b, a + 1, a + 1, b, b + 1) }
    }
    const geo = new THREE.BufferGeometry()
    geo.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); geo.setAttribute('normal', new THREE.Float32BufferAttribute(Nn, 3))
    geo.setAttribute('uv', new THREE.Float32BufferAttribute(UV, 2))
    geo.setAttribute('color',new THREE.Float32BufferAttribute(new Float32Array(P.length), 3)); geo.setIndex(I)
    if (mischt) geo.setAttribute('mischung', new THREE.Float32BufferAttribute(Mi, 3))
    const key = building ? cx+':'+cz : Math.floor(cx / (CH * 2)) + ':' + Math.floor(cz / (CH * 2))
    if (!blocks.has(key)) blocks.set(key, []); blocks.get(key).push({ geo, cells, w, l })
  }
  for (const list of blocks.values()) {
    const geo = list.length > 1 ? mergeGeometries(list.map(c => c.geo), false) : list[0].geo, cells = list.flatMap(c => c.cells)
    if (list.length > 1) list.forEach(c => c.geo.dispose())
    const m = mesh(geo, 0xffffff, null, null, 'rock'); m.userData.matOpts = { color: 0xffffff, vertexColors: true, map: grain }; m.userData.castShadow = false
    root.add(m); chunks.push({ geo, cells, m, lod: building ? terrainRange(geo,list[0].w,list[0].l) : null })
  }
  const fleckig = new ImprovedNoise()
  function paint() {
    const pal = COLORS[style] || COLORS[styleBase(style)] || COLORS.toon, a = new THREE.Color(pal.grass), b = new THREE.Color(pal.dirt), c = new THREE.Color()
    const look = spec.artStyles?.[style]
    // Mit heruntergeladenem Gelände-Boden: Bild in Originalfarbe, Fahrbahn nur leicht erdig getönt
    if (groundTex && texFor(groundTex.set, style) && !texFlat(style)) { if (styleBase(style) === 'realistic') a.set(0xffffff); else a.lerp(WHITE, style === 'retro' ? 0.25 : 0.6); b.lerp(WHITE, style === 'retro' ? 0.2 : 0.45) } // Retro: satte Wiese, sonst wird der Hang im Abendlicht grau
    if (look) {
      a.set(look.grass)
      b.lerp(new THREE.Color(look.road), .55)
    }
    // world.hell: dunkle Boden-Bilder in Realistisch aufhellen (wie track.hell bei der Fahrbahn)
    if (W.hell && groundTex && styleBase(style) === 'realistic' && style !== 'neon') { a.multiplyScalar(W.hell); b.multiplyScalar(W.hell) }
    // Gemischter Boden: Schnee und Fels bringen ihre Farbe selbst mit, in Realistisch auch die Erde (Bild der Fahrbahn)
    if (mischt && trackTex && styleBase(style) === 'realistic' && texFor(trackTex.set, style)) b.set(look?.road ?? 0xffffff)
    for (const ch of chunks) {
      const at = ch.geo.attributes.color, mi = ch.geo.attributes.mischung
      ch.cells.forEach((k, i) => {
        c.copy(a).lerp(b, T.dirt[k])
        if (mi) c.lerp(WHITE, Math.max(mi.getX(i), mi.getY(i)))
        const rut = T.lat[k] > 1 && T.lat[k] < 2.2 ? 0.8 : 1, X = k % T.nx, Z = Math.floor(k / T.nx)
        // große Flecken: feuchte und trockene Erde, sattes und helles Gras
        const n1 = fleckig.noise(X * 0.043, 1.7, Z * 0.043), n2 = fleckig.noise(X * 0.19, 5.1, Z * 0.19), patch = 0.95 + 0.26 * n1 + 0.2 * n2
        c.r *= 1 - 0.14 * n1 - 0.08 * n2; c.b *= 1 - 0.1 * n1 // trockene Stellen gelber, feuchte satter
        c.multiplyScalar(patch * rut * (0.92 + ((k * 7919) % 97) / 97 * 0.16)); at.setXYZ(i, c.r, c.g, c.b)
      })
      at.needsUpdate = true
    }
  }

  // ---------- Heruntergeladene Böden: world.ground = Gelände, track.surface = Fahrbahn (eigenes Band über der Strecke) ----------
  const W = spec.world || {}
  let groundTex = null, trackTex = null, ribbon = null
  let schneeTex = null, felsTex = null // Bilder für Schnee (track.snow) und steile Hänge (lib:schnee, lib:fels), lädt init()
  const HELL = spec.track?.hell || 1 // track.hell: Fahrbahn-Bild aufhellen (dunkle Schlamm-Bilder)
  const FELS_TON = { grube: [1.45, 0.82, 0.58], wald: [0.72, 0.84, 0.72] }[W.ort] || [0.86, 0.95, 1.12]
  const tileOf = gs => gs.tile > 0 ? gs.tile : gs.repeat > 0 ? 120 / gs.repeat : 4
  function applyTerrain() {
    const erde = trackTex && texFor(trackTex.set, 'realistic') ? trackTex : null
    // Alpen: grauer Fels, Lehmgrube: roter, Wald: dunkler, bemooster (das Fels-Bild selbst ist ockerfarben)
    const mix = mischt ? { snow: schneeTex?.map || null, rock: felsTex?.map || null, dirt: erde?.set.map || null, rs: 5 / 3.2, rr: 5 / 4.5, rd: erde ? 5 / tileOf(erde.spec) : 1, hell: HELL,
      wiese: groundTex ? /gras|grass/i.test(String(groundTex.spec.texture)) : !!T.snow, felsTon: FELS_TON,
      grund: groundTex?.set.map || null, rg: groundTex ? 5 / tileOf(groundTex.spec) : 1, grundN: groundTex?.set.normalMap || null, dirtN: erde?.set.normalMap || null, rockN: felsTex?.normalMap || null } : null
    for (const ch of chunks) {
      const o = ch.m.userData.matOpts
      o.nearDetail = true
      if (mix) o.mix = mix
      if (groundTex) { o.texSet = groundTex.set; o.texRepeat = 5 / tileOf(groundTex.spec) } else { delete o.texSet; delete o.texRepeat }
    }
    paint()
  }
  // Fahrbahn-Band entlang der Mittellinie (je 1 m eine Reihe, quer im Rennen alle 0,37 m, damit einzelne Rillen zu sehen sind), folgt Höhe, Anliegern und Sprüngen.
  // Vertex-Farben: dunkle Spurrillen auf der Ideallinie, Bremswellen vor Kurven, helle lose Erde auf Absprüngen,
  // feuchter Anlieger außen. Realistisch mit Bibliotheks-Bild (track.surface), sonst gemalte Reifenspuren.
  const rutTex = textTex(256, 256, (c, w, h) => {
    c.fillStyle = '#d8d8d8'; c.fillRect(0, 0, w, h)
    for (let i = 0; i < 2600; i++) { const v = 140 + Math.floor(rnd() * 115); c.fillStyle = `rgba(${v},${v},${v},.5)`; c.fillRect(rnd() * w, rnd() * h, 1 + rnd() * 3, 1 + rnd() * 3) }
    for (let k = 0; k < 7; k++) { const x0 = rnd() * w; c.strokeStyle = `rgba(60,60,60,${0.18 + rnd() * 0.2})`; c.lineWidth = 3 + rnd() * 6; c.beginPath(); for (let y = 0; y <= h; y += 16) c.lineTo(x0 + Math.sin(y * 0.03 + k) * 6, y); c.stroke() }
  })
  rutTex.wrapS = rutTex.wrapT = THREE.RepeatWrapping; rutTex.repeat.set(1 / 3, 1 / 3); rutTex.anisotropy = 8
  // Spuren in der Kurve bei Seitenabstand d: [außen im Anlieger, innen in der Rinne, lose Mitte], je 0..1 (Bild und Seitenhalt)
  function spuren(bogen, d) {
    const k = Math.abs(bogen), o = -Math.sign(bogen) * d / T.W // o = +1 außen, −1 innen
    return [k * Math.exp(-(((o - 0.62) / 0.24) ** 2)), k * Math.exp(-(((o + 0.56) / 0.19) ** 2)), k * Math.exp(-((o / 0.22) ** 2))]
  }
  function buildRibbon() {
    // Relief (nur im Bild, die Fahrphysik bleibt auf dem Gelände): Rillen, Grate, Bremswellen, loser Wall am Kurvenrand, höchstens ±4 cm. Um Start und Turbo flach.
    const glatt = T.feats.filter(f => f.type === 'start' || f.type === 'turbo').map(f => f.type === 'turbo' ? f.s + 2 : f.s)
    // Ab Hoch doppelt so viele Reihen; `krume` = feine Unebenheit (Höhe in m), kippt auch die Normale: Streiflicht zeigt Buckel und Tritte
    const dicht = !building && quality !== 'low' && quality !== 'medium', krume = (s, d) => 0.013 * fleckig.noise(s * 0.95, 7.7, d * 1.9) + 0.008 * fleckig.noise(s * 0.5, 2.1, d * 3.7)
    const hw = T.W + 0.5, n = building ? 24 : quality === 'low' ? 40 : dicht ? 64 : 52, cols = n + 1, P = [], Nn = [], UV = [], C = [], I = [], Mi = []
    const rows = []; for (let i = 0; i < T.N; i += dicht ? 1 : 2) rows.push(T.pts[i]); rows.push({ ...T.pts[0], s: T.L })
    const cornerIn = new Float32Array(T.N) // 1 = kurz vor einer Kurve (Bremswellen)
    for (let i = 0; i < T.N; i++) if (Math.abs(T.pts[i].k) > 1e-4 && !T.pts[(i - 1 + T.N) % T.N].k) for (let j = 1; j < 50; j++) cornerIn[(i - j + T.N) % T.N] = Math.max(cornerIn[(i - j + T.N) % T.N], 1 - j / 50)
    for (const p of rows) {
      const i = Math.min(T.N - 1, Math.round(p.s / T.L * T.N)) % T.N, f = T.featAt(p.s % T.L), line = Math.sin(p.s * 0.013) * 1.6 - Math.sign(p.k) * clamp(Math.abs(p.k) * 40, 0, 1) * 2.5
      const rillen = [[0, 0.55, 0.42], [2.4 + 0.5 * Math.sin(p.s * 0.031), 0.48, 0.32], [-2.1 + 0.6 * Math.sin(p.s * 0.023 + 2), 0.48, 0.3], [-4.1 + 0.5 * Math.sin(p.s * 0.041 + 4), 0.42, 0.2]] // [Abstand zur Ideallinie, Breite, Tiefe]
      for (let j = 0; j < cols; j++) {
        const d = -hw + 2 * hw * j / n, x = p.x + Math.cos(p.yaw) * d, z = p.z - Math.sin(p.yaw) * d
        const gx = T.height(x - 1, z) - T.height(x + 1, z), gz = T.height(x, z - 1) - T.height(x, z + 1), q = Math.hypot(gx, 2, gz)
        UV.push(d, p.s)
        // Spurrillen: vier Rinnen, die sich nähern und trennen; die Ideallinie ist die tiefste. Dunkler Kern, heller aufgeworfener
        // Rand, und die Normale kippt an den Flanken: so zeichnet die Sonne echtes Relief statt nur dunkler Streifen.
        // In Kurven übernehmen die Fahrlinien (track.lines)
        const gerade = T.bogen ? 1 - Math.abs(T.bogen[i]) : 1
        let dunkel = 0.1 * Math.exp(-((d - line) ** 2) / 4), kipp = 0
        for (const [ab, breit, tief] of rillen) {
          const u = (d - line - ab) / breit, e = Math.exp(-u * u)
          dunkel += tief * (e - 0.4 * Math.exp(-((Math.abs(u) - 1.8) ** 2) / 0.4)); kipp -= 1.5 * tief * u * e / breit
        }
        let k = 1.1 - dunkel * gerade
        let relief = 0, qx = 0, qz = 0
        if (!building) {
          const frei = Math.min(1, ...glatt.map(s => smooth(2.5, 6, Math.abs(p.s - s)))), kurve = clamp(Math.abs(p.k) * 40, 0, 1), aussen = p.k ? -Math.sign(p.k) * d / hw : 0
          relief = -0.09 * (dunkel - 0.08) * gerade + 0.02 * cornerIn[i] * Math.sin(p.s * 2.1) + 0.035 * kurve * smooth(0.6, 0.85, aussen) + 0.014 * fleckig.noise(p.s * 0.55, 3.3, d * 0.9) + krume(p.s, d)
          const rand = frei * smooth(hw, hw - 0.7, Math.abs(d))
          relief = clamp(relief, -0.025, 0.04) * rand
          const fd = (krume(p.s, d + 0.08) - krume(p.s, d - 0.08)) / 0.16 * 2.2 * rand, fs = (krume(p.s + 0.2, d) - krume(p.s - 0.2, d)) / 0.4 * 2.2 * rand // Gefälle quer und längs, im Licht etwas übertrieben
          qx = -(fd * Math.cos(p.yaw) + fs * Math.sin(p.yaw)); qz = fd * Math.sin(p.yaw) - fs * Math.cos(p.yaw)
        }
        P.push(x, T.height(x, z) + 0.055 + relief, z)
        const nx = gx / q + (building ? 0 : kipp * gerade * Math.cos(p.yaw)) + qx, ny = 2 / q, nz = gz / q - (building ? 0 : kipp * gerade * Math.sin(p.yaw)) + qz, nl = Math.hypot(nx, ny, nz)
        Nn.push(nx / nl, ny / nl, nz / nl)
        // Fahrlinien (track.lines): in der Kurve zwei dunkle, festgefahrene Spuren (außen im Anlieger, innen in der Rinne), dazwischen helle lose Erde
        if (T.bogen) { const [au, inn, lose] = spuren(T.bogen[i], d); k *= 1 - 0.4 * au - 0.34 * inn + 0.2 * lose }
        k *= 1 - 0.16 * cornerIn[i] * Math.max(0, Math.sin(p.s * 4.4)) // Bremswellen
        // Sprünge: festgefahrene dunkle Rampe, heller trockener Lippen-Streifen an der Kante, dunkle Landekante
        if (f?.type === 'double') { const u = p.s % T.L - f.s, v = u - f.up - f.gap; if (u < f.up - 1.2) k *= 0.84 + 0.08 * (u / f.up); else if (u < f.up + 0.3) k *= 1.4; else if (v < 0) k *= 1.04; else if (v < 1.6) k *= 0.68; else k *= 0.9 }
        // Anlieger außen: dunkle Rinne im Hang, oben eine helle Lippe aus losem, herausgeschleudertem Dreck
        if (p.k && !T.bogen && Math.sign(d) === -Math.sign(p.k)) { const u = Math.abs(d) / hw, kk = clamp(Math.abs(p.k) * 40, 0, 1); k *= 1 - kk * (0.3 * Math.exp(-((u - 0.62) ** 2) / 0.012)) + kk * 0.28 * clamp((u - 0.8) / 0.2, 0, 1) }
        if (Math.abs(d) > hw - 0.8) k *= 1.1
        C.push(k, k * 0.98, k * 0.95)
        // Schneerand: weiß von außen hereingeweht, in der Mitte nur ein Hauch
        if (T.snow) { const ad = Math.abs(d) + 0.7 * Math.sin(p.s * 0.61 + Math.sign(d)) + 0.4 * Math.sin(p.s * 1.7 + d * 2); Mi.push(T.snow[T.cell(x, z)] * Math.max(0.95 * smooth(hw - 2.6, hw - 0.3, ad), 0.16 * Math.max(0, Math.sin(p.s * 0.23 + d))), 0, 0) }
      }
    }
    // Über Bussen (Lücke eines Doubles mit bus) kein Band, sonst läge es auf den Dächern
    // Auch nicht über der Sprung-Hütte und in der Schlucht (dort ist nur Fels)
    const overBus = s => T.feats.some(f => f.bus && s > f.s + f.up + 1 && s < f.s + f.up + 4 + f.bus * 4 + 1 || f.huette && Math.abs(s - f.s - f.up - f.gap / 2) < HUETTE.halb + 1.5 || f.grund != null && s > f.s + f.up + 1.2 && s < f.s + f.up + f.gap - 1.2)
    for (let r = 0; r + 1 < rows.length; r++) {
      if (overBus(rows[r].s) || overBus(rows[r + 1].s)) continue
      for (let j = 0; j < n; j++) { const a = r * cols + j, b = a + cols; I.push(a, b, a + 1, a + 1, b, b + 1) }
    }
    const geo = new THREE.BufferGeometry()
    geo.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); geo.setAttribute('normal', new THREE.Float32BufferAttribute(Nn, 3)); geo.setAttribute('uv', new THREE.Float32BufferAttribute(UV, 2)); geo.setAttribute('color', new THREE.Float32BufferAttribute(C, 3)); geo.setIndex(I)
    if (T.snow) geo.setAttribute('mischung', new THREE.Float32BufferAttribute(Mi, 3))
    const m = new THREE.Mesh(geo, new THREE.MeshBasicMaterial()); m.userData.role = 'rock'; m.userData.castShadow = false; m.name = 'fahrbahn'
    root.add(m); return m
  }
  function applyTrack() {
    if (!ribbon) ribbon = buildRibbon()
    ribbon.visible = true
    const tex = trackTex && texFor(trackTex.set, style)
    const dirtCol = new THREE.Color((COLORS[style] || COLORS[styleBase(style)] || COLORS.toon).dirt)
    const road = spec.artStyles?.[style]?.road
    ribbon.userData.matOpts = tex ? { color: road ?? 0xffffff, texSet: trackTex.set, texRepeat: 1 / tileOf(trackTex.spec), nearDetail: true, polygonOffset: true, vertexColors: true }
      : { color: road ?? dirtCol.getHex(), map: rutTex, polygonOffset: true, vertexColors: true }
    if (tex) { const nodes = NATUR.fahrbahnNodes(trackTex.set.map, 1 / tileOf(trackTex.spec), trackTex.set.normalMap || null, spec.track?.nass ?? 0.5); ribbon.userData.matOpts.nodes = (...a) => { if (quality !== 'low') nodes(...a) } }
    if (tex && HELL !== 1) ribbon.userData.matOpts.texSet ={ ...trackTex.set, tint: new THREE.Color(road ?? 0xffffff).multiplyScalar(HELL) }
    if (T.snow) ribbon.userData.matOpts.mix = { snow: schneeTex?.map || null, rock: null, dirt: null, rs: 1 / 3.2, rr: 1, rd: 1 }
  }
  // Deko-Modelle um die Strecke (ohne Kollision): world.scenery: [{ url, size, along, side, rotateY } | { url, size, pos: [x, y, z] }]
  const scenery = []
  async function loadScenery(list) {
    for (const it of (Array.isArray(list) ? list : []).slice(0, 40)) {
      const ms = modelSpec(it, { size: 10 }); if (!ms) continue
      try {
        const obj = await loadModel(ms.url, { spec, ...ms })
        let x, z, yaw = 0
        if (Array.isArray(it.pos)) { x = Number(it.pos[0]) || 0; z = Number(it.pos[2]) || 0 }
        else { const p = side(Number(it.along) || 0, Number(it.side) || 0); x = p.x; z = p.z; yaw = p.yaw }
        const y = Array.isArray(it.pos) && Number.isFinite(it.pos[1]) ? it.pos[1] : T.height(x, z)
        obj.position.set(x, y, z); obj.rotation.y = yaw; obj.name = 'deko:' + ms.url; root.add(obj); scenery.push(obj)
      } catch (e) { reportModelError(e, hud, 'Deko-Modell fehlt') }
    }
  }

  // ---------- Deko ----------
  const M = new THREE.Matrix4(), V = new THREE.Vector3(), Q = new THREE.Quaternion(), S = new THREE.Vector3(), UP = new THREE.Vector3(0, 1, 0)
  // Beim Fahren nur zeichnen, was bis zur Sichtgrenze steht (Ansicht → Sichtgrenze); Gras und Steinchen nur nah, dafür dicht
  const culls = [], cutAt = new THREE.Vector3(1e9, 0, 0); let cutKey = ''
  const drawEnd = () => scene.userData.drawEnd || Infinity
  function cullWorld() {
    const c = camera.position, end = drawEnd(), key = [end, PREFS.lod, PREFS.grass, quality].join()
    if (key === cutKey && (c.x - cutAt.x) ** 2 + (c.z - cutAt.z) ** 2 < 25) return
    if (key !== cutKey) for (const q of culls) q.near.reset()
    cutKey = key; cutAt.copy(c)
    const small = grasWeit(), dense = (PREFS.grass ?? 1) * ({ low: 0.45, medium: 0.65 }[quality] ?? 1)
    for (const q of culls) q.near.update(c.x, c.z, q.base ? small : end + 12, q.base ? Math.round(q.base * dense) : q.n)
  }
  const grasWeit = () => Math.min(drawEnd(), (quality === 'low' ? 42 : 85) * (PREFS.lod ?? 1)) // so weit stehen Gras, Blumen und Steinchen
  function gefuellt(geo, list) {
    const m = new THREE.InstancedMesh(geo, new THREE.MeshBasicMaterial(), list.length), tint = new THREE.Color(), dreh = new THREE.Quaternion(); m.frustumCulled = building // t.hang = Normale des Hangs (Gras)
    list.forEach((t, i) => {
      m.setMatrixAt(i, M.compose(V.set(t.x, t.y, t.z), t.hang ? Q.setFromUnitVectors(UP, t.hang).multiply(dreh.setFromAxisAngle(UP, t.r || 0)) : Q.setFromAxisAngle(UP, t.r || 0), S.setScalar(t.s || 1)))
      const ton = t.r ? ((t.r * 7.3) % 1 - 0.5) * 0.18 : 0 // jede Pflanze etwas gelber oder kühler: kein Einheitsgrün
      if (t.c) m.setColorAt(i, tint.setRGB(t.c * (1 + ton), t.c, t.c * 0.92 * (1 - ton)))
    })
    root.add(m); return m
  }
  function instanced(geo, color, role, list, base = 0) { // base = Anzahl bei 100 % „Gras & Steinchen“ (Rest der Liste ist Reserve)
    const m = gefuellt(geo, list)
    m.userData.role = role; if (color != null) m.userData.matOpts = { color }
    if (!building && list.length) culls.push({ near: nearInstances(m, list), n: list.length, base })
    return m
  }
  // Pflanzen und Felsen in zwei Fassungen: nah echte Äste (reihum mehrere Formen), dahinter ein einfaches Bild. formen = [() => Netz, …], stoff(mesh) setzt Rolle + matOpts.
  // Eigene Modelle (world.natur) tauschen nur die nahe Fassung.
  const NAH = { low: 32, medium: 46, high: 64, ultra: 90, kino: 125 }, bestaende = {}
  function bestand(art, formen, fern, list, stoff) {
    if (!list.length) return
    const far = gefuellt(fern, list); stoff(far); far.userData.castShadow = false
    if (building) return
    const V = Math.min(formen.length, list.length), weit = nearInstances(far, list)
    const satz = bestaende[art] = { list, weite: 1, teile: formen.slice(0, V).map((form, v) => { const l = list.filter((_, i) => i % V === v), m = gefuellt(form(), l); stoff(m); return { m: [m], near: [nearInstances(m, l)] } }) }
    culls.push({ n: list.length, base: 0, near: {
      reset() { weit.reset(); for (const t of satz.teile) for (const q of t.near) q.reset() },
      update(x, z, r) {
        const nah = Math.min(r, (NAH[quality] || 64) * satz.weite * clamp(PREFS.lod ?? 1, 0.4, 1.5)), v = satz.teile.length
        for (const t of satz.teile) for (const q of t.near) q.update(x, z, nah)
        weit.update(x, z, r, list.length, i => satz.teile[i % v].near[0].of[Math.floor(i / v)] >= 0)
      },
    } })
  }
  function eigeneForm(art, teile) {
    const satz = bestaende[art]; if (!satz || !teile) return false
    for (const t of satz.teile) for (const m of t.m) { root.remove(m); m.geometry.dispose(); m.material?.dispose?.() }
    const dreiecke = teile.reduce((n, q) => n + q.geo.attributes.position.count / 3, 0)
    satz.weite = clamp(Math.sqrt(4000 / dreiecke), 0.3, 1) // schwere Modelle nur dicht an der Kamera
    satz.teile = [{ m: [], near: [] }]
    for (const q of teile) { const m = gefuellt(q.geo, satz.list); m.material = q.mat; m.castShadow = m.receiveShadow = true; satz.teile[0].m.push(m); satz.teile[0].near.push(nearInstances(m, satz.list)) }
    cutKey = ''; return true
  }
  // Fels mit Foto, Farbe passend zum Ort
  const felsBelag = NATUR.felsNodes(W.ort || 'alpen')
  const felsStoff = m => { m.userData.matOpts = { ...m.userData.matOpts, nodes: felsBelag }; return applyMat(m, 'fels', { size: 1, tile: 2.4, role: 'rock', tint: new THREE.Color(...FELS_TON) }) }
  const pflanze = (art, o) => m => { m.userData.role = 'tree'; m.userData.matOpts = NATUR.pflanzenMaterial(art, o) }
  const rndMain = rnd, rndMore = seeded(77) // eigene Zufallsfolge für die Gras-Reserve: alles andere bleibt, wo es war
  // Zufallspunkte, deren Abstand zur Streckenmitte zwischen a und b liegt
  const scatter = (n, a, b, make, rnd = rndMain) => {
    const out = []
    for (let k = 0; k < n * 12 && out.length < n; k++) {
      const p = T.pts[Math.floor(rnd() * T.N)], d = (rnd() < 0.5 ? -1 : 1) * (a + rnd() * (b - a)), x = p.x + Math.cos(p.yaw) * d, z = p.z - Math.sin(p.yaw) * d, l = T.lat[T.cell(x, z)]
      if (l >= a - 0.5 && !(spec.track.id && z<90 && Math.abs(x)<30)) out.push({ x, z, y: T.height(x, z), r: rnd() * 6.3, c: 0.75 + rnd() * 0.45, ...make() })
    }
    return out
  }
  const side = (s, d) => { const p = T.at(s), x = p.x + Math.cos(p.yaw) * d, z = p.z - Math.sin(p.yaw) * d; return { x, z, y: T.height(x, z), yaw: p.yaw } }
  // Streckenrand: Stäbe + Band, Strohballen, Banner, Startgatter, Zielbogen, Tribünen mit Publikum, Zaun, Fahrerlager
  const decorRoot = spec.mxMode === 2 ? new THREE.Group() : root
  if (decorRoot !== root) { root.add(decorRoot); decorRoot.visible = false }
  const deko = buildDeko({ T, root: decorRoot, rnd, side, spec, startS, gateS })
  // Alpen: Bergpanorama (world.berge), Almhütten + Seilbahn (world.alpin), Teile der Sprünge huette/schlucht
  const berge = W.berge && !building ? baueBerge(root, { luft: W.light?.dunst, fein: quality !== 'low' && quality !== 'medium', ...(W.berge === true ? {} : W.berge) }) : null
  const alpin = !building && (W.alpin || T.feats.some(f => f.huette || f.schlucht)) ? baueAlpin({ T, root, side, rnd: seeded(521), zones: deko.zones, deko: !!W.alpin }) : null
  if (alpin) deko.zones.push(...alpin.zones)
  const imSchnee = t => (T.snow?.[T.cell(t.x, t.z)] ?? 0) > 0.42, imLoch = (x, z) => (T.schlucht?.[T.cell(x, z)] ?? 0) > 0.01
  const wiese = list => T.snow ? list.filter(t => !imSchnee(t) && !imLoch(t.x, t.z)) : list // Gras nur, wo Wiese ist
  const blocked = (x, z) => imLoch(x, z) || building && (Math.abs(x)<40 && z<155 || spec.track.id && T.lat[T.cell(x,z)]>22) || deko.zones.some(q => Math.hypot(q.x - x, q.z - z) < q.r)
  if(spec.track.id){
    // Forest beyond the construction pad. Keep the centre available for new lines.
    const forest=[]
    for(let i=0;i<1450;i++){
      const x=T.x0+4+rnd()*(T.nx-8),z=T.z0+4+rnd()*(T.nz-8)
      if(Math.min(x-T.x0,z-T.z0,T.x0+T.nx-x,T.z0+T.nz-z)>18)continue
      forest.push({x,z,y:T.height(x,z)-.3,s:.9+rnd()*1.5,c:.7+rnd()*.45})
    }
    bestand('fichte',[],NATUR.fernbaum('fichte'),forest,pflanze('fichte'))
  }
  const belt = []
  // Stagger the skyline along the perimeter, leaving the riding area clear.
  if (!building) {
    const random = seeded(310), licht = berge ? { alpen: .5, lehm: .8 }[W.berge.art || 'alpen'] ?? 0 : 0 // lichter Waldrand, damit man die Berge sieht
    for (const axis of [0,1]) for (const sign of [-1,1]) {
      const length = axis ? T.nx : T.nz
      for (let d=2; d<length-2; d+=3.8) {
        const inset = 4+random()*16
        const x = T.x0+(axis ? d : sign>0 ? inset : T.nx-inset)
        const z = T.z0+(axis ? sign>0 ? inset : T.nz-inset : d)
        if(T.lat[T.cell(x,z)]<T.W+12)continue
        const t={x,z,y:T.height(x,z)-.25,s:1.04+random()*1.35,c:.72+random()*.38,r:random()*6.28}
        if(random()<licht||imLoch(x,z))continue
        if(licht)t.s*=.8
        belt.push(t)
      }
    }
  }
  // world.baeume / world.gras = Menge (1 = normal), world.baumAb = Abstand der Bäume zur Streckenmitte (m)
  const trees = [], nBaum = Math.round(480 * (W.baeume ?? 1)), baumAb = W.baumAb ?? 17, WALD = W.ort === 'wald'
  for (let k = 0; k < 12.5 * Math.max(480, nBaum) && trees.length < nBaum; k++) {
    const x = T.x0 + 6 + rnd() * (T.nx - 12), z = T.z0 + 6 + rnd() * (T.nz - 12)
    if (T.lat[T.cell(x, z)] > baumAb && !blocked(x, z)) trees.push({ x, z, y: T.height(x, z) - 0.1, s: 0.9 + rnd() * 1.2, r: rnd() * 6.3, c: 0.75 + rnd() * 0.5 })
  }
  // Fichten, Laubbäume, Birken, Büsche (moto/natur.js). Alpen: im Schnee nur verschneite Fichten, unten viel mehr Fichten als Laub
  const weiss = T.snow ? trees.filter(imSchnee) : [], gruen = T.snow ? trees.filter(t => !imSchnee(t)) : trees, L3 = T.snow || WALD ? 6 : 3
  if (WALD) for (const t of gruen) t.s *= 1.3 // hohe Fichten
  const firs = gruen.filter((_, i) => i % L3 && i % 7), leafy = gruen.filter((_, i) => !(i % L3)), birch = gruen.filter((_, i) => i % L3 && !(i % 7))
  bestand('schnee', [4, 5].map(s => () => NATUR.fichte(s, true)), NATUR.fernbaum('schnee'), [...weiss, ...belt.filter(imSchnee)].map(t => ({ ...t, c: 0.95 + (t.c - 1) * 0.2 })), pflanze('fichte'))
  bestand(building ? 'fichte2' : 'fichte', [1, 2, 3].map(s => () => NATUR.fichte(s)), NATUR.fernbaum('fichte'), [...firs, ...belt.filter(t => !imSchnee(t))], pflanze('fichte'))
  bestand('laub', [1, 2, 3].map(s => () => NATUR.laubbaum(s)), NATUR.fernbaum('laub'), leafy, pflanze('laub'))
  bestand('birke', [1, 2].map(s => () => NATUR.birke(s)), NATUR.fernbaum('birke'), birch, pflanze('birke'))
  { const bushes = []; for (let k = 0; k < 4000 && bushes.length < Math.round(360 * Math.min(1.5, W.baeume ?? 1)); k++) { const x = T.x0 + 6 + rnd() * (T.nx - 12), z = T.z0 + 6 + rnd() * (T.nz - 12), l = T.lat[T.cell(x, z)]; if (l > T.W + 12 && !blocked(x, z) && !(T.snow && imSchnee({ x, z }))) bushes.push({ x, z, y: T.height(x, z) - 0.15, s: 0.6 + rnd() * 0.9, r: rnd() * 6.3, c: 0.7 + rnd() * 0.5 }) }
    if (bushes.length) { const m = instanced(NATUR.busch(1), null, 'tree', bushes); pflanze('busch')(m) } }
  // Gras, Blumen, Steine, Erdklumpen: Kleinkram macht Tempo spürbar
  const detail = [] // auf Niedrig aus (das Gras bleibt, nur dünner)
  {
    // Dicht am Streckenrand, nach außen lichter, in Flecken statt gleichmäßig; nur wo Wiese ist (nicht auf Erde, Schnee, in der Schlucht).
    // Erst die Grundmenge (100 %), dahinter die Reserve für den Regler „Gras & Steinchen“
    const r = seeded(839), halme = (n, breit, flecken, seed, s0, s1) => {
      const out = []
      for (let k = 0; k < n * 8 && out.length < n; k++) {
        const p = T.pts[Math.floor(r() * T.N)], d = (r() < 0.5 ? -1 : 1) * (T.W + 0.8 + breit * r() ** 1.6), x = p.x + Math.cos(p.yaw) * d, z = p.z - Math.sin(p.yaw) * d, c = T.cell(x, z)
        if (T.lat[c] < T.W + 0.7 || T.dirt[c] > 0.35 + 0.3 * r() || r() < flecken * smooth(0.25, -0.3, fleckig.noise(x * 0.11 + seed, 2.2, z * 0.11)) || spec.track.id && z < 90 && Math.abs(x) < 30) continue
        // hang: Gras bekommt dasselbe Licht wie der Boden darunter, sonst leuchten Büschel an schattigen Hängen
        out.push({ x, z, y: T.height(x, z), r: r() * 6.3, s: s0 + r() * s1, c: 0.72 + r() * 0.34, hang: new THREE.Vector3(T.height(x - 1, z) - T.height(x + 1, z), 2, T.height(x, z - 1) - T.height(x, z + 1)).normalize() })
      }
      return wiese(out)
    }
    const menge = W.gras ?? 1, farbe = W.grasFarbe ?? 0xffffff, sinkt = building ? null : grasWeit
    const saat = (art, n, ...o) => {
      const list = halme(Math.round(n * (building ? 0.6 : 2.5) * menge), ...o); if (!list.length) return
      const m = instanced(NATUR.grasbueschel(art), null, 'tree', list, Math.round(list.length / 2.5)); pflanze('gras', { color: farbe, sinkt })(m); m.userData.castShadow = false
      return m
    }
    if (W.ort === 'grube') saat('duerr', 12000, 16, 0.95, 3, 0.6, 0.9)
    else { saat('gras', building ? 11000 : 18000, 15, 0.6, 3, 0.75, 0.85); if (!building) { saat('duerr', 1500, 15, 1, 40, 0.7, 0.7); if (!WALD) saat('blumen', 1500, 11, 1, 80, 0.7, 0.6) } }
    // Kurzer, dichter Bewuchs direkt an der Fahrbahn: weicher Übergang von Erde zu Wiese (auf Niedrig aus)
    if (!building) { const saum = W.ort === 'grube' ? saat('duerr', 7000, 5, 0.7, 7, 0.28, 0.3) : saat('gras', 13000, 4.5, 0.3, 5, 0.34, 0.34); if (saum) detail.push(saum) }
    const more = (n, a, b, s0, s1) => { const size = r => () => ({ s: s0 + r() * s1 }), first = scatter(n, a, b, size(rnd)); return [first.length, building ? first : [...first, ...scatter(n * 2, a, b, size(rndMore), rndMore)]] }
    const klumpen = W.ort === 'grube' ? 0x8a4a2e : 0x5d4330
    for (const [nP, list] of [more(2600, 2.4, T.W + 2, 0.3, 1), more(2200, T.W - 0.9, T.W + 1.2, 0.5, 1.5)]) detail.push(instanced(NATUR.felsForm(21, 1).scale(0.088, 0.076, 0.09), klumpen, 'rock', list, nP)) // lose Klumpen, am Rand am dichtesten
    for (const m of detail) m.userData.castShadow = false
    const steine = scatter(200, T.W + 5, T.W + 16, () => ({ s: 0.3 + rnd() ** 2 * 1.1 })).map(t => ({ ...t, y: t.y - 0.1 * t.s }))
    if (steine.length) bestand('fels', [1, 2, 3].map(s => () => NATUR.felsForm(s, 6)), NATUR.felsForm(1, 1), steine, felsStoff)
  }
  // Fahnen, Rauchfackeln und die Ausstattung des Ortes (world.ort: 'grube' | 'wald') – eigene Zufallsfolge
  const orte = building ? null : baueOrte({ T, root, side, instanced, bestand, felsStoff, scatter, crowd: deko.crowd, blocked, ort: W.ort, rnd: seeded(4242), startS })
  const showDetail = () => { for (const m of detail) m.visible = quality !== 'low'; deko.setQuality(quality); orte?.setQuality(quality); lawine?.setQuality(quality) }
  // Heißluftballons am Himmel, weit neben der Strecke
  const balloons = []
  for (let i = 0; i < 2; i++) {
    const p = T.at(T.L * (i + 0.5) / 2), b = new THREE.Group(), col = [0xb8493f, 0xd9a43a][i], weg = i % 2 ? 150 : -150
    b.add(mesh(new THREE.SphereGeometry(6, 20, 14), col, [0, 9, 0], null, 'crate'), mesh(new THREE.CylinderGeometry(5.1, 1.2, 5, 20, 1, true), 0xffffff, [0, 3.6, 0], null, 'crate'), box(1.6, 1.2, 1.6, 0x8a5a2b, [0, -1.6, 0], null, 'crate'))
    for (const x of [-0.7, 0.7]) for (const z of [-0.7, 0.7]) b.add(box(0.05, 2.4, 0.05, 0x333333, [x, 0.1, z]))
    b.position.set(p.x + Math.cos(p.yaw) * weg, 78 + rnd() * 25, p.z - Math.sin(p.yaw) * weg); root.add(b); balloons.push({ b, y: b.position.y })
  }

  const rings = [], cows = [], marks = { tyre: [], flag: [] }
  const decal = (s, l, tex) => { const p = side(s, 0), geo = new THREE.PlaneGeometry(T.W * 2, l).rotateX(-Math.PI / 2), m = new THREE.Mesh(geo, new THREE.MeshBasicMaterial({ map: tex })); m.position.set(p.x, p.y + 0.08, p.z); m.rotation.y = p.yaw + Math.PI; root.add(m) }
  const checker = textTex(256, 64, (c, w, h) => { for (let i = 0; i < 16; i++) for (let j = 0; j < 4; j++) { c.fillStyle = (i + j) % 2 ? '#111' : '#fff'; c.fillRect(i * 16, j * 16, 16, 16) } })
  const arrows = textTex(256, 128, (c, w, h) => { c.fillStyle = '#ff7b00'; c.fillRect(0, 0, w, h); c.fillStyle = '#ffe45e'; for (let i = 0; i < 4; i++) { c.beginPath(); c.moveTo(i * 64 + 8, 110); c.lineTo(i * 64 + 32, 18); c.lineTo(i * 64 + 56, 110); c.fill() } })
  // Tafel im Licht der Szene (bedruckte Plane), kein Leuchtschild
  const tafel = (w, h, tex) => { const m = new THREE.Mesh(new THREE.PlaneGeometry(w, h), new THREE.MeshBasicMaterial({ map: tex })); m.userData.role = 'crate'; m.userData.matOpts = { color: 0xffffff, map: tex, metalness: 0 }; m.rotation.y = Math.PI; return m }
  // Name des Sprungs: Stoffbanner an einem schlanken Gerüst über der Strecke
  const sign = (s, text) => {
    const p = side(s, 0), grp = new THREE.Group(), breit = T.W * 2 + 2; grp.position.set(p.x, p.y, p.z); grp.rotation.y = p.yaw
    const teile = [], rohr = (w, h, x, y, z = 0, rz = 0) => teile.push(new THREE.BoxGeometry(w, h, w > h ? h : w).rotateZ(rz).translate(x, y, z))
    for (const x of [-T.W - 1, T.W + 1]) { for (const k of [-0.16, 0.16]) rohr(0.07, 8.4, x + k, 2.9); for (let i = 0; i < 12; i++) rohr(0.42, 0.045, x, 0.62 * i - 0.6, 0, i % 2 ? 0.8 : -0.8) }
    for (const y of [6.55, 6.95]) rohr(breit + 0.4, 0.07, 0, y)
    for (let x = -T.W - 0.7, i = 0; x < T.W + 0.8; x += 0.7, i++) rohr(0.72, 0.04, x, 6.75, 0, i % 2 ? 0.6 : -0.6)
    grp.add(mesh(mergeGeometries(teile), 0x9aa0a6, null, null, 'crate'))
    const tex = textTex(1024, 96, (c, w, h) => { c.fillStyle = '#20282e'; c.fillRect(0, 0, w, h); c.fillStyle = '#d9a93a'; c.fillRect(0, 0, w, 6); c.fillRect(0, h - 6, w, 6); c.fillStyle = '#ece6d8'; c.font = 'italic 900 62px sans-serif'; c.textAlign = 'center'; c.textBaseline = 'middle'; c.fillText(text, w / 2, h / 2 + 4, w - 40) }); tex.anisotropy = 8
    const b = tafel(breit * 0.72, 1.05, tex); b.position.set(0, 5.98, -0.05); grp.add(b); root.add(grp)
  }
  for (const f of T.feats) {
    if (f.type === 'start') decal(f.s, 2.5, checker) // Zielbogen + Startgatter baut moto/deko.js
    if (f.type === 'turbo') decal(f.s + 2, 4, arrows)
    if (f.name && !spec.track.id) sign(f.s - 2, f.name)
    if (f.v0) { // Tempo-Tafel am Rand: rot = Vollgas-Sprung, orange = vorher bremsen
      const p = side(f.s - 12, -(T.W + 2.2)), grp = new THREE.Group(); grp.position.set(p.x, p.y, p.z); grp.rotation.y = p.yaw
      const tex = textTex(256, 160, (c, w, h) => { c.fillStyle = f.gas ? '#a8322c' : f.slow ? '#a3661a' : '#2b4a86'; c.fillRect(0, 0, w, h); c.strokeStyle = '#ece6d8'; c.lineWidth = 6; c.strokeRect(7, 7, w - 14, h - 14); c.fillStyle = '#f4efe4'; c.textAlign = 'center'; c.font = '900 92px sans-serif'; c.fillText(f.max ? `${Math.round(f.min * 3.6)}–${Math.round(f.max * 3.6)}` : Math.round((f.min || f.v0) * 3.6) + '+', w / 2, 92, w - 20); c.font = '700 36px sans-serif'; c.fillText('km/h', w / 2, 140) })
      const b = tafel(1.75, 1.1, tex); b.position.y = 1.95
      grp.add(b, box(1.8, 1.15, 0.05, 0x6b4c30, [0, 1.95, 0.05], null, 'crate'), box(0.1, 2.6, 0.1, 0x6b4c30, [0, 0.9, 0.12], null, 'crate')); root.add(grp)
    }
    if (f.type !== 'double') continue
    // Markierungen: halb eingegrabene, bemalte Reifen + Fähnchen. Rot = Absprungkante, gelb = ab hier Landehang
    for (const [s, col] of [[f.s + f.up - 0.8, 0xe63946], [f.s + f.up + f.gap + 0.6, 0xffd60a]]) for (const d of [-1, 1]) {
      for (const ds of [-0.5, 0.5]) { const p = side(s + ds, d * (T.W + 0.25)); marks.tyre.push({ x: p.x, y: p.y - 0.08, z: p.z, r: p.yaw, c: ds < 0 ? col : 0xf2f2f2 }) }
      const p = side(s, d * (T.W + 0.95)); marks.flag.push({ x: p.x, y: p.y, z: p.z, r: p.yaw + (d > 0 ? Math.PI : 0), c: col })
    }
    for (let i = 0; i < (f.bus || 0); i++) {
      const p = side(f.s + f.up + 4 + i * 4, 0), bus = new THREE.Group(); bus.position.set(p.x, T.base[T.near[T.cell(p.x, p.z)]], p.z); bus.rotation.y = p.yaw
      bus.add(box(11.4, 2.5, 2.7, i % 2 ? 0x2a9df4 : 0xffc21a, [0, 1.6, 0]))
      for (const z of [-1.37, 1.37]) { bus.add(box(10, 0.75, 0.04, 0x223344, [0, 2.1, z])); for (const x of [-3.8, 3.8]) bus.add(mesh(new THREE.CylinderGeometry(0.5, 0.5, 0.1, 14), 0x22223b, [x, 0.5, z], [Math.PI / 2, 0, 0])) }
      root.add(bus)
    }
    for (let i = 0; i < (f.cows || 0); i++) { const p = side(f.s + f.up + 4 + i * 4, (i % 2 ? 1 : -1) * (1.5 + rnd() * 2.5)), c = buildCow(); c.position.set(p.x, p.y, p.z); c.rotation.y = rnd() * 6; root.add(c); cows.push(c) }
    if (f.ring) {
      // Ring dort, wo man bei gutem Tempo den höchsten Punkt erreicht
      const a = f.theta, v = f.vLip * 0.97, t = v * Math.sin(a) / B.gravity, p = side(f.s + f.up + v * Math.cos(a) * t, 0), lip = side(f.s + f.up - 1, 0)
      const m = new THREE.Mesh(new THREE.TorusGeometry(3, 0.2, 8, 32), new THREE.MeshBasicMaterial({ color: 0xffd60a })); m.position.set(p.x, lip.y + 1.2 + v * Math.sin(a) * t / 2, p.z); m.rotation.y = p.yaw; root.add(m); rings.push(m)
    }
  }
  {
    const put = (geo, role, list, color) => {
      if (!list.length) return
      const m = new THREE.InstancedMesh(geo, new THREE.MeshBasicMaterial(), list.length), c = new THREE.Color()
      m.userData.role = role; m.userData.matOpts = { color: 0xffffff, ...(color != null ? { color } : {}) }; m.userData.castShadow = false; m.frustumCulled = false
      list.forEach((t, i) => { m.setMatrixAt(i, M.compose(V.set(t.x, t.y, t.z), Q.setFromAxisAngle(UP, t.r), S.setScalar(1))); if (color == null) m.setColorAt(i, c.set(t.c)) })
      root.add(m)
    }
    put(new THREE.TorusGeometry(0.3, 0.1, 8, 14, Math.PI).rotateY(Math.PI / 2), 'crate', marks.tyre)
    put(new THREE.CylinderGeometry(0.025, 0.03, 1.7, 6).translate(0, 0.85, 0), 'metal', marks.flag, 0x30343c)
    put(new THREE.BoxGeometry(0.02, 0.38, 0.55).translate(0, 1.48, 0.29), 'crate', marks.flag)
  }
  let cheer = 0

  // Weiche Staubwolken (feste Anzahl, wird wiederverwendet)
  const soft = NATUR.wolkenBild()
  const puffs = Array.from({ length: 40 }, () => { const m = new THREE.Sprite(new THREE.SpriteMaterial({ map: soft, transparent: true, depthWrite: false, opacity: 0 })); m.visible = false; root.add(m); return { m, t: 1, life: 1, vx: 0, vy: 0, vz: 0, s: 1 } })
  let puffI = 0
  function puff(x, y, z, s, vx, vz) {
    const p = puffs[puffI++ % puffs.length], r = () => Math.random() - 0.5
    p.m.material.color.set(dirtCol()).lerp(WHITE, 0.26); p.m.material.rotation = Math.random() * 6.28; p.m.position.set(x + r() * 0.5, y + 0.2, z + r() * 0.5); p.m.visible = true
    p.t = 0; p.life = 0.8 + Math.random() * 0.7; p.s = s * (0.7 + Math.random() * 0.6); p.vx = vx + r() * 2; p.vy = 0.6 + Math.random(); p.vz = vz + r() * 2
  }
  function stepPuffs(dt) {
    for (const p of puffs) {
      if (!p.m.visible) continue
      p.t += dt; const q = p.t / p.life
      if (q >= 1) { p.m.visible = false; continue }
      p.m.position.x += p.vx * dt; p.m.position.y += p.vy * dt; p.m.position.z += p.vz * dt
      p.m.scale.setScalar(p.s * (0.5 + q * 2)); p.m.material.opacity = 0.42 * (1 - q) * Math.min(1, q * 8)
    }
  }

  // ---------- Motorrad ----------
  const WERK = !!B.werk && !B.model // selbst gebautes Werksbike mit Tacho am Lenker; ein eigenes Modell geht vor
  const model = buildBike(WERK ? { werk: true, team: WERKSTEAM } : {}); root.add(model.bike)
  const b = { x: 0, y: 0, z: 0, vx: 0, vy: 0, vz: 0, yaw: 0, pitch: 0, pv: 0, yv: 0, speed: 0, steer: 0, lean: 0, ground: true, crash: 0, trick: 0, hd: 0, gp: 0, sus: 0, sv: 0, prog: 0 } // hd = Fahrtrichtung, sus = Federweg, prog = Strecke seit Start (m)
  let air = null, rider = null, lapT = 0, lap = 1, comboT = 0, best = null, clock = 0, mooT = 0
  // Bestzeit je Spiel (spec.slug); Dreckflug übernimmt die alte Bestzeit einmal
  // track.version: neue Strecke = neue Bestzeit
  const BEST_KEY = 'spielwerk-best:' + (spec.slug || spec.title || 'moto') + (spec.track.version ? ':' + spec.track.version : '')
  try { best = +localStorage.getItem(BEST_KEY) || (spec.slug === 'dreckflug-mx' && !spec.track.version ? +localStorage.getItem('dreckflug-best-8') : 0) || null } catch { }
  const H = T.height
  const slope = (x, z, yaw, d0, d1) => Math.atan((H(x + Math.sin(yaw) * d1, z + Math.cos(yaw) * d1) - H(x + Math.sin(yaw) * d0, z + Math.cos(yaw) * d0)) / (d1 - d0))
  const frame = trackFrame(T)

  let bigBore=false,manual=false, bestLift=0, wheelieStufe=0, shiftUp=false, shiftDown=false
  const riderKeys=e=>{
    if(e.repeat||e.ctrlKey||e.altKey||e.metaKey||e.target.closest?.('input,textarea,select,[contenteditable]')||workshop?.working||workshop?.test||!document.querySelector('#startOv.hidden'))return
    if(e.code==='KeyH'){manual=!manual;hud.toast(manual?'Manuell · Bild ↑ / ↓':'Automatik',1200)}
    if(e.code==='PageUp'||e.code==='PageDown'){e.preventDefault();shiftUp=e.code==='PageUp';shiftDown=!shiftUp}
  }
  window.addEventListener('keydown',riderKeys)
  let turnS = null // laufende Kurve: { k, len, clean }
  // Saubere Kurve (track.skill): auf der Strecke geblieben und mit Richttempo wieder raus
  function cornerCheck(idx, c, dt) {
    const k = idx >= 0 ? T.pts[idx].k : 0
    if (k) { turnS ||= { len: 0, clean: true }; turnS.k = k; turnS.len += b.speed * dt; if (T.lat[c] > T.W + 0.5) turnS.clean = false }
    else if (turnS) {
      if (idx >= 0 && turnS.clean && turnS.len > 22 && b.speed > T.cornerV(turnS.k) * 0.95) { const pts = 200 * g.combo; g.score += pts; comboT = Math.max(comboT, 6); hud.pop('SAUBERE KURVE +' + pts); flowPlus(0.15) }
      turnS = null
    }
  }
  function place(s, speed, d = 0) {
    turnS = null
    resetRide(b)
    b.gear=1+[10,16,23,30,37].filter(v=>v<speed).length
    const p = frame(s, d); Object.assign(b, { x: p.x, z: p.z, y: H(p.x, p.z), yaw: p.yaw, pv: 0, yv: 0, speed, ground: true, crash: 0, trick: 0, vx: 0, vy: 0, vz: 0, hd: p.yaw, hv: speed, sus: 0, sv: 0, gas: speed ? B.cruise : 0, brk: 0, wh: 0, n: 1, side: 0, lean: 0 })
    b.gp = b.pitch = slope(b.x, b.z, b.yaw, -0.7, 0.7); air = null; rider = null
  }
  let lastS = 0, lapValid = true
  // Versetzen (Aufsetzen nach Sturz, R): Rundenzähler um die echte Strecken-Distanz mitnehmen, damit
  // zurückgesetzte Meter nicht doppelt zählen. Wer dabei nach vorn rückt, fährt keine gültige Bestrunde.
  function teleport(s, speed, d = 0) {
    const ns = ((s % T.L) + T.L) % T.L; let ds = ns - lastS; ds -= Math.round(ds / T.L) * T.L
    b.prog += ds; lastS = ns; if (ds > 5) lapValid = false
    place(s, speed, d)
  }
  function respawn() {
    // Direkt vor dem verpatzten (oder nächsten) Sprung einsetzen, mit genau dem Tempo, das er braucht
    const jumps = T.feats.filter(f => f.v0), cur = jumps.findLast(f => f.s <= lastS), next = jumps.find(f => f.s > lastS)
    const t = cur && lastS < cur.end + 2 ? cur : next && next.s - lastS < 30 ? next : null
    // skill: so viel langsamer einsetzen, dass man mit Vollgas genau das geplante Tempo an der Rampe hat
    if (t && SKILL) { const d = Math.min(t.run, 9) - 1; teleport(t.s - d, Math.sqrt(Math.max(49, t.v0 ** 2 - 2 * d * Math.max(0, accel(B, t.v0, 1, 0, B.topSpeed, 0.3))))) }
    else if (t) teleport(t.s - Math.min(t.run, 22) + 1, t.v0); else teleport(lastS - 4, SKILL ? 12 : spec.track.cornerSpeed)
  }
  // ---------- Flow ----------
  // Perfekte Landungen geben eine Sekunde Schub und füllen die Leiste, Whips, Wheelies und saubere Kurven füllen sie auch.
  // Voller Flow = +8 % Spitze. Er sickert langsam weg; harte Landungen kosten fast die Hälfte, ein Sturz alles.
  let schubT = 0, sogT = 0
  function flowPlus(v) { if (building) return; g.flow = clamp(g.flow + v, 0, 1); g.flowMax = Math.max(g.flowMax, g.flow) }
  // Kurz vor einem Sprung, der sonst zu weit ginge: kein zusätzliches Tempo
  const vorSprung = () => T.feats.some(f => f.max && f.s + f.up > lastS && f.s - lastS < 70 && b.speed > f.max - 1.5)
  function schub() {
    schubT = 1; if (!vorSprung()) b.speed += 1.8
    audio.play('schub'); mx.schub()
  }
  function crash(why) {
    if (b.crash) return
    g.flow = 0; schubT = 0
    b.pitch+=b.lift||0; resetRide(b); b.crash = 2.1; g.combo = 1; comboT = 0; air = null
    if (b.ground) { b.vx = Math.sin(b.yaw) * b.speed; b.vz = Math.cos(b.yaw) * b.speed; b.vy = 2 }
    rider = { x: b.x, y: b.y + 1.3, z: b.z, vx: b.vx * 0.75, vy: Math.abs(b.vy) * 0.4 + 6, vz: b.vz * 0.75, rot: 0, spin: (Math.random() - 0.5) * 8 }
    b.vx *= 0.55; b.vz *= 0.55; b.vy = 4; b.cRoll = 0; b.cSide = Math.random() < 0.5 ? -1 : 1; b.cpv = 5 + Math.random() * 4
    audio.play('crash'); audio.play('boing'); fx.shake(0.7); fx.slowmo(0.35); dust(25); call('crash', why)
  }
  // Im Schnee fliegt Schnee statt Erde
  const schneeHier = () => T.snow ? T.snow[T.cell(b.x, b.z)] : 0
  // Staub und Klumpen in der Farbe der Fahrbahn (Grube rot, Wald dunkelbraun)
  let erdStil = null, erdHex = 0
  const erdFarbe = () => {
    if (erdStil !== style) { erdStil = style; const road = spec.artStyles?.[style]?.road, c = new THREE.Color((COLORS[style] || COLORS[styleBase(style)] || COLORS.toon).dirt); if (road) c.multiply(new THREE.Color(road)).multiplyScalar(1.3); erdHex = c.getHex() }
    return erdHex
  }
  const dirtCol = () => schneeHier() > 0.5 && style !== 'neon' && style !== 'regen' ? 0xd9e3ee : erdFarbe()
  const dust = (n, o = {}) => { for (let i = 0; i < Math.min(8, Math.ceil(n / 2)); i++) puff(b.x - Math.sin(b.yaw) * 0.8, b.y, b.z - Math.cos(b.yaw) * 0.8, n > 5 ? 1.3 : 0.8, b.vx * 0.2, b.vz * 0.2); clods(Math.max(1, Math.round(n / 3)), { size: 0.08, ...o }) }
  const clods = (n, o = {}) => fx.spawn(new THREE.Vector3(b.x - Math.sin(b.yaw) * 0.8, b.y + 0.15, b.z - Math.cos(b.yaw) * 0.8), { n, color: dirtCol(), speed: 3, size: 0.22, life: 0.6, up: 2, glow: false, ...o })
  // Roost: Gas am Hinterrad schleudert Dreck nach hinten oben
  // (Fächer + Staubfahne in roostFx, gleich wie bei den KI-Fahrern; in Kurven/Drift nach außen)
  let roostT = 0
  const roost = k => {
    const lo = quality === 'low', side = clamp(-(b.lat || 0) / 25, -1, 1), dusty = !lo && b.speed > 2 && clock - roostT > 0.07
    if (dusty) roostT = clock
    roostFx(fx, dirtCol(), { x: b.x, y: b.y, z: b.z, yaw: b.hd, v: Math.abs(b.speed), side, k: lo ? k * 0.6 : k * 1.2, dust: dusty })
  }
  // Beim Abheben dreht das Motorrad so weiter, wie die Flugbahn sich krümmt
  const arcRate = () => { const h = Math.hypot(b.vx, b.vz), v2 = h * h + b.vy * b.vy; return v2 > 9 ? -B.gravity * h / v2 : 0 }
  function takeoff() {
    // Flammen an der Kante der Vollgas-Sprünge
    const f = T.feats.find(f => f.gas && Math.abs(lastS - f.s - f.up) < 3)
    if (f) { for (const d of [-1, 1]) { const p = side(f.s + f.up, d * (T.W + 1)); const at = new THREE.Vector3(p.x, p.y + 0.5, p.z)
      // Feuersäule: weiche Flammen-Wolken (steigen, wachsen) + ein paar Funken + dunkler Rauch obendrauf
      fx.spawn(at, { n: quality === 'low' ? 5 : 10, color: 0xff8a1e, speed: 0.8, size: 1.1, life: 0.6, up: 6, glow: false, gravity: 2, soft: true, grow: 2.2 })
      fx.spawn(at, { n: 12, color: 0xffb020, speed: 2.2, size: 0.12, life: 0.7, up: 8 })
      if (quality !== 'low') fx.spawn({ x: at.x, y: at.y + 2.5, z: at.z }, { n: 4, color: 0x3a3532, speed: 0.6, size: 1.2, life: 1.4, up: 3, glow: false, gravity: -0.5, soft: true, grow: 3 }) } audio.play('turbo'); cheer = 2 }
    if(inp.ride?.scrub&&Math.abs(b.steer)>.18){b.vy*=.83;b.pitch-=.095;b.scrub=Math.sign(b.steer)}
    else b.scrub=0
    b.pitch+=b.lift
    b.lift=0;b.liftRate=0;b.balanceMetres=0
    b.ground = false; b.pv = arcRate(); b.yv = 0; air = { t: 0, pitch: 0, yaw: 0, trick: 0, whip: 0, whipT: 0, armP: !(inp.throttle > 0) } }
  // Sekunden bis zum Aufsetzen (höchstens 0,6): Flugkurve gegen den Boden voraus
  function airLeft() {
    for (let t = 0.1; t < 0.6; t += 0.1) if (b.y + b.vy * t - B.gravity * t * t / 2 <= H(b.x + b.vx * t, b.z + b.vz * t)) return t
    return 0.6
  }

  let landK = 0, legsOut = 0
  const f0 = f => f.s + f.up + f.gap // Anfang des Landehangs
  // Unten in der Schlucht (track: schlucht) = Sturz, danach geht es vor dem Sprung weiter
  const imGraben = () => T.schlucht && T.schlucht[T.cell(b.x, b.z)] > 0.25 && T.feats.some(f => f.grund != null && b.y < f.grund + f.schlucht * 0.8 && Math.abs(lastS - f.s - f.up - f.gap / 2) < f.gap / 2 + 8)
  function land(dt) {
    if (imGraben()) return crash('schlucht')
    const gp = slope(b.x, b.z, b.yaw, -0.7, 0.7), hd = Math.atan2(b.vx, b.vz)
    const yd = Math.hypot(b.vx, b.vz) > 2 ? Math.abs(wrap(b.yaw - hd)) : 0, bad = Math.max(Math.abs(wrap(b.pitch - gp)), yd * 0.8)
    const a = air
    if (slope(b.x, b.z, hd, -0.5, 0.5) > 1) return crash('wall')
    if (a.t > 0.35) {
      if (b.trick > 0.5) return crash('hands')
      if (bad > 0.95) return crash('crash')
    }
    // Entscheidend ist der Aufprall senkrecht zum Boden: im Landehang weich, im Flachen hart
    const hv = Math.hypot(b.vx, b.vz), gs = hv > 2 ? slope(b.x, b.z, hd, -0.7, 0.7) : gp
    const sp = hv * Math.cos(gs) + b.vy * Math.sin(gs), impact = Math.max(0, hv * Math.sin(gs) - b.vy * Math.cos(gs))
    if(impact>5&&weather.wet>.15)weather.splash(Math.min(.65,impact*.05)*weather.wet)
    if (impact > 20) return crash('crash')
    b.forkV+=impact*clamp(.24+(gp-b.pitch)*.46,.06,.52)
    b.shockV+=impact*clamp(.24+(b.pitch-gp)*.46,.06,.52)
    b.ground = true; b.y = H(b.x, b.z); b.gp = gs; b.pv *= 0.4; b.yv = 0; b.n = 1.6; b.speed = sp; b.hd = hv > 2 ? hd : b.yaw; b.sv += impact * 0.5; air = null
    b.hv = sp * Math.cos(gs); b.vy = sp * Math.sin(gs)
    if (a.t < 0.35) return
    // Anspruchsvolle Strecke: neben dem Landehang aufsetzen kostet Schwung – der fehlt dann am nächsten Sprung
    const jf = SKILL && a.t > 0.6 ? T.feats.find(f => f.max && lastS > f.s + f.up - 2 && lastS < f.end + 30) : null
    const miss = !jf ? 0 : lastS < f0(jf) - 1 ? -1 : lastS > jf.end - 1 ? 1 : 0
    const q = bad < 0.24 && impact < 7.5 && !miss ? 2 : bad < 0.55 && impact < 13 ? 1 : 0
    b.speed *= [0.86, 0.98, 1][q] * (SKILL ? 1 - landLoss(impact) : 1); dust(6 + impact); fx.shake(q ? 0.15 + impact * 0.012 : 0.5 + impact * 0.02)
    landK = clamp(impact / 9, 0.3, 1.5); if (!q || impact > 9) legsOut = 1
    // Staubring beim Aufsetzen
    const voll = quality !== 'low'
    fx.spawn({ x: b.x, y: b.y + 0.15, z: b.z }, { n: Math.round((voll ? 7 : 4) + impact * (voll ? 1 : 0.6)), color: dirtCol(), speed: 3.4 + impact * 0.28, size: voll ? 0.75 : 0.55, life: voll ? 1.35 : 1.0, up: 0.5, glow: false, gravity: 0, soft: true, grow: voll ? 3.6 : 3 })
    if (voll) clods(Math.round(6 + impact * 1.6), { size: 0.13, speed: 4 + impact * 0.3, up: 2.6, life: 0.9 }) // Brocken spritzen zur Seite
    audio.play(q ? 'land' : 'hard'); if (q === 2) audio.play('perfect')
    if (!q) flowPlus(-0.45)
    else if (q === 2 && a.t > 0.5) { g.perfekt++; flowPlus(0.28); if (!building) schub() }
    if (q && a.whip > 0.45) flowPlus(0.1)
    const flips = Math.floor((Math.abs(a.pitch) + 0.9) / (2 * Math.PI)), spins = Math.floor((Math.abs(a.yaw) + 0.7) / (2 * Math.PI)), names = []
    if (flips) names.push((flips > 1 ? flips + '× ' : '') + (a.pitch > 0 ? 'BACKFLIP' : 'FRONTFLIP'))
    if (spins) names.push(spins * 360 + 'er'); else if (a.whip > 0.45) names.push(a.whipT > 0.9 ? 'FETTER WHIP' : 'WHIP')
    if (a.trick > 0.3) names.push(b.side ? 'NAC-NAC' : 'SUPERMAN')
    let pts = a.t * 100 + flips * 1000 + spins * 800 + (a.whip > 0.45 && !spins ? 300 + 350 * a.whipT : 0) + a.trick * 600 // Whip: je länger quer, desto mehr
    if (a.t > 0.7 || names.length) {
      pts = Math.round(pts * [0.5, 1, 1.5][q] * g.combo / 10) * 10; g.score += pts; hud.pop('+' + pts)
      if (q) { g.combo = Math.min(8, g.combo + 1); comboT = 9 } else g.combo = 1
      const name = names.join(' + ')
      if (name || q === 2) g.toast((name || 'PERFEKT') + (name && q === 2 ? ' · PERFEKT! SCHUB!' : q === 2 && !building ? '! SCHUB!' : '!'), 1400)
      if (flips || spins || a.t > 1.6) { cheer = 2.5; audio.play('cheer') }
      call('jump', { air: a.t, flips, spins, name, quality: q, points: pts })
    }
    if (miss) g.toast(miss > 0 ? 'ZU WEIT – früher vom Gas!' : 'ZU KURZ – mehr Schwung!', 1300)
    else if (!q) call('hard')
    const f = T.feats.find(f => f.bus && lastS > f.s + f.up && lastS < f.s + f.up + f.gap); if (f) call('bus')
    if (T.feats.some(f => f.huette && Math.abs(lastS - f.s - f.up - f.gap / 2) < HUETTE.halb)) call('huette')
  }

  // ---------- Rennen: Gegner, Start, Runden, Platz ----------
  const rivals = createRivals({ T, B, spec, root, startS, gateS, slots: SLOTS, rnd: rrnd, fx, audio, dirt: dirtCol, n: nRiv, lo: () => quality === 'low' })
  const race = { phase: raceOn ? 'start' : 'frei', t: 0, gateT: 0, dropAt: 0, drop: raceOn ? 0 : 1, time: 0, lapMarks: [], laps: [], place: 1, finish: null, results: null, doneT: 0, endShown: false, holeshot: false, count: -1, lost: false, koRunde: 1, geistDiff: null, knapp: 999 }
  // Modi: Geist (Aufnahme im Spielstand) und Lawine (Start auf halber Strecke = oben am Gipfel)
  const geist = MODUS === 'geist' ? createGeist({ root, key: spec.track.version ?? 'strecke', shell: hud.shell }) : null
  const lawine = LAW ? createLawine({ T, root, side, stufe: spec.rules?.difficulty }) : null, LAWSTART = T.L / 2 - 14
  let lawGap = 99, grollT = 0, geistT = null
  const lapLine = n => startS + n * T.L // Ziellinie der n-ten Runde (in prog-Metern)
  // 0 ruhig … 1 Entscheidung: treibt die Musik (Hub liest g.spannung)
  function spannung() {
    if (race.phase === 'start') return 0.35
    if (race.phase === 'ziel') return 0.3
    let v = 0.5 + g.flow * 0.2
    if (LAW) v = Math.max(v, 1 - clamp((lawGap - 8) / 60, 0, 0.5))
    if (nRiv && lap >= LAPS) v += 0.2
    if (KO && letzter()) v = 1
    return clamp(v, 0, 1)
  }
  const aktiveGegner = () => rivals.riders.filter(r => !r.out)
  const letzter = () => race.phase === 'race' && aktiveGegner().every(r => r.s > b.prog)
  const meOther = { s: 0, d: 0, v: 0, me: true }
  function raceInfo() { return { on: raceOn, phase: race.phase, place: race.place, total: nRiv + 1, lap: Math.min(lap, raceOn ? LAPS : lap), laps: raceOn ? LAPS : 0, time: race.finish ?? race.time, modus: MODUS, geist: race.geistDiff, lawine: LAW ? lawGap : null, knapp: LAW ? race.knapp : null } }
  function standings() {
    const list = [{ me: true, s: b.prog, finish: race.finish, name: 'Du', num: 7, color: 0x1747c9, raus: KO && race.lost ? race.koRunde : 0 }, ...rivals.riders.map(r => ({ me: false, s: r.s, finish: r.finish, name: r.name, num: r.num, color: r.team.main, crash: r.crashT > 0, raus: r.out, r }))]
    // K.O.: Ausgeschiedene hinten, wer länger durchhielt weiter vorn
    list.sort((p, q) => p.raus || q.raus ? (p.raus || 99) === (q.raus || 99) ? 0 : (q.raus || 99) - (p.raus || 99) :(p.finish != null) !== (q.finish != null) ? (p.finish != null ? -1 : 1) : p.finish != null ? p.finish - q.finish : q.s - p.s)
    return list
  }
  function startRace() {
    lap = 1; lapT = 0; lapValid = true; race.phase = 'start'; race.t = 0; race.drop = 0; race.time = 0; race.finish = null; race.results = null; race.doneT = 0; race.endShown = false; race.holeshot = false; race.count = -1
    race.replayed = false; race.confetti = 6; race.dropAt = 3.7 + rrnd() * 0.8 // Gatter fällt nach „1“ mit kleiner Zufallspause – wie echt
    Object.assign(race, { lost: false, koRunde: 1, geistDiff: null, knapp: 999 }); g.flow = g.flowMax = g.perfekt = 0; schubT = 0
    const von = LAW ? LAWSTART : gateS - 1.0
    place(von, 0, SOLO ? 0 : SLOTS[0]); b.prog = von; lastS = b.prog
    rivals.reset(); deko.setGate(LAW ? 1 : 0); recorder.clear(); race.lapMarks = [0]
    if (LAW) { race.drop = 1; race.dropAt = 3.7; lapValid = false; lawine.start(von); lawGap = von - lawine.s } // halbe Runde: keine Bestzeit
    geist?.start()
  }
  function goRace(skip = false) {
    race.phase = 'race'; race.drop = skip ? 1 : race.drop; race.time = 0; lapT = 0; race.lapMarks = [clock]
    if (!skip) { mx.big('LOS!', true); mx.lights(0, true); setTimeout(() => mx.lights(0, false), 900); audio.play('go'); cheer = 1.5 }
    else { deko.setGate(1); mx.lights(0, false) }
    if (geist) g.toast(geist.da ? `Schlag deinen Geist: ${fmt(geist.zeit)}` : 'Erste Fahrt: du setzt deinen Geist', 2200)
    // Reaktion: wer beim Fallen schon Gas gibt, kommt mit Schwung raus
    if (!skip && inp.throttle > 0) { b.speed = 3.5; b.gas = 1 }
  }
  // Ergebnis: Wer noch fährt, steht mit seiner Runde da (keine hochgerechnete Zeit)
  function results() {
    race.results = standings().map((x, i) => ({ place: i + 1, me: x.me, name: x.name, num: x.num, color: x.color, t: x.finish, time: x.raus ? `K.O. in Runde ${x.raus}` : x.finish != null ? fmt(x.finish) : race.lost ? 'weiter' : `fährt · Rd. ${clamp(Math.floor((x.s - startS) / T.L) + 1, 1, LAPS)}/${LAPS}` }))
  }
  function finishRace() {
    race.phase = 'ziel'; race.finish = race.time
    results(); race.place = race.results.find(x => x.me).place
    g.over = true; cheer = 4; audio.play('cheer'); audio.play('wave')
    if (geist) race.geistDiff = geist.fertig(race.finish)
    const schneller = race.geistDiff != null && race.geistDiff < 0
    mx.big(LAW ? 'ENTKOMMEN!' : geist ? (race.geistDiff == null ? 'GEIST GESETZT' : schneller ? 'GEIST GESCHLAGEN!' : 'IM ZIEL') : race.place === 1 ? 'SIEG!' : `${race.place}. PLATZ`, geist ? race.geistDiff == null || schneller : race.place === 1)
    race.confetti = 0 // Konfetti kommt aus step() (race.doneT), kein Timer, der ein beendetes Spiel überlebt
    g.ergebnis = ergebnis(true, 'ziel', [
      { name: 'Platz', wert: nRiv ? `${race.place}. von ${nRiv + 1}` : null },
      { name: 'Zeit', wert: fmt(race.finish) },
      { name: 'Beste Runde', wert: best && !LAW ? fmt(best) : null },
      { name: 'Punkte', wert: g.score },
    ])
    race.hook = call('finish', { place: race.place, total: nRiv + 1, time: fmt(race.time), best: best ? fmt(best) : '' }) || null
  }
  // Niederlage (K.O., Lawine): kein Zieleinlauf, keine Auto-Wiederholung, nach kurzer Pause die Ende-Karte
  function verloren(grund, titel) {
    if (race.phase !== 'race') return
    race.phase = 'ziel'; race.lost = true; race.lostTitel = titel; race.lostText = grund; race.replayed = true
    results(); race.place = race.results.find(x => x.me).place
    g.over = true; audio.play('raus'); mx.big(titel.toUpperCase())
    g.ergebnis = ergebnis(false, grund, [{ name: 'Zeit', wert: fmt(race.time) }, { name: 'Punkte', wert: g.score }])
  }
  // K.O.: Sobald alle bis auf einen die Linie der Runde überquert haben, ist dieser eine raus
  function koSchritt() {
    const aktiv = aktiveGegner(), linie = lapLine(race.koRunde), ich = b.prog >= linie
    if (aktiv.filter(r => r.s >= linie).length + (ich ? 1 : 0) < aktiv.length) return
    if (!ich) return verloren(`Ausgeschieden in Runde ${race.koRunde}`, 'Ausgeschieden')
    const r = aktiv.reduce((m, q) => q.s < m.s ? q : m)
    r.out = race.koRunde; race.koRunde++
    if (aktiv.length === 1) return finishRace()
    mx.big(`${r.name.toUpperCase()} RAUS!`, true); audio.play('raus'); cheer = 2.5; audio.play('cheer')
  }
  function lawinenSchritt(dt) {
    const vorbei = race.phase !== 'race'
    lawGap = lawine.step(dt, b.prog, { sturz: b.crash > 0, halt: vorbei }); lawine.merke(clock)
    if (vorbei) return
    race.knapp = Math.min(race.knapp, lawGap)
    const nah = clamp(1 - lawGap / 60, 0, 1)
    if ((grollT -= dt) <= 0) { grollT = 0.4; audio.play('lawine', nah) }
    if (lawGap < 35) fx.shake(dt * (2.3 + 2.2 * nah))
    if (lawGap <= 2 && !g.gott) { if (!b.crash) crash('lawine'); verloren('Von der Lawine eingeholt', 'Verschüttet') }
  }
  function showEnd() {
    // schon gezeigt (z. B. nach „Wiederholung ansehen“): Ende-Karte nur wieder einblenden
    if (race.endShown) { if (typeof document !== 'undefined') document.getElementById('overOv')?.classList.remove('hidden'); return }
    race.endShown = true; results()
    const r = race.hook || {}, zeit = fmt(race.finish ?? race.time), d = race.geistDiff
    // Modi ohne Gegner und Niederlagen haben eigene Überschriften statt Platz und Rundenzeit
    const [titel, gross, klein] = race.lost ? [race.lostTitel + '!', race.lostTitel, `${race.lostText} · nach ${zeit}`]
      : LAW ? ['Entkommen!', zeit, `Knappster Abstand zur Lawine: ${Math.round(race.knapp)} m`]
      : geist ? [d == null ? 'Geist gesetzt!' : d < 0 ? 'Geist geschlagen!' : 'Im Ziel!', zeit, d == null ? 'Beim nächsten Versuch fährt diese Fahrt als Geist mit' : `${Math.abs(d).toFixed(1).replace('.', ',')} s ${d < 0 ? 'schneller' : 'langsamer'} als dein Geist`]
      : [race.place === 1 ? 'Sieg!' : race.place <= 3 ? 'Podest!' : 'Im Ziel!', '', '']
    hud.gameOver?.(g.score, 0, { title: r.title || titel, text: r.text || klein || `${race.place}. Platz von ${nRiv + 1} · Zeit ${zeit}`, ergebnis: g.ergebnis })
    const e = typeof document !== 'undefined' && document.getElementById('overTxt')
    if (e && !r.text) mx.endCard(e, { gross, klein, place: race.place, total: nRiv + 1, time: zeit, best: best ? fmt(best) : '–', neu: race.newBest, rows: race.results, onReplay: () => { document.getElementById('overOv')?.classList.add('hidden'); startReplay({ end: true }) } })
  }
  // Rempler mit Gegnern: auseinanderschieben, Tempo tauschen, hart = Sturz
  function bump() {
    if (b.crash) return
    for (const r of rivals.riders) {
      if (r.crashT > 0 || r.out) continue
      const st = r.st, dx = b.x - st.x, dz = b.z - st.z, dy = b.y - st.y, dist = Math.hypot(dx, dz)
      if (dist > 1.15 || Math.abs(dy) > 1.3) continue
      const nx = dx / (dist || 1), nz = dz / (dist || 1), push = (1.15 - dist) * 0.5
      b.x += nx * push; b.z += nz * push; r.d -= (nx * Math.cos(st.yaw) - nz * Math.sin(st.yaw)) * push
      const rel = Math.abs(b.speed - r.v)
      if (b.speed > r.v) { b.speed = lerpN(b.speed, r.v, 0.35); if (rel > 9 && Math.random() < 0.5) rivals.crash(r) } else r.v = lerpN(r.v, b.speed, 0.4)
      audio.play('hit'); fx.shake(0.25); if (!b.ground && dy > 0.6 && rel > 6) crash('crash')
      if (clock - bumpToast > 4) { bumpToast = clock; g.toast('Rempler!', 700) }
    }
  }
  const lerpN = (a, c, k) => a + (c - a) * k
  let bumpToast = -9

  // ---------- Aufzeichnung + TV-Wiederholung ----------
  const pst = newPose(), recorder = createRecorder(1 + nRiv), director = createDirector({ T, side, extra: deko.cams, rnd: rrnd, crowd: deko.crowd })
  const rpPoses = Array.from({ length: 1 + nRiv }, newPose), livePoses = [pst, ...rivals.riders.map(r => r.st)]
  const replay = { on: false, t: 0, t0: 0, t1: 0, speed: 1, end: false, armedAt: 0, prevLand: [], edge: {} }
  function startReplay({ end = false } = {}) {
    if (recorder.size < 20) { hud.toast('Noch keine Aufnahme', 1200); return false }
    const t1 = recorder.last, marks = race.lapMarks.filter(t => t < t1 - 5)
    let t0 = end && marks.length >= 2 ? marks[marks.length - 2] : marks.length ? marks[marks.length - 1] : recorder.first
    if (end && race.finish != null && race.lapMarks.length >= 2) t0 = race.lapMarks[race.lapMarks.length - 2]
    if (t1 - t0 < 8) t0 = t1 - 30
    t0 = Math.max(recorder.first, t0, t1 - 48)
    Object.assign(replay, { on: true, t: t0, t0, t1, speed: 1, end, armedAt: performance.now() + 500, prevLand: rpPoses.map(() => 0) })
    if (end || race.phase === 'ziel') { race.replayed = true; race.confetti = 6 } // keine zweite Auto-Wiederholung hinter der Ende-Karte
    fx.clear() // Live-Partikel (Konfetti, Dreck) gehören nicht in die Aufzeichnung
    geist?.weg(); director.reset(); mx.replay(true, ''); inp = {}
    return true
  }
  function stopReplay() {
    if (!replay.on) return
    replay.on = false; mx.replay(false)
    for (const [i, m] of [model, ...rivals.riders.map(r => r.model)].entries()) applyPose(m, livePoses[i], 0, root, clock)
    if (replay.end || race.phase === 'ziel') showEnd()
  }
  let fixedCam = null, auto = false // feste Kamera für Fotos/Tests: { x, y, z, tx, ty, tz, fov }
  const camLabel = { zoom: 'STRECKE', jump: 'SPRUNG-KAMERA', drone: 'DROHNE', heli: 'HELI' }
  function renderReplay(dt) {
    const want = (() => { const st = rpPoses[0]; return st.air && st.y - H(st.x, st.z) > 2.2 ? 0.42 : 1 })()
    replay.speed += (want - replay.speed) * Math.min(1, dt * 4)
    replay.t += dt * replay.speed
    if (replay.t >= replay.t1) { stopReplay(); return false }
    recorder.read(replay.t, rpPoses); model.armsOnly(false)
    const all = [model, ...rivals.riders.map(r => r.model)], rdt = dt * replay.speed
    fx.particles(rdt)
    for (const m of all) m.bike.visible = true
    rpPoses.forEach((st, i) => {
      applyPose(all[i], st, rdt, root, clock)
      all[i].rider.visible = i > 0 || !model.noRider
      if (st.land > 0.25 && replay.prevLand[i] <= 0.25) fx.spawn({ x: st.x, y: st.y + 0.15, z: st.z }, { n: 6, color: dirtCol(), speed: 3.5, size: 0.6, life: 1.0, up: 0.4, glow: false, gravity: 0, soft: true, grow: 3 })
      // Roost + Staubfahne wie im Rennen (in Zeitlupe entsprechend seltener)
      if (!st.air && st.gas > 0.6 && st.speed > 4 && Math.random() < 0.5 * Math.min(1, replay.speed)) roostFx(fx, dirtCol(), { x: st.x, y: st.y, z: st.z, yaw: st.yaw, v: st.speed, k: quality === 'low' ? 0.6 : 1.4, dust: quality !== 'low' && Math.random() < 0.3 })
      replay.prevLand[i] = st.land
    })
    const me = rpPoses[0], ni = T.near[T.cell(me.x, me.z)], s = ni >= 0 ? T.pts[ni].s : 0
    const kind = director.update(camera, me, s, rdt)
    mx.camLabel((camLabel[kind] || '') + (replay.speed < 0.8 ? ' · ZEITLUPE' : ''))
    audio.motor(55 + clamp(me.speed / 40, 0, 1) * 110, 0.03 + me.gas * 0.03)
    return true
  }

  // Linie der KI-Fahrer (moto/race.js): zielt auf einen Punkt 9 m voraus, hält ihr Tempo-Profil (track.skill),
  // auf der Rampe und vor Vollgas-Sprüngen Gas. → { throttle, steer } für den Boden; in der Luft steuert der Aufrufer selbst
  function pilot() {
    const zs = lastS + 9 + b.speed * 0.25, zi = Math.floor((((zs % T.L) + T.L) % T.L) / T.L * T.N) % T.N
    const p = frame(zs, T.bank && T.bogen ? -T.bogen[zi] * T.W * LINIE : 0), want = Math.atan2(p.x - b.x, p.z - b.z), nf = T.feats.find(f => f.v0 && f.s + f.up > lastS && f.s - lastS < 40)
    let gas = nf?.gas ? 1 : 0.8
    if (SKILL) { // Tempo-Profil der Gegner halten, auf der Rampe Gas stehen lassen
      const onRamp = T.feats.some(f => f.max && lastS >= f.s - 1 && lastS <= f.s + f.up), over = b.speed - rivals.prof[Math.max(0, T.near[T.cell(b.x, b.z)])]
      gas = onRamp ? 1 : over > 1.5 ? -clamp(over * 0.3, 0.3, 1) : over > 0 ? 0.4 : 1
    }
    return { throttle: gas, steer: clamp(wrap(want - b.yaw) * 2.2, -1, 1) }
  }
  function step(dt) {
    if (g.paused || replay.on) return
    if (workshop?.step(dt,inp)) return
    if (workshop?.test) inp = {}
    fx.particles(dt) // Teilchen im festen Schritt (stepFrames in Tests häuft sonst Hunderte an)
    clock += dt; lapT += dt; cheer = Math.max(0, cheer - dt); mooT -= dt; legsOut = Math.max(0, legsOut - dt * 1.6); landK = Math.max(0, landK - dt * 3)
    if (raceOn && race.phase !== 'start') race.time += dt
    if (spec.on?.tick) call('tick', dt) // eigene Regeln je Schritt (1/60 s)
    // Startgatter: Ampel + Countdown, Fahrer stehen, Motor heult
    if (race.phase === 'start') {
      race.t += dt
      const n = race.t < 1 ? 0 : race.t < 2 ? 3 : race.t < 3 ? 2 : race.t < race.dropAt ? 1 : 0
      if (n !== race.count) { race.count = n; if (n) { mx.big(String(n)); mx.lights(4 - n, false); audio.play('beep') } }
      if (race.t >= race.dropAt) goRace()
      else { if (LAW && (grollT -= dt) <= 0) { grollT = 0.5; audio.play('lawine', 0.35 + race.t * 0.1); fx.shake(0.12) } b.speed = 0; b.sus += ((inp.throttle > 0 ? 0.06 : 0.02) - b.sus) * Math.min(1, dt * 6); lawine?.merke(clock); rivals.step(dt, { go: false, others: [], raceT: 0, laps: LAPS }); poseAll(dt); recorder.sample(clock, livePoses); return }
    }
    if (race.drop < 1) { race.drop = Math.min(1, race.drop + dt * 4); deko.setGate(race.drop) }
    if (raceOn) {
      meOther.s = b.prog; meOther.v = b.speed; { const tp = T.pts[Math.max(0, T.near[T.cell(b.x, b.z)])]; meOther.d = (b.x - tp.x) * Math.cos(tp.yaw) - (b.z - tp.z) * Math.sin(tp.yaw) }
      rivals.step(dt, { go: race.phase !== 'start', others: [meOther, ...rivals.riders], player: { prog: b.prog }, raceT: race.time, laps: KO ? 0 : LAPS })
      if (race.phase === 'race') bump()
      if (KO && race.phase === 'race') koSchritt()
      if (LAW) lawinenSchritt(dt)
      if (geist && race.phase === 'race') { geist.merke(race.time, pst, b.prog); geistT = geist.abstand(b.prog, race.time) }
    }
    // Flow sickert weg, Schub läuft ab; Windschatten: dicht hinter einem Gegner auf der Geraden
    schubT = Math.max(0, schubT - dt); if (b.ground) g.flow = Math.max(0, g.flow - dt * 0.02)
    sogT = Math.max(0, sogT - dt)
    if (nRiv && b.ground && b.speed > 14 && race.phase === 'race' && !T.pts[Math.max(0, T.near[T.cell(b.x, b.z)])].k && rivals.riders.some(r => !r.out && !r.crashT && r.s - b.prog > 3.5 && r.s - b.prog < 18 && Math.abs(r.d - meOther.d) < 1.6)) sogT = 0.35
    b.sv += (((b.ground ? 0.03 : -0.07) - b.sus) * 180 - b.sv * 14) * dt; // in der Luft federn die Räder aus
    b.sus = clamp(b.sus + b.sv * dt, -0.08, 0.3) // Feder + Dämpfer
    if (comboT > 0 && (comboT -= dt) <= 0) g.combo = 1
    if (race.phase === 'ziel') {
      race.doneT += dt; inp = { throttle: race.doneT < 1.2 ? 0.5 : 0, steer: 0 }
      if (race.lost && !race.endShown && race.doneT > 1.8) showEnd()
      while (!race.lost && race.confetti < 6 && race.doneT >= 0.2 + race.confetti * 0.26) { const i = race.confetti++; fx.spawn({ x: b.x + (Math.random() - 0.5) * 10, y: b.y + 7 + Math.random() * 3, z: b.z + (Math.random() - 0.5) * 10 }, { n: 30, color: [0xffd60a, 0xe63946, 0x2a9df4, 0xffffff][i % 4], speed: 7, size: 0.16, life: 1.1, up: 2, gravity: 4 }) }
      if (race.doneT > 2.6 && !race.replayed) { race.replayed = true; if (!startReplay({ end: true })) showEnd() }
    }
    if (b.crash) {
      b.crash -= dt
      for (const o of [b, rider]) {
        o.vy -= 14 * dt; o.x += o.vx * dt; o.y += o.vy * dt; o.z += o.vz * dt
        const h = H(o.x, o.z) + (o === b ? 0.3 * Math.abs(Math.sin(b.cRoll)) : 0.3)
        if (o.y < h) { // harter Aufschlag springt und bremst, sonst nur rutschen
          const hard = o.vy < -2.5; o.y = h; o.vy = hard ? -o.vy * 0.4 : 0
          if (hard) { o.vx *= 0.8; o.vz *= 0.8; fx.spawn({ x: o.x, y: h, z: o.z }, { n: 3, color: dirtCol(), speed: 2, size: 0.5, life: 0.8, up: 0.5, glow: false, gravity: 0, soft: true, grow: 2 }); if (o === b) b.cpv *= 0.45 }
        }
        if (o.y <= h + 0.05) { const fr = Math.exp(-dt * 2.2); o.vx *= fr; o.vz *= fr } // rutscht mit Reibung aus
      }
      // Motorrad überschlägt sich kurz und kommt auf der Seite liegend zur Ruhe
      rider.rot += dt * 9 * clamp(Math.hypot(rider.vx, rider.vz) / 8, 0, 1)
      b.cpv *= Math.exp(-dt * 1.5); b.pitch = wrap(b.pitch + b.cpv * dt); if (b.y <= H(b.x, b.z) + 0.35) b.pitch += wrap(slope(b.x, b.z, b.yaw, -0.7, 0.7) - b.pitch) * Math.min(1, dt * 4)
      b.cRoll += (b.cSide * 1.42 - b.cRoll) * Math.min(1, dt * 4); b.lean = b.cRoll
      if (Math.hypot(b.vx, b.vz) > 3 && Math.random() < 0.5) puff(b.x, b.y, b.z, 1, b.vx * 0.2, b.vz * 0.2)
      if (b.crash <= 0 || inp.flip) respawn()
      poseAll(dt); recorder.sample(clock, livePoses)
      return
    }
    if (auto && race.phase !== 'ziel') inp = pilot() // Autopilot (Tests, Vorführung)
    if (inp.flip) return respawn()
    const ri=inp.ride||{}
    const wet=workshop?.test?0:weather.wet
    const gearing=transmission(b,{up:shiftUp,down:shiftDown},dt,manual&&!workshop?.test)
    shiftUp=shiftDown=false
    const thr = inp.throttle || 0, st = inp.steer || 0, trick = inp.fire
    // Leertaste = Handbremse (Hinterrad blockiert, Kupplung gezogen), Shift = zurücklehnen (mit Gas: Wheelie)
    const hand = !!inp.brake, rear = !!ri.rear || hand, lean = !!(inp.boost || inp.alt)
    b.back += ((lean ? 1 : 0) - b.back) * Math.min(1, dt * 9)
    // Gas und Bremse wandern weich: kurz antippen = dosieren, durchdrücken = Vollgas.
    const move = (from, to, up, down) => from + clamp(to - from, -down * dt, up * dt)
    b.gas = move(b.gas, ri.clutch || hand ? 0 : clamp(thr, 0, 1), B.gasUp ?? (b.gas < 0.75 ? 3 : 1.2), 5); b.brk = move(b.brk, Math.max(0, -thr), 5, 10) // gasUp = Gas geht schneller auf (Arcade)
    const c = T.cell(b.x, b.z), idx = T.near[c], onTrack = building && T.dirt[c]>.5 || T.lat[c] < T.W + 1.5
    // Lenker folgt der Eingabe: Tastatur weich (steerIn beim Einlenken, steerOut beim Zurückstellen), Controller direkt (padSteer)
    const sIn = auto ? 9 : ri.pad ? (B.padSteer ?? 9) : (B.steerIn ?? 9), sOut = auto || ri.pad ? sIn : (B.steerOut ?? sIn)
    b.steer += (st - b.steer) * Math.min(1, dt * (Math.abs(st) > Math.abs(b.steer) && st * b.steer >= 0 ? sIn : sOut))
    if (b.ground) {
      if (imGraben()) return crash('schlucht')
      if (SKILL) cornerCheck(idx, c, dt)
      const front = slope(b.x, b.z, b.hd, 0, 1)
      if (front > 1.1) { if (b.speed > 8) return crash('wall'); b.speed = Math.min(b.speed, -1.5) }
      const gp = slope(b.x, b.z, b.hd, -0.35, 0.35)
      // Flow, Schub und Windschatten heben die Spitze – nicht, wenn der nächste Sprung damit zu weit würde
      const plus = !building && onTrack && (g.flow > 0 || schubT > 0 || sogT > 0) && !vorSprung()
      const top = onTrack ? B.topSpeed * (plus ? 1 + 0.08 * g.flow + (sogT > 0 ? 0.04 : 0) : 1) : B.topSpeed * (SKILL ? 0.45 : 0.65) // neben der Strecke: tiefer Boden, Abkürzen lohnt nicht
      // Radlast: in Senken und Rampen viel Druck auf dem Reifen, über Kuppen fast keiner – dann greift weder Gas noch Lenkung
      const lost = 1 - clamp(b.n * 1.3, 0, 1), engine = Math.max(-3, B.accel * wt(B) * (b.gas - b.speed / top))
      const power=bigBore&&!workshop?.test?1+.18*clamp(1-b.speed/28,0,1):1
      const push = (plus && schubT > 0 && b.gas > 0.5 ? 6 * schubT : 0) + accel(B,b.speed,b.gas*gearing*power,gp,top,onTrack ? .3+wet*.38 : (SKILL?4.5:2)+wet) - engine * lost - (rear?Math.min(hand?8:11,Math.max(0,b.speed)*4):0) + (thr < 0 ? (b.speed > 0.5 ? -b.brk * B.brake : b.speed > -4 ? -5 : 0) : 0)
      b.speed = workshop?.test ? workshop.speed : b.speed + push * dt
      b.wh += (clamp(push * 0.009, -0.07, 0.09) - b.wh) * Math.min(1, dt * 7) // Vorderrad wird beim Gasgeben leicht, taucht beim Bremsen
      if(!workshop?.test&&wheelie(b,{weight:ri.weight,rear,lt:ri.lt,hold:lean&&!ri.weight},dt,gp))return crash('loop')
      // Langer Wheelie: alle 25 m ein Bonus, der mit der Weite wächst
      const stufe=Math.floor(b.balanceMetres/25)
      if(!stufe)wheelieStufe=0
      else if(stufe>wheelieStufe){wheelieStufe=stufe;const pts=150*stufe*g.combo;g.score+=pts;comboT=Math.max(comboT,6);hud.pop(`WHEELIE ${stufe*25} m +${pts}`);audio.play('beep');flowPlus(.1)}
      if(b.lift<.08&&b.balanceMetres>0){
        if(b.balanceMetres>=3){
          const best=b.balanceMetres>bestLift
          bestLift=Math.max(bestLift,b.balanceMetres)
          g.score+=Math.round(b.balanceMetres*12)
          hud.toast('Wheelie · '+b.balanceMetres.toFixed(1)+' m'+(best?' · Bestweite':''),1500)
        }
        b.balanceMetres=0
      }
      const rate = (1-.62*Math.min(1,b.lift))*Math.min(B.turn, Math.abs(b.speed) * 0.35) / (1 + Math.abs(b.speed) * (B.turnFade ?? 0.02))
      b.yaw += b.steer * rate * dt * (b.speed < 0 ? -1 : 1) * (hand ? 1.7 : 1)
      if (!building && idx >= 0 && onTrack && b.speed > 4) { // leichte Spurhilfe: Anlieger tragen einen mit
        const tp = T.pts[idx], off = (b.x - tp.x) * Math.cos(tp.yaw) - (b.z - tp.z) * Math.sin(tp.yaw)
        const d = wrap(tp.yaw - off * 0.025 - b.yaw) // zieht ganz leicht zur Ideallinie
        if (Math.abs(d) < 1) b.yaw += T.pts[idx].k * b.speed * dt * (SKILL ? 0.5 : 0.8) + (Math.abs(st) < 0.1 ? d * 1.6 * dt : 0)
        // Steiler Anlieger (track.bank): je weiter außen, desto mehr drückt der Hang das Motorrad zurück in die Kurve.
        // Wer einlenkt, wird voll getragen, ohne Lenken nur halb; wer bewusst nach außen lenkt, kommt raus
        const sg = Math.sign(tp.k)
        if (T.bank && sg && st * sg > -0.1) {
          const trag = smooth(0.3, 0.9, -sg * off / T.W) * (st * sg > 0.1 ? 1 : 0.5), weg = clamp(-sg * wrap(b.hd - tp.yaw), 0, 0.6)
          b.yaw += sg * trag * (0.35 * Math.abs(tp.k) * b.speed + 3 * weg) * dt
        }
      }
      for (const f of T.feats) if (f.type === 'turbo' && onTrack && lastS >= f.s && lastS < f.end && b.speed > 2 && b.speed < f.speed) { b.speed = f.speed; audio.play('turbo'); fx.shake(0.2); dust(12) }
      // Reifen: Fahrtrichtung folgt dem Lenker nur, soweit der Grip reicht. Zu schnell = Hinterrad rutscht.
      let turn = 0
      if (Math.abs(b.speed) > 2) {
        let bank = onTrack && idx >= 0 ? Math.min(BANK, Math.abs(T.pts[idx].k) * 20) * B.gravity : 0
        if (T.bank && bank) { const tp = T.pts[idx]; bank = Math.max(bank, T.steil(idx, (b.x - tp.x) * Math.cos(tp.yaw) - (b.z - tp.z) * Math.sin(tp.yaw)) * B.gravity) } // echte Schräge unter den Rädern
        // Vollgas kostet Seitenhalt: in der Kurve bricht das Heck aus
        // Handbremse: Hinterrad rutscht, das Heck darf weiter herum; nach dem Loslassen fängt es sich weich
        b.slide = hand ? 0.95 : Math.max(0.6, b.slide - dt * 0.8)
        // Anspruchsvolle Strecke: schon ab halbem Gas geht Seitenhalt verloren (voll auf: ein Viertel) – in der Kurve dosieren, am Ausgang aufdrehen
        // Fahrlinie (track.lines): Anlieger außen und Rinne innen halten mehr, die lose Mitte weniger
        let linie = 1
        if (T.bogen && idx >= 0 && onTrack) { const tp = T.pts[idx], [au, inn, lose] = spuren(T.bogen[idx], (b.x - tp.x) * Math.cos(tp.yaw) - (b.z - tp.z) * Math.sin(tp.yaw)); linie = 1 + 0.16 * au + 0.09 * inn - 0.06 * lose }
        const max = linie*(1-wet*.23)*(onTrack ? B.grip + bank : B.grip * 0.6) * (SKILL ? 1 - (B.gasSlip ?? 0.5) * clamp(b.gas - 0.5, 0, 0.5) : 1 - clamp(b.gas - B.cruise, 0, 1)) * (hand ? 0.6 : 1) * clamp(b.n, 0.3, 1.25) / Math.abs(b.speed), slip = clamp(wrap(b.yaw - b.hd), -b.slide, b.slide)
        if (hand && b.speed > 4 && Math.random() < 0.5) dust(2)
        b.yaw = b.hd + slip; turn = clamp(slip * 12, -max, max); b.hd += turn * dt
        b.speed -= Math.sign(b.speed) * Math.max(0, Math.abs(slip) - 0.08) * 12 * dt
        if (Math.abs(slip) > 0.2 && Math.random() < 0.6) { dust(2); roost(1) }
      } else b.hd = b.yaw
      b.lat = turn * b.speed
      const press = wrap(gp - b.gp) / dt * b.speed
      b.n += (clamp(Math.cos(gp) + press / B.gravity, 0, 2.2) - b.n) * Math.min(1, dt * 10)
      b.sv += clamp(press, -10, 40) * 0.6 * dt; b.gp = gp // Rampe drückt in die Federung
      // Der Boden kann nur drücken, nie ziehen: Fällt er schneller weg als die Schwerkraft zieht, fliegt das Motorrad
      // mit genau dem Schwung weiter, den die Rampe ihm gegeben hat.
      const free = b.vy - B.gravity * dt, surf = Math.sin(gp) * b.speed, flying = b.speed > 3 && free > surf + 0.12
      if (flying) { b.vy = free; b.speed = Math.hypot(b.hv, free) } else { b.vy = surf; b.hv = Math.cos(gp) * b.speed }
      b.vx = Math.sin(b.hd) * b.hv; b.vz = Math.cos(b.hd) * b.hv
      b.x += b.vx * dt; b.y += b.vy * dt; b.z += b.vz * dt
      // Setzt ein Rad zuerst auf, klappt das andere mit Masse und Dämpfung nach statt sofort zu kleben
      if (!flying) { b.pv += (wrap(gp - b.pitch) * 900 - b.pv * 50) * dt; b.pitch += b.pv * dt }
      const h = H(b.x, b.z)
      if (b.y - h > (flying ? 0.1 : 0.3)) takeoff()
      else if (!flying || b.y < h) b.y = h
      if (b.gas > 0.1 && b.speed > 3 && Math.random() < b.gas * b.gas * 0.3) dust(1)
      if (b.gas > 0.55 && b.speed > 2 && Math.random() < b.gas * 0.8) roost(schubT > 0 ? 3 : b.gas > 0.95 ? 2 : 1)
      if (orte?.pfuetze(b.x, b.z) && b.speed > 5) {
        fx.spawn({ x: b.x, y: b.y + 0.1, z: b.z }, { n: quality === 'low' ? 3 : 7, color: 0x8d8a78, speed: 3.5, size: 0.07, life: 0.55, up: 3.2, glow: false, gravity: 14, vel: { x: b.vx * 0.35, y: 0, z: b.vz * 0.35 } })
        if (weather.mud < 0.5) weather.splash(0.05)
      }
    } else {
      air.t += dt; b.vy -= B.gravity * dt; b.wh *= 1 - Math.min(1, dt * 5)
      if (thr <= 0) air.armP = true
      const p = ri.weight || (ri.pad && (ri.rt||ri.lt) ? 0 : air.armP ? thr : 0), y = auto ? 0 : st, hv = Math.hypot(b.vx, b.vz), hd = hv > 1 ? Math.atan2(b.vx, b.vz) : b.yaw
      const drag = 1 - 0.0015 * Math.hypot(hv, b.vy) * dt; b.vx *= drag; b.vy *= drag; b.vz *= drag
      // Wie beim echten Motorrad: Gas dreht nach hinten (Nase hoch), Bremse nach vorne. Ohne Eingabe folgt die Nase der Flugkurve
      const AS = ri.pad ? (B.padAssist ?? B.assist) : B.assist // Controller: eigene (meist kleinere) Landehilfe
      if (Math.abs(p) > 0.1) b.pv = clamp(b.pv + p * B.airPitch * dt, -5.2, 5.2)
      else b.pv += (wrap(Math.atan2(b.vy, Math.max(hv, 1)) - b.pitch) * AS - (b.pv - arcRate()) * 3) * dt
      const off = wrap(b.yaw - hd)
      const home = (1 - smooth(.15,.55,airLeft())) * Math.min(1,AS/2)
      b.yv = whipRate(off, b.yv, y*(1-home), B.airSpin, AS, b.y-H(b.x,b.z), b.vy, dt)
      b.pitch += b.pv * dt; b.yaw += b.yv * dt; air.pitch += b.pv * dt; air.yaw += b.yv * dt
      air.whip = Math.max(air.whip, Math.abs(wrap(b.yaw - hd)))
      if (Math.abs(wrap(b.yaw - hd)) > 0.45) air.whipT += dt
      if(rear)b.pv-=4*dt
      b.weight += ((ri.weight || 0) - b.weight) * Math.min(1, dt * 8)
      if (trick) { if (!air.trick) b.side = Math.sign(st); air.trick += dt }
      b.x += b.vx * dt; b.y += b.vy * dt; b.z += b.vz * dt
      for (const r of rings) if (r.visible && Math.hypot(r.position.x - b.x, r.position.y - b.y - 1.2, r.position.z - b.z) < 3) { r.visible = false; g.score += 500 * g.combo; hud.pop('RING +' + 500 * g.combo); audio.play('ring'); fx.spawn(r.position, { n: 20, color: 0xffd60a }) }
      if (b.y <= H(b.x, b.z)) land(dt)
    }
    if(spec.mxMode!==2)tracks.step(b,wet,workshop)
    const dx=Math.sin(b.hd)*.72,dz=Math.cos(b.hd)*.72
    suspension(b,dt,b.ground?clamp(H(b.x+dx,b.z+dz)-b.y-.72*Math.tan(b.gp),-.09,.12):0,b.ground?clamp(H(b.x-dx,b.z-dz)-b.y+.72*Math.tan(b.gp),-.09,.12):0)
    b.trick += ((!b.ground && trick ? 1 : 0) - b.trick) * Math.min(1, dt * 9)
    // Das Heck dreht weiter als die Seitenneigung des Bikes.
    b.lean += ((b.ground ? -Math.atan((b.lat || 0) / B.gravity) * 0.6 : whipRoll(whipOff(), st)) - b.lean) * Math.min(1, dt * (b.ground ? 8 : 10))
    for (const t of trees) if (Math.abs(t.x - b.x) < 0.8 && Math.abs(t.z - b.z) < 0.8 && b.y < t.y + 4 && !b.crash) crash('tree')
    for (const k of cows) if (mooT <= 0 && Math.hypot(k.position.x - b.x, k.position.z - b.z) < 6) { mooT = 3; audio.play('moo'); if (b.y - k.position.y < 3) call('cow') }
    b.x = clamp(b.x, T.x0 + 3, T.x0 + T.nx - 4); b.z = clamp(b.z, T.z0 + 3, T.z0 + T.nz - 4)
    // Runden: Strecke seit Start mitzählen (Abkürzungen quer übers Gelände zählen nicht)
    const i = T.near[T.cell(b.x, b.z)]
    if (i >= 0) {
      const s = T.pts[i].s; let ds = s - (lastS % T.L); ds -= Math.round(ds / T.L) * T.L
      if (Math.abs(ds) < 25) b.prog += ds
      lastS = s
      if (b.prog >= lapLine(lap) && race.phase !== 'ziel') {
        // Teilrunde (nach Neuladen mitten in der Runde) oder nach vorn versetzt: keine Bestzeit, kein Runden-Hook
        const valid = lapValid, isBest = valid && (!best || lapT < best); lapValid = true
        if (isBest) { best = lapT; race.newBest = true; try { localStorage.setItem(BEST_KEY, String(best)) } catch { } }
        audio.play('wave'); if (valid) call('lap', { lap, time: fmt(lapT), best: isBest }); race.laps.push(lapT); race.lapMarks.push(clock)
        g.score += 1000; lap++; lapT = 0; for (const r of rings) r.visible = true
        if (raceOn && race.phase === 'race' && !KO) { if (lap > LAPS) finishRace(); else if (lap === LAPS) mx.big('LETZTE RUNDE') }
      }
    }
    if (nRiv && race.phase === 'race') {
      const list = standings(); race.place = list.findIndex(x => x.me) + 1
      if (!race.holeshot && b.prog >= rivals.firstTurn) { race.holeshot = true; if (rivals.riders.every(r => r.s < b.prog)) { g.toast('HOLESHOT! +500', 1600); g.score += 500; cheer = 2; audio.play('perfect') } }
    }
    poseAll(dt); recorder.sample(clock, livePoses)
  }
  // Wie weit das Motorrad in der Luft quer zur Flugrichtung steht (+ = Nase links)
  function whipOff() { return b.ground || b.crash || Math.hypot(b.vx, b.vz) < 1 ? 0 : wrap(b.yaw - Math.atan2(b.vx, b.vz)) }
  // Körperhaltung des Spielers: steht auf Geraden und in der Luft, sitzt in Kurven (Innenbein raus), Beine raus nach harten Landungen
  function poseAll(dt) {
    const f = k => 1 - Math.exp(-dt * k)
    pst.whip += (clamp(whipOff() / 0.8, -1.25, 1.25) - pst.whip) * f(14)
    pst.x = b.x; pst.y = b.y; pst.z = b.z; pst.yaw = b.yaw; pst.pitch = b.pitch - Math.abs(pst.whip) * 0.12; pst.lift=b.lift; pst.fork=b.fork; pst.shock=b.shock
    pst.roll = b.crash ? b.lean : clamp(b.lean-pst.whip*(B.whipFlat||0)-(!b.ground&&b.scrub?b.scrub*.30*Math.sin(Math.min(1,(air?.t||0)/.85)*Math.PI):0), -1.45, 1.45); pst.steer = b.steer; pst.sus = b.sus; pst.wh = b.wh || 0
    pst.speed = b.speed; pst.gas = b.gas || 0; pst.air = b.ground ? 0 : 1; pst.trick = b.trick; pst.side = b.side || 0
    const corner = b.ground && Math.abs(b.steer) > 0.45 && Math.abs(b.speed) < 20
    pst.stand += ((b.ground&&(b.lift>.12||b.back>.3)?0:!b.ground ? 0.9 : Math.abs(b.speed) > 11 && Math.abs(b.steer) < 0.35 ? 1 : 0) - pst.stand) * f(5)
    pst.dab += ((corner ? 1 : 0) - pst.dab) * f(6); pst.dabSide = Math.sign(b.steer) || 1
    pst.legsOut = legsOut; pst.land = landK; pst.lean = b.lean * 0.35; pst.tp = !b.ground ? -0.12 : (b.gas > 0.9 ? 0.15 : 0.04)
    const load = Math.min(1, Math.max(0, b.fork + b.shock) * 2.2 + landK * .65)
    // Zurücklehnen: Hüfte weit nach hinten, Arme lang – der Oberkörper bleibt dafür leicht vorgebeugt
    pst.tp += load * .12 - (b.weight * .27 + b.lift * .15) * (1 - b.back) + b.back * .12
    pst.shift = -b.lean * .085
    pst.weight = Math.max(b.weight, b.back * 1.3) + .36 * b.brk - .16 * b.gas; pst.crash = b.crash ? 1 : 0
    if (rider) { pst.rx = rider.x; pst.ry = rider.y - 0.5; pst.rz = rider.z; pst.rrx = rider.rot; pst.rry = b.yaw + rider.rot * 0.3 * rider.spin; pst.rrz = rider.rot * 0.15 * rider.spin }
    for (const r of rivals.riders) rivals.pose(r, dt, clock)
  }

  // ---------- Bild ----------
  const E = new THREE.Euler(0, 0, 0, 'YXZ'), camQ = new THREE.Quaternion(), want = new THREE.Quaternion(), look = new THREE.Vector3(), cp3 = new THREE.Vector3()
  const FLIP = new THREE.Quaternion().setFromEuler(new THREE.Euler(-0.2, Math.PI, 0, 'YXZ'))
  const stage = renderer.domElement?.parentElement || (typeof document !== 'undefined' ? document.body : null)
  const tracks=tyreLines(root,T,quality==='low'?520:1900)
  const direction = artDirection(root,T,spec)
  function restyle() {
    applyStyle(ctx, style, quality)
    direction.apply(style)
    berge?.apply(style, quality); orte?.setStyle(style); lawine?.setStyle(style)
  }
  const weather=atmosphere(root,stage,ctx)
  const mx = createMotoHud(stage, { race: raceOn, solo: SOLO, flow: !building, tacho: !WERK, onReplay: () => { if (!replay.on) startReplay() }, onSkip: stopReplay })
  let camY = 0
  // Weiche Boden-Schatten unter jedem Motorrad (Niedrig/Mittel ohne echte Schatten): ein Instanz-Mesh für alle
  const blob = (() => {
    const tex = textTex(64, 64, c => { const r = c.createRadialGradient(32, 32, 0, 32, 32, 32); r.addColorStop(0, 'rgba(0,0,0,.6)'); r.addColorStop(0.6, 'rgba(0,0,0,.3)'); r.addColorStop(1, 'rgba(0,0,0,0)'); c.fillStyle = r; c.fillRect(0, 0, 64, 64) })
    const m = new THREE.InstancedMesh(new THREE.PlaneGeometry(1, 1).rotateX(-Math.PI / 2), new THREE.MeshBasicMaterial({ map: tex, transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -4, polygonOffsetUnits: -8 }), 1 + nRiv)
    m.frustumCulled = false; m.renderOrder = 1; m.name = 'boden-schatten'; root.add(m); return m
  })()
  function blobs(poses) {
    blob.visible = quality === 'low' || quality === 'medium'
    if (!blob.visible) return
    blob.count = fixedCam?.solo ? 1 : poses.length
    poses.forEach((st, i) => {
      const gy = H(st.x, st.z), up = clamp((st.y - gy) / 7, 0, 0.7), k = i && !replay.on && rivals.riders[i - 1]?.weg ? 0 : 1 - up
      blob.setMatrixAt(i, M.compose(V.set(st.x, gy + 0.11, st.z), Q.setFromAxisAngle(UP, st.yaw), S.set(0.95 * k, 1, 2.1 * k)))
    })
    blob.instanceMatrix.needsUpdate = true
  }
  function lods() { for (const rv of rivals.riders) rv.model.lod(camera.position.distanceTo(rv.model.bike.position) > 45 * (PREFS.lod ?? 1)) }
  // Schatten-Bereich: liegt größtenteils vor der Kamera (dahinter sieht ihn keiner) und rastet auf Schatten-Pixel ein, damit Kanten nicht kriechen
  const sZ = new THREE.Vector3(), sX = new THREE.Vector3(), sY = new THREE.Vector3(), sP = new THREE.Vector3(), sF = new THREE.Vector3()
  function aimSun(x, y, z) {
    const sun = ctx.sun; if (!sun) return
    const ext = sun.shadow.camera.right; sP.set(x, y, z)
    if (!fixedCam) { camera.getWorldDirection(sF).setY(0); if (sF.lengthSq() > 0.04) sP.addScaledVector(sF.normalize(), ext * 0.4) }
    const px = 2 * ext / sun.shadow.mapSize.x
    sZ.copy(ctx.sunOff).normalize(); sX.crossVectors(UP, sZ).normalize(); sY.crossVectors(sZ, sX)
    const u = sP.dot(sX), v = sP.dot(sY)
    sP.addScaledVector(sX, Math.round(u / px) * px - u).addScaledVector(sY, Math.round(v / px) * px - v)
    sun.target.position.copy(sP); sun.position.copy(sP).add(ctx.sunOff)
  }
  const seg = new THREE.Vector3(), rel = new THREE.Vector3()
  function blocksView(st) {
    rel.set(st.x - camera.position.x, st.y + 0.8 - camera.position.y, st.z - camera.position.z)
    if (rel.length() < 3.6) return true
    seg.set(b.x - camera.position.x, b.y + 0.8 - camera.position.y, b.z - camera.position.z)
    const L2 = seg.lengthSq(), t = clamp(rel.dot(seg) / (L2 || 1), 0, 1)
    return t < 0.92 && rel.distanceTo(seg.multiplyScalar(t)) < 1.1
  }
  function render(dt, snap) {
    weather.update(g.paused?0:dt,camera,quality,ribbon,cams[camIndex%cams.length]==='ego'&&!workshop?.working)
    schmutz.value = building ? 0 : -0.3 + 0.22 * clamp(b.prog / (T.L * (raceOn ? LAPS : 3)), 0, 1) // sauber am Gatter, im Ziel leicht eingesaut: Spritzer unten, Farben und Schriften bleiben klar
    const parked=workshop?.render(dt)
    if (workshop) {
      const eye=parked?camera.position:b
      const radius=quality==='low'?112:quality==='ultra'?225:160
      for(const chunk of chunks)chunk.lod(eye.x,eye.z,radius)
    }
    if (parked) { stepPuffs(dt); fx.update(dt,true); return }
    if (workshop) model.rider.visible = !model.noRider
    fx.update(dt, true)
    stepPuffs(dt); for (const [i, q] of balloons.entries()) {
      q.b.position.y = q.y + Math.sin(clock * 0.4 + i) * 1.5
      const end = drawEnd(), k = end === Infinity ? 1 : 1 - smooth(end * 0.72, end * 0.95, q.b.position.distanceTo(camera.position)) // hinter der Sichtgrenze weg
      q.b.visible = k > 0.01; q.b.scale.setScalar(Math.max(0.01, k))
    }
    for (const r of rings) r.scale.setScalar(1 + Math.sin(clock * 4) * 0.04)
    if (replay.on && renderReplay(dt)) {
      aimSun(rpPoses[0].x, rpPoses[0].y, rpPoses[0].z); cullWorld(); berge?.folge(camera, drawEnd()); alpin?.update(clock + replay.t)
      deko.update(clock + replay.t, cheer > 0 || rpPoses[0].air ? 1 : 0, rpPoses[0], camera.position, drawEnd() + 5); blobs(rpPoses); lods()
      orte?.update(clock + replay.t, camera, drawEnd()); lawine?.render(camera, clock + replay.t, lawine.beiZeit(replay.t))
      mx.update({ paused: false, lines: 0 })
      return
    }
    const m = model.bike, ego = cams[camIndex % cams.length] === 'ego'
    const zurueck = LAW && race.phase === 'start' && race.t < 2.2 && !fixedCam // Lawine: im Countdown erst ein Blick zurück auf die Wand
    model.armsOnly(ego && !rider && !fixedCam && !zurueck) // Helmsicht: vom Fahrer nur die eigenen Arme am Lenker
    applyPose(model, pst, dt, root, clock)
    for (const r of rivals.riders) applyPose(r.model, r.st, dt, root, clock)
    model.dash(Math.round(Math.hypot(b.vx, b.vy, b.vz) * 3.6), b.gas)
    const r = model.rider
    r.visible = !model.noRider && !(ego && rider)
    const spd = Math.hypot(b.vx, b.vz), k = t => snap ? 1 : 1 - Math.exp(-dt * t)
    if (rider) {
      // Sturz: Kamera kommt näher und kreist langsam um Fahrer + Motorrad
      const cx = (rider.x + b.x) / 2, cz = (rider.z + b.z) / 2, cy = Math.max(rider.y, b.y), a = b.yaw + (2.1 - b.crash) * 0.55
      if (ego) camera.position.set(rider.x, rider.y + 0.5, rider.z)
      else { cp3.set(cx - Math.sin(a) * 4.6, cy + 2.1, cz - Math.cos(a) * 4.6); cp3.y = Math.max(cp3.y, H(cp3.x, cp3.z) + 0.8); camera.position.lerp(cp3, k(4)) }
      if (ego) look.set(b.x + Math.sin(b.yaw) * 2, b.y + 0.8, b.z + Math.cos(b.yaw) * 2); else look.set(cx, cy + 0.4, cz)
      camera.lookAt(look); camQ.copy(camera.quaternion); camY = b.y
    } else if (ego) {
      // Kopf gleicht Neigung aus und schaut Richtung Landung; erst beim Salto dreht der Blick voll mit
      // spec.bike.cam (alles freiwillig): head = Kopf nickt beim Gas/Bremsen und schwingt beim Einfedern nach, rumble = Rütteln vom Boden
      const EC = B.cam || {}, head = EC.head ?? 0, rum = EC.rumble ?? 1
      const wp = wrap(b.pitch+.28*b.lift), full = smooth(0.7, 1.4, Math.abs(wp))
      const nod = b.ground ? head * ((b.brk || 0) * 0.07 - (b.gas || 0) * 0.035 - b.sus * 0.25) : 0
      const jig = b.ground ? (Math.sin(clock * 32) + 0.6 * Math.sin(clock * 53 + 1.3) + 0.35 * Math.sin(clock * 9.7)) * spd * 0.0006 * rum : 0
      want.setFromEuler(E.set(-wp * (0.5 + 0.5 * full) + nod + jig * 0.6 * head, b.yaw - whipOff() * 0.6, b.lean * (b.ground ? 0.6 : 0.3) + jig * 0.4 * head)).multiply(FLIP); camQ.slerp(want, k(b.ground ? 16 - head * 5 : 30))
      cp3.set(b.side * b.trick * 0.35 - pst.whip * 0.3, 1.58 - b.sus * (0.8 + head * 0.25) + b.trick * 0.35 + jig, -0.25 - b.trick * 0.5 - b.back * 0.1 - (b.brk || 0) * head * 0.06).applyQuaternion(m.quaternion)
      camera.position.copy(m.position).add(cp3); camera.quaternion.copy(camQ)
    } else {
      // Verfolger: nah dran (4,2 m hinter, 1,9 m über dem Fahrer), Feder mit Höchst-Abstand statt reinem Nachziehen.
      // In der Luft folgt die Höhe nur träge: der Sprung hebt das Motorrad sichtbar im Bild an.
      const hd = spd > 2 ? Math.atan2(b.vx, b.vz) : b.yaw
      camY += (b.y - camY) * (snap ? 1 : b.ground ? k(10) : k(1.3)); camY = clamp(camY, b.y - 5, b.y + 2)
      const cd = PREFS.camDist || 1; cp3.set(b.x - Math.sin(hd) * 4.2 * cd, camY + 1.9 * cd * styleCam().h, b.z - Math.cos(hd) * 4.2 * cd); cp3.y = Math.max(cp3.y, H(cp3.x, cp3.z) + 0.9)
      camera.position.lerp(cp3, k(10))
      const lag = camera.position.distanceTo(cp3); if (lag > 1.1) camera.position.lerp(cp3, 1 - 1.1 / lag)
      look.set(b.x + Math.sin(hd) * 1.5, camY + 1.05 + (b.y - camY) * 0.6, b.z + Math.cos(hd) * 1.5); camera.lookAt(look); camera.rotateZ(clamp(-b.lean * (b.ground ? 0.17 : 0.07), -0.16, 0.16)); camQ.copy(camera.quaternion) // legt sich leicht mit in die Kurve
    }
    if (zurueck) { const a = b.yaw + 0.5 - race.t * 0.25; camera.position.set(b.x + Math.sin(a) * 6.2, b.y + 1.5, b.z + Math.cos(a) * 6.2); camera.position.y = Math.max(camera.position.y, H(camera.position.x, camera.position.z) + 0.8); camera.lookAt(b.x - Math.sin(b.yaw) * 6, b.y + 2.6, b.z - Math.cos(b.yaw) * 6) }
    const sh = fx.shakeOffset() * 0.3; camera.position.x += (Math.random() - 0.5) * sh; camera.position.y += (Math.random() - 0.5) * sh
    const eFov = B.cam?.fov ?? 76, eMax = B.cam?.maxFov ?? 84
    camera.fov += (Math.min(ego ? eMax : 68, (ego ? eFov : 60) + spd * 0.3) + g.flow * 4 + schubT * 5 - camera.fov) * k(5); camera.updateProjectionMatrix()
    // Gegner direkt vor der Linse (oder zwischen Kamera und Spieler) ausblenden, sonst füllen sie das Bild
    for (const rv of rivals.riders) rv.model.bike.visible = !rv.weg && !fixedCam?.solo && (!!fixedCam || ego || !blocksView(rv.st))
    if (fixedCam) { const c = fixedCam; camera.position.set(c.x, c.y, c.z); camera.lookAt(c.tx, c.ty, c.tz); camera.fov = c.fov || 50; camera.updateProjectionMatrix(); r.visible = !model.noRider }
    aimSun(b.x, b.y, b.z); cullWorld(); berge?.folge(camera, drawEnd()); alpin?.update(clock)
    deko.update(clock, cheer, b, camera.position, drawEnd() + 5); blobs(livePoses); lods()
    orte?.update(clock, camera, drawEnd()); lawine?.render(camera, clock)
    if (geist) { if (raceOn && race.phase !== 'start' && !fixedCam?.solo) geist.zeige(race.time, dt, clock, camera.position); else geist.weg() }
    // Dreck auf dem Visier: dicht hinter einem Gegner, der Gas gibt
    if (ego && !g.paused && nRiv && b.ground && race.phase === 'race' && weather.mud < 0.42 && rivals.riders.some(rv => !rv.out && !rv.air && !rv.crashT && rv.st.gas > 0.5 && rv.s - b.prog > 2 && rv.s - b.prog < 11 && Math.abs(rv.d - meOther.d) < 1.7)) weather.splash(dt * 0.7)
    // Motorklang mit Gängen (am Start: Gas = Drehzahl im Leerlauf)
    const thr=b.gas||0, revvingAtGate=race.phase==='start'
    const rpm=revvingAtGate?(inp.throttle>0?.86:.22):inp.ride?.clutch?.35+thr*.65:b.ground?b.rev||.22:.52+thr*.48
    audio.motor((bigBore?39:48)+rpm*(bigBore?97:132),b.crash||g.paused?.01:(.034+Math.max(thr,revvingAtGate&&inp.throttle>0?.8:0)*.058)*(b.shiftTime>0?.46:1),
      {bigBore,gas:thr,speed:Math.abs(b.speed),rolling:b.ground,wet:weather.wet,slip:Math.abs(b.steer),shift:b.shiftTime>0})
    const next = T.feats.find(f => f.v0 && f.s > lastS && f.s - lastS < 45), min = next ? next.min || next.v0 : 0
    const kmh = v => Math.round(v * 3.6)
    const brakeNow = (v, s) => b.speed > v && b.speed ** 2 - v ** 2 > 1.4 * B.brake * Math.max(0, s - lastS - b.speed * 0.3) // Bremsweg + Reaktion
    const faehrt = race.phase === 'race' || race.phase === 'frei' // am Gatter und nach dem Ziel keine Tempo-Hinweise
    let goal = next && b.ground && faehrt ? next.max ? `<b>${b.speed < min ? '🟡 Gas!' : brakeNow(next.max, next.s) ? '🔴 Bremsen!' : '🟢'} Sprung ${kmh(min)}–${kmh(next.max)} km/h</b>` : `<b>${b.speed < min ? '🟡' : '🟢'} Sprung ab ${kmh(min)} km/h</b>` : ''
    // Nächste Kurve: Richttempo, rot ab dem Moment, wo man bremsen muss
    if (SKILL && b.ground && faehrt) {
      const c = corners.find(c => c.s > lastS && c.s - lastS < 70)
      if (c && (!next || c.s < next.s)) goal = `<b>${brakeNow(c.v, c.s) ? '🔴 Bremsen!' : '🟢'} ${c.k > 0 ? '↰' : '↱'} Kurve ${kmh(c.v)} km/h</b>`
    }
    const info = b.lift>.12?'WHEELIE · '+b.balanceMetres.toFixed(1)+' m · '+(b.lift>1?'BREMSEN':b.lift>.55?'Balance':'Anheben'):raceOn ? 'Tricks' : `Runde ${lap} · ${fmt(lapT)}${best ? ' · Beste ' + fmt(best) : ''}`
    // Tacho: Drehzahl-Bogen, Gas-Bogen, Tempo und Gang. Am Gatter zappelt die Drehzahl bei gehaltenem Gas
    const dash = { kmh: Math.round(Math.hypot(spd, b.vy) * 3.6), rpm: revvingAtGate && inp.throttle > 0 ? rpm + Math.sin(clock * 30) * 0.06 : rpm, gas: b.crash ? 0 : revvingAtGate ? Math.max(0, inp.throttle || 0) : b.gas || 0, gear: revvingAtGate ? 'N' : (manual ? 'M' : '') + b.gear }
    hud.update({ score: g.score, info, combo: g.combo, speed: Math.hypot(spd, b.vy) * 3.6, chips: goal + (air && air.t > 0.3 ? `<b>Luft ${air.t.toFixed(1)} s</b>` : '') })
    let tower = ''
    if (nRiv) {
      const list = standings(), lead = list[0]
      // Abstand in Sekunden; wer eine Runde zurück ist oder nach dem Ziel noch fährt, bekommt Text statt Fantasie-Zahlen
      const gapOf = (x, i) => x.raus ? 'K.O.' : i === 0 ? (x.finish != null ? 'ZIEL' : 'Führt') : x.finish != null ? 'ZIEL' : race.phase === 'ziel' ? 'läuft' : lead.s - x.s > T.L ? '+' + Math.floor((lead.s - x.s) / T.L) + ' Rd.' : '+' + Math.min(99, Math.max(0, (lead.s - x.s) / Math.max(12, (x.me ? b.speed : x.r.v) || 12))).toFixed(1)
      tower = mx.towerHtml(list.map((x, i) => ({ place: i + 1, name: x.name, num: x.num, color: x.color, me: x.me, out: x.crash || !!x.raus, gap: gapOf(x, i) })))
    }
    const hint = race.phase === 'start' ? (inp.throttle > 0 ? (LAW ? 'Gas halten … gleich geht es los!' : 'Gas halten … gleich fällt das Gatter!') : mx.touch ? 'Stick nach vorn halten = guter Start' : 'W halten = guter Start') : ''
    const top = B.topSpeed, lines = Math.max(ego ? 0 : clamp((spd - 0.8 * top) / (0.2 * top), 0, 1) * 0.5, schubT * 0.45)
    // Anzeige oben je Modus: Meter zur Lawine, Abstand zum Geist, K.O.-Warnung, sonst Windschatten
    let chip = null
    if (race.phase === 'race') {
      if (LAW) chip = { label: 'LAWINE', wert: Math.max(0, Math.round(lawGap)) + ' m', art: lawGap < 25 ? 'warn' : '' }
      else if (geist) chip = geistT == null ? { label: 'GEIST', wert: 'du setzt ihn' } : { label: 'GEIST', wert: (geistT <= 0 ? '−' : '+') + Math.abs(geistT).toFixed(1).replace('.', ',') + ' s', art: geistT <= 0 ? 'gut' : '' }
      else if (KO) chip = race.time > 4 && letzter() ? { label: 'LETZTER', wert: 'K.O. droht', art: 'warn' } : { label: 'NOCH', wert: aktiveGegner().length + 1 + ' Fahrer' }
      else if (sogT > 0) chip = { label: 'WINDSCHATTEN', wert: '+4 %', art: 'gut' }
    }
    mx.update({ dash, flow: g.flow, chip, place: race.place, total: nRiv + 1, lapText: LAW ? 'LAWINE' : geist ? 'GEISTERJAGD' : `RUNDE ${Math.min(lap, LAPS)}/${LAPS}`, timeText: fmt(race.time), bestText: LAW ? 'Runter ins Tal!' : geist ? (geist.da ? `Geist ${fmt(geist.zeit)}` : '') : best ? `Beste ${fmt(best)}` : '', tower, hint, lines, paused: g.paused && !stage?.classList.contains('photo') })
  }

  // Räder eines eigenen Modells: Gruppen namens front_wheel… / rear_wheel… (Achse = lokale x, oben = lokale z)
  const wheelsOf = obj => { const out = []; obj.traverse(o => { if (!o.isMesh && /^(front|rear)_wheel/.test(o.name)) out.push(o) }); return out }

  return {
    async init(restore) {
      if (raceOn) startRace()
      else { place(0, 0); deko.setGate(1) }
      if (restore) {
        if (restore.v === 3) style = restore.style || style
        quality = restore.quality || quality; camIndex = Math.max(0, cams.indexOf(restore.cam)); g.score = restore.score || 0
        if (!raceOn) { lastS = (restore.s || 0) % T.L; b.prog = lastS; if (lastS > 5) { respawn(); lapValid = false } }
      }
      // Eigenes Motorrad-Modell (spec.bike.model): ersetzt den eingebauten Rahmen, Fahrer bleibt (rider: false blendet ihn aus)
      const bm = modelSpec(B.model, { size: 2.1 })
      if (bm) {
        try {
          const obj = bm.zerlegen ? await zerlegtesMotorrad(bm, { spec, fein: true }) : await loadModel(bm.url, { spec, ...bm })
          for (const c of model.bike.children) if (c !== model.rider && !(bm.keepWheels && (c === model.wf || c === model.wr))) c.visible = false
          echtesMotorrad(obj); steerPivot(model, obj)
          const griffe = model.bars.userData.grips, lenkung = model.steer?.pivot
          if (griffe && lenkung) { const teile = bedienteile(griffe, 0xffbf22); teile.updateMatrixWorld(true); lenkung.attach(teile) }
          model.bike.add(obj); model.spin = wheelsOf(obj); model.custom = obj; model.noRider = bm.rider === false
        } catch (e) { reportModelError(e, hud) }
      }
      // Gegner-Modelle (spec.race.models: Liste): reihum auf die KI-Fahrer verteilt, Fahrer bleibt
      const rms = (RACE.models || []).map(v => modelSpec(v, { size: 2.1 })).filter(Boolean)
      if (rms.length) for (const r of rivals.riders) {
        const ms = rms[r.k % rms.length]
        try {
          const obj = ms.zerlegen ? await zerlegtesMotorrad(ms, { spec }) : await loadModel(ms.url, { spec, ...ms })
          for (const c of r.model.bike.children) if (c !== r.model.rider) c.visible = false
          echtesMotorrad(obj); steerPivot(r.model, obj); r.model.bike.add(obj); r.model.spin = wheelsOf(obj)
        } catch (e) { reportModelError(e, hud); break }
      }
      // Boden, Fahrbahn, Himmel, Deko aus dem Spec; fehlt etwas, bleibt der Standard (Meldung + Fehlerkarte)
      const gs = groundSpec(W.ground), ts = groundSpec(spec.track?.surface)
      if (gs) { try { groundTex = { set: await loadTextureSet(gs.texture, { spec, gs }), spec: gs } } catch (e) { reportModelError(e, hud, 'Boden fehlt – Standard genommen') } }
      if (ts) { try { trackTex = { set: await loadTextureSet(ts.texture, { spec, gs: ts }), spec: ts } } catch (e) { reportModelError(e, hud, 'Fahrbahn fehlt – Standard genommen') } }
      if (W.sky) { try { ctx.sky = await loadSky(W.sky, { spec }) } catch (e) { reportModelError(e, hud, 'Himmel fehlt – Standard genommen') } }
      if (mischt) { try { [felsTex, schneeTex] = await Promise.all(['lib:fels', ...(T.snow ? ['lib:schnee'] : [])].map(id => loadTextureSet(id, { spec, gs: { texture: id } }))) } catch (e) { reportModelError(e, hud, 'Fels- oder Schnee-Bild fehlt – glatte Farbe genommen') } }
      if (W.scenery) await loadScenery(W.scenery)
      // Eigene Natur-Modelle: world.natur: { fichte, laub, birke, fels, schnee } = Pfad oder { url, hoch: Meter }
      if (W.natur && !building) for (const [art, v] of Object.entries(W.natur)) {
        const ms = modelSpec(v, { size: 1 }); if (!ms || !bestaende[art]) continue
        try { if (!eigeneForm(art, NATUR.modellTeile(await loadModel(ms.url, { spec, ...ms }), v.hoch || { laub: 6.2, birke: 6.6, fels: 1.2 }[art] || 7.6))) hud.toast(`Modell für „${art}“ ist zu schwer – gebaute Form bleibt`, 4000) } catch (e) { reportModelError(e, hud, 'Natur-Modell fehlt – gebaute Form bleibt') }
      }
      applyTerrain(); applyTrack()
      paint(); showDetail(); poseAll(0);
      if (building) workshop=yard({tracks,canvas:renderer.domElement,park:spec.track,teleport,T,root,b,model,stage,camera,place,chunks,ribbon,puff,paint,lab:spec.mxMode===2,audio,slug:spec.slug})
      restyle()
       camera.position.set(b.x - Math.sin(b.yaw) * 6, b.y + 3, b.z - Math.cos(b.yaw) * 6); render(0, true); call('start')
    },
    setInput(i) {
      // Wiederholung: Leertaste / Klick / R / P überspringt (erst nach kurzer Sperre, nur bei neuem Drücken)
      if (replay.on) {
        const press = k => { const on = !!i[k], was = replay.edge[k]; replay.edge[k] = on; return on && !was }
        const sk = ['brake', 'fire', 'flip', 'pause'].map(press).some(Boolean)
        if ((sk || i.spaceTap) && performance.now() >= replay.armedAt) stopReplay()
        inp = {}; return
      }
      // R in der Pause oder nach dem Ziel: Wiederholung der letzten Runde
      if (i.flip && (g.paused || race.phase === 'ziel')) { replay.edge = { flip: true, brake: !!i.brake, fire: !!i.fire }; startReplay({ end: race.phase === 'ziel' }); return }
      workshop?.pad(i.ride)
      if(i.ride&& !workshop?.working&&!workshop?.test){
        if(i.ride.toggle){manual=!manual;hud.toast(manual?'Manuell · Steuerkreuz ↑↓':'Automatik',1200)}
        shiftUp ||= i.ride.up; shiftDown ||= i.ride.down}
      inp = i; if (i.camNext && !workshop?.working) camIndex++
    },
    step, render,
    setStyle(s) { style = s; paint(); applyTrack(); restyle() },
    setQuality(q) { quality = q; showDetail(); restyle() },
    setCamera(c) { camIndex = Math.max(0, cams.indexOf(c)) },
    get style() { return style }, get quality() { return quality }, get camera() { return cams[camIndex % cams.length] }, get cameras() { return cams },
    state: () => ({ v: 3, style, quality, cam: cams[camIndex % cams.length], score: g.score, s: lastS, player: { p: [b.x, b.y, b.z], hp: 100, ammo: {} }, race: raceInfo() }),
    g, errors: () => fehler.liste, player: () => b, bikeModel: () => model.custom?.userData.model || null,
    // Rennen + Wiederholung (Hub/Tests): skipStart = Gatter sofort offen, replay.start/stop, seek(t) für Fotos
    moto: {
      configure({sky,motor}){bigBore=!!motor;weather.set(sky)},
      skipStart() { if (race.phase === 'start') goRace(true) },
      race: () => ({ ...raceInfo(), results: race.results, holeshot: race.holeshot, rivals: rivals.riders.map(r => ({ name: r.name, num: r.num, s: r.s, v: r.v, laps: r.laps, finish: r.finish, crash: r.crashT > 0, air: r.air })) }),
      finishNow() { if (raceOn && race.phase === 'race') { b.prog = lapLine(LAPS); lap = LAPS + 1; finishRace() } },
      replay: { start: o => startReplay(o), stop: () => stopReplay(), get on() { return replay.on }, get t() { return replay.t }, get range() { return [replay.t0, replay.t1] }, get shot() { return director.shot },
        seek(t) { if (replay.on) { replay.t = clamp(t, replay.t0, replay.t1 - 0.01); renderReplay(0) } } },
      recorded: () => ({ size: recorder.size, first: recorder.first, last: recorder.last }),
      // Feste Kamera (Fotos, README): view({ x, y, z, tx, ty, tz, fov }) · view(null) = wieder Spielkamera; spots = markante Orte
      view(c) { fixedCam = c || null },
      autopilot(on = true) { auto = !!on },
      // Eingabe, die der Autopilot jetzt am Boden geben würde (Probespiel-Fahrer src/kit/fahrer/moto.js), ändert nichts
      pilot: () => pilot(),
      spots: () => ({ gate: side(gateS, 0), ziel: side(startS, 0), pits: deko.pits || null, cams: deko.cams, jumps: T.feats.filter(f => f.type === 'double').map(f => ({ ...side(f.s + f.up, 0), name: f.name || '', h: f.h })), bike: { x: b.x, y: b.y, z: b.z, yaw: b.yaw } }),
    },
    // Hub „Sofort anwenden“: Gelände-Boden, Fahrbahn und Himmel live tauschen (null = Standard)
    async setGround(v) { const gs = groundSpec(v); groundTex = gs ? { set: await loadTextureSet(gs.texture, { spec, gs }), spec: gs } : null; applyTerrain(); restyle(); return true },
    async setTrackSurface(v) { const ts = groundSpec(v); trackTex = ts ? { set: await loadTextureSet(ts.texture, { spec, gs: ts }), spec: ts } : null; if (mischt) applyTerrain(); applyTrack(); restyle(); return true },
    async setSky(v) { ctx.sky = v ? await loadSky(v, { spec }) : null; restyle(); return true },
    world: () => ({ ground: groundTex?.set.dir || null, track: trackTex?.set.dir || null, sky: !!ctx.sky, scenery: scenery.map(o => o.userData.model?.url), ribbon: !!ribbon?.visible }),
    dispose() { direction.dispose(); tracks.dispose(); weather.dispose();window.removeEventListener('keydown',riderKeys);workshop?.dispose(); fx.clear(); mx.dispose(); scene.remove(root); loeseLichter(ctx); root.traverse(o => { o.geometry?.dispose?.(); o.material?.dispose?.() }) },
  }
}
